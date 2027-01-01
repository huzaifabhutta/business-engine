using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.ServerSentEvents;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using App.Screens;
using App.Site.Health;
using App.Site.Recovery;
using App.Site.Registration;
using App.Site.Sharing;
using App.Web.Identity;
using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Queries;
using Engine.Contracts.Security;
using Engine.Runtime;
using Engine.Runtime.Json;
using Engine.Runtime.Online;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;

namespace App.Desk.Connection;

/// <summary>
/// Talks to the site as a tablet does. Every change has an ID, and a repeated ID never does anything twice, so sending again is always safe.
/// </summary>
/// <param name="http">Reaches the site.</param>
/// <param name="store">Remembers who this computer is.</param>
/// <param name="ids">Makes new IDs.</param>
/// <param name="secrets">Makes the key of this computer.</param>
/// <param name="times">How long to wait.</param>
internal sealed class DeskClient(HttpClient http, IDeskStore store, IIdSource ids, ISecretSource secrets, ClientTimes times)
{
    private const string IdentityName = "device";
    private const int Tries = 3;
    private const int KeyLength = 32;
    private static readonly JsonSerializerOptions Json = CreateJson();
    private readonly ConcurrentDictionary<string, Guid> _unanswered = [];
    private DeskIdentity? _identity = store.Read(IdentityName) is { } known ? JsonSerializer.Deserialize<DeskIdentity>(known) : null;

    /// <summary>This computer. It is known after the site was found.</summary>
    public DeskIdentity Identity => _identity ?? throw new InvalidOperationException("The site was not found yet.");

    /// <summary>Who is signed in, or null.</summary>
    public DeskPerson? Person { get; private set; }

    /// <summary>The database that it talks to. It begins with that of the options.</summary>
    public Uri Address { get; private set; } = http.BaseAddress!;

    /// <summary>What the site said about itself, or null as long as nobody asked.</summary>
    public StartInfo? Place { get; private set; }

    /// <summary>Whether it talks to the database that it began with, and not to the test database beside it.</summary>
    public bool IsAtHome => Address == http.BaseAddress;

    /// <summary>Where the other database is, or null if none is open.</summary>
    public Uri? Other => !IsAtHome ? http.BaseAddress : Place?.OtherDatabase is { } distance ? new UriBuilder(Address) { Port = Address.Port + distance }.Uri : null;

    /// <summary>Talks to another database of the same site from now on. Nobody is signed in there.</summary>
    /// <param name="address">Where it is.</param>
    public void MoveTo(Uri address)
    {
        (Address, Place, Person) = (address, null, null);
        _unanswered.Clear();
    }

    /// <summary>Makes a new ID.</summary>
    public Guid CreateId() => ids.Create();

    /// <summary>Whether other devices can connect, as far as everyone may know it.</summary>
    public async Task<SharingInfo> FindSharingAsync(CancellationToken cancel)
    {
        var site = (await CallAsync(HttpMethod.Get, "/screens/start.json", null, null, null, cancel).ConfigureAwait(false)).Deserialize<StartInfo>(JsonSerializerOptions.Web);
        return new SharingInfo(site?.NetworkAddress is not null, false, site?.NetworkAddress, null);
    }

    /// <summary>Asks how the parts of this computer are. Nobody has to be signed in, but only the main computer itself gets an answer.</summary>
    public async Task<IReadOnlyList<PartState>> ReadPartsAsync(CancellationToken cancel) =>
        (await CallAsync(HttpMethod.Get, new Uri(http.BaseAddress!, PartsWatch.Address).AbsoluteUri, null, null, null, cancel).ConfigureAwait(false)).Deserialize<PartState[]>(JsonSerializerOptions.Web) ?? [];

    /// <summary>Finds the site of the main computer. Null means that it is not set up yet.</summary>
    public async Task<StartInfo?> FindSiteAsync(CancellationToken cancel)
    {
        var site = (await CallAsync(HttpMethod.Get, "/screens/start.json", null, null, null, cancel).ConfigureAwait(false)).Deserialize<StartInfo>(JsonSerializerOptions.Web);
        Place = site;
        if (site is null || (_identity?.BusinessId == site.BusinessId && _identity.SiteId == site.SiteId)) return site;

        Remember(site.BusinessId, site.SiteId);
        return site;
    }

    /// <summary>Asks a manager to approve this computer.</summary>
    public Task IntroduceAsync(string name, CancellationToken cancel) => SendAsync(new RequestDevice(name, new SecretText(Identity.Key)), cancel);

    /// <summary>Connects the main computer to a branch with its licence key.</summary>
    /// <param name="code">The key.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>What was registered.</returns>
    public async Task<ConnectedSite> ConnectSiteAsync(string code, CancellationToken cancel) =>
        (await CallAsync(HttpMethod.Post, SiteRegistration.Address, JsonSerializer.Serialize(new { code }), null, null, cancel).ConfigureAwait(false)).Deserialize<ConnectedSite>(Json)!;

    /// <summary>How far this computer is with taking the place of another one.</summary>
    /// <param name="cancel">Stops waiting.</param>
    public async Task<TakeoverState> FindTakeoverAsync(CancellationToken cancel) =>
        (await CallAsync(HttpMethod.Get, SiteRegistration.Address, null, null, null, cancel).ConfigureAwait(false)).Deserialize<TakeoverState>(Json)!;

    /// <summary>Lets the main computer fetch the records of the one before it. This app becomes the first counter there.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="pin">The new PIN of the owner.</param>
    /// <param name="cancel">Stops waiting.</param>
    public async Task<TakeoverState> FetchRecordsAsync(Guid businessId, Guid siteId, SecretText pin, CancellationToken cancel)
    {
        // Written down first. If this computer stops, the key still opens the records that arrive.
        if (_identity?.SiteId != siteId) Remember(businessId, siteId);
        var body = JsonSerializer.Serialize(new { pin = pin.Reveal(), deviceKey = Identity.Key });
        return (await CallAsync(HttpMethod.Post, SiteRegistration.RecordsAddress, body, null, null, cancel).ConfigureAwait(false)).Deserialize<TakeoverState>(Json)!;
    }

    /// <summary>Asks the main computer which device this app is, after it got the records of another computer.</summary>
    /// <param name="cancel">Stops waiting.</param>
    /// <returns>Whether it is another one than this app thought.</returns>
    public async Task<bool> FindDeviceAsync(CancellationToken cancel)
    {
        var body = JsonSerializer.Serialize(new { deviceKey = Identity.Key });
        var found = (await CallAsync(HttpMethod.Post, SiteRegistration.DeviceAddress, body, null, null, cancel).ConfigureAwait(false)).Deserialize<FoundDevice>(Json);
        if (found?.DeviceId is not { } device || device == Identity.DeviceId) return false;
        _identity = Identity with { DeviceId = device };
        store.Write(IdentityName, JsonSerializer.Serialize(_identity));
        return true;
    }

    /// <summary>Asks where the records of this computer can come from.</summary>
    /// <param name="cancel">Stops waiting.</param>
    public async Task<RestoreChoices> ReadBackupsAsync(CancellationToken cancel) =>
        (await CallAsync(HttpMethod.Get, RecoveryDoor.Address, null, null, null, cancel).ConfigureAwait(false)).Deserialize<RestoreChoices>(Json)!;

    /// <summary>Asks what is in a backup. Nothing changes.</summary>
    /// <param name="file">Where it is.</param>
    /// <param name="key">Its recovery key, or null for the one of this computer.</param>
    /// <param name="cancel">Stops waiting.</param>
    public async Task<BackupContent> LookIntoBackupAsync(string file, string? key, CancellationToken cancel) =>
        (await CallAsync(HttpMethod.Post, RecoveryDoor.LookAddress, JsonSerializer.Serialize(new { file, key }), null, null, cancel, times.Backup).ConfigureAwait(false)).Deserialize<BackupContent>(Json)!;

    /// <summary>Puts a backup in the place of the records. Afterwards the site starts again, and nobody is signed in there.</summary>
    /// <param name="content">What is in it.</param>
    /// <param name="file">Where it is.</param>
    /// <param name="key">Its recovery key, or null for the one of this computer.</param>
    /// <param name="pin">The PIN of an owner.</param>
    /// <param name="cancel">Stops waiting.</param>
    public async Task RestoreAsync(BackupContent content, string file, string? key, SecretText pin, CancellationToken cancel)
    {
        // Written down first. If this computer stops, the key still opens the records that come back.
        if (_identity?.SiteId != content.SiteId) Remember(content.BusinessId, content.SiteId);
        await CallAsync(HttpMethod.Post, RecoveryDoor.RestoreAddress, JsonSerializer.Serialize(new { file, key, pin = pin.Reveal(), deviceKey = Identity.Key }), null, null, cancel, times.Backup).ConfigureAwait(false);
    }

    /// <summary>Asks for what opens the backups on another computer.</summary>
    /// <param name="pin">The PIN of an owner.</param>
    /// <param name="cancel">Stops waiting.</param>
    public async Task<string> ReadRecoveryKeyAsync(SecretText pin, CancellationToken cancel) =>
        (string)(await CallAsync(HttpMethod.Post, RecoveryDoor.KeyAddress, JsonSerializer.Serialize(new { pin = pin.Reveal() }), null, null, cancel).ConfigureAwait(false))!["key"]!;

    /// <summary>Starts a new business on this computer. If nobody knows whether it worked, the same can be sent again.</summary>
    public async Task SetUpAsync(Guid businessId, Guid siteId, StaffInfo owner, SiteSettings settings, SecretText pin, string deviceName, CancellationToken cancel)
    {
        // Written down first. If the answer gets lost, this computer is still the one that the site knows.
        if (_identity?.SiteId != siteId) Remember(businessId, siteId);
        await SendAsync(new SetUpSite(settings, pin, deviceName, new SecretText(Identity.Key), "1"), cancel, new DeskPerson(owner, string.Empty)).ConfigureAwait(false);
    }

    /// <summary>What this site is called, and who works there.</summary>
    public async Task<SiteInfo> ReadSiteAsync(string language, CancellationToken cancel) =>
        Result<SiteInfo>(await CallAsync(HttpMethod.Get, $"/v1/site?language={language}", null, null, null, cancel).ConfigureAwait(false));

    public async Task<SignInResult> SignInAsync(StaffInfo user, SecretText pin, CancellationToken cancel)
    {
        var result = await SignInAsAsync(user, pin, cancel).ConfigureAwait(false);
        Person = result is { Status: SignInStatus.SignedIn, Code: { } code } ? new DeskPerson(user, code.Reveal()) : null;
        return result;
    }

    /// <summary>Signs out. If the site does not answer, this computer forgets the person all the same.</summary>
    public async Task SignOutAsync(CancellationToken cancel)
    {
        var person = Person;
        Person = null;
        if (person is not null) await SignOutAsync(person, cancel).ConfigureAwait(false);
    }

    /// <summary>Someone else approves one change here. The person who is signed in stays signed in.</summary>
    /// <param name="helper">Who approves it.</param>
    /// <param name="pin">Their PIN.</param>
    /// <param name="work">Sends the change with the rights of the helper.</param>
    /// <param name="cancel">Stops it.</param>
    public async Task<SignInResult> WithHelpOfAsync(StaffInfo helper, SecretText pin, Func<DeskPerson, Task> work, CancellationToken cancel)
    {
        var result = await SignInAsAsync(helper, pin, cancel).ConfigureAwait(true);
        if (result is not { Status: SignInStatus.SignedIn, Code: { } code }) return result;
        var person = new DeskPerson(helper, code.Reveal());
        try
        {
            await work(person).ConfigureAwait(true);
        }
        finally
        {
            await SignOutAsync(person, CancellationToken.None).ConfigureAwait(true);
        }

        return result;
    }

    /// <summary>Asks something. Long lists and reports come in pages, and are put together here.</summary>
    public async Task<TResult> AskAsync<TResult>(IQuery<TResult> query, CancellationToken cancel)
    {
        var answer = await CallAsync(HttpMethod.Post, $"/v1/queries/{NameOf(query)}", Write(query), null, Person, cancel).ConfigureAwait(false);
        var all = answer!["result"];
        while (answer["next"] is { } next)
        {
            answer = (await CallAsync(HttpMethod.Get, $"/v1/pages/{next}", null, null, Person, cancel).ConfigureAwait(false))!;
            var rows = RowsOf(answer["result"]!);
            foreach (var row in rows.ToArray())
            {
                rows.Remove(row);
                RowsOf(all!).Add(row);
            }
        }

        return all.Deserialize<TResult>(Json)!;

        static JsonArray RowsOf(JsonNode result) => result as JsonArray ?? result["rows"]!.AsArray();
    }

    /// <summary>Changes something. If the answer was lost, the same content is sent again with the same ID, also when a person tries again.</summary>
    /// <param name="command">What to do.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <param name="helper">Who does it, if not the person who is signed in.</param>
    public async Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancel, DeskPerson? helper = null)
    {
        var (name, body, person) = (NameOf(command), Write(command), helper ?? Person);
        var content = $"{person?.Info.UserId} {name} {body}";

        // A PIN is not remembered. Signing in twice does no harm.
        var id = command is SignIn ? ids.Create() : _unanswered.GetOrAdd(content, _ => ids.Create());
        try
        {
            var answer = await CallAsync(HttpMethod.Post, $"/v1/commands/{name}", body, id, person, cancel).ConfigureAwait(false);
            _unanswered.TryRemove(content, out _);
            return Result<TResult>(answer);
        }
        catch (SiteRefusedException)
        {
            _unanswered.TryRemove(content, out _);
            throw;
        }
    }

    /// <summary>Listens to what happens at the site until the connection ends.</summary>
    /// <param name="changed">Gets the type of each change, and null when anything can have changed.</param>
    /// <param name="cancel">Ends it.</param>
    public async Task ListenAsync(Action<string?> changed, CancellationToken cancel)
    {
        using var request = CreateRequest(HttpMethod.Get, "/v1/changes", null, null, Person);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) await ReadAsync(response, cancel).ConfigureAwait(false);
        using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var stream = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            // The site says something at least every 15 seconds. A longer silence means that the network is gone.
            silence.CancelAfter(times.Silence);
            var watched = new WatchedStream(stream, () => silence.CancelAfter(times.Silence));
            await foreach (var item in SseParser.Create(watched).EnumerateAsync(silence.Token).ConfigureAwait(false))
            {
                if (item.EventType == "refused") throw SignedOut();
                if (item.EventType == "closing")
                {
                    Place = Place is { } place ? place with { IsClosing = true } : null;
                    return;
                }

                if (item.EventType == "start") changed(null);
                if (item.EventType == "change") changed((string?)JsonNode.Parse(item.Data)!["type"]);
            }
        }
    }

    /// <summary>Forgets who was signed in, because the site did.</summary>
    public void Forget() => Person = null;

    /// <summary>This computer becomes a new device of a site.</summary>
    private void Remember(Guid businessId, Guid siteId)
    {
        _identity = new DeskIdentity(businessId, siteId, ids.Create(), Convert.ToHexString(secrets.Create(KeyLength)));
        store.Write(IdentityName, JsonSerializer.Serialize(_identity));
        Person = null;
    }

    private async Task<SignInResult> SignInAsAsync(StaffInfo user, SecretText pin, CancellationToken cancel) =>
        await SendAsync(new SignIn(pin), cancel, new DeskPerson(user, string.Empty)).ConfigureAwait(false);

    private async Task SignOutAsync(DeskPerson person, CancellationToken cancel)
    {
        try
        {
            await SendAsync(new SignOut(), cancel, person).ConfigureAwait(false);
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException)
        {
            // The site ends it by itself after a while.
        }
    }

    /// <param name="method">What kind of question.</param>
    /// <param name="path">Where.</param>
    /// <param name="body">What to send.</param>
    /// <param name="commandId">The ID of a change.</param>
    /// <param name="person">Who asks.</param>
    /// <param name="cancel">Stops waiting.</param>
    /// <param name="once">How long to wait for something that is asked only once, because it takes long or must not happen twice.</param>
    private async Task<JsonNode?> CallAsync(HttpMethod method, string path, string? body, Guid? commandId, DeskPerson? person, CancellationToken cancel, TimeSpan? once = null)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            patience.CancelAfter(once ?? times.Answer);
            try
            {
                using var request = CreateRequest(method, path, body, commandId, person);
                using var response = await http.SendAsync(request, patience.Token).ConfigureAwait(false);
                return await ReadAsync(response, patience.Token).ConfigureAwait(false);
            }
            catch (Exception problem) when (problem is HttpRequestException or SocketException or IOException or OperationCanceledException && !cancel.IsCancellationRequested)
            {
                if (attempt == Tries || once is not null) throw new NoConnectionException(problem);
                await Task.Delay(times.Pause * attempt, cancel).ConfigureAwait(false);
            }
        }
    }

    private static async Task<JsonNode?> ReadAsync(HttpResponseMessage response, CancellationToken cancel)
    {
        var text = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
        JsonNode? answer;
        try
        {
            answer = JsonNode.Parse(text);
        }
        catch (JsonException problem)
        {
            throw new HttpRequestException("The answer was not complete.", problem);
        }

        if (response.IsSuccessStatusCode) return answer;
        throw new SiteRefusedException((string?)answer?["code"] ?? "unknown", (string?)answer?["message"] ?? response.ReasonPhrase ?? string.Empty, answer as JsonObject ?? []);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path, string? body, Guid? commandId, DeskPerson? person)
    {
        var request = new HttpRequestMessage(method, new Uri(Address, path));
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        Add(RequestHeaders.BusinessId, _identity?.BusinessId);
        Add(RequestHeaders.SiteId, _identity?.SiteId);
        Add(RequestHeaders.DeviceId, _identity?.DeviceId);
        Add(RequestHeaders.DeviceKey, _identity?.Key);
        Add(RequestHeaders.CommandId, commandId);
        Add(RequestHeaders.UserId, person?.Info.UserId);
        Add(RequestHeaders.SignInCode, person?.Code);
        return request;

        void Add(string name, object? value)
        {
            if ($"{value}" is { Length: > 0 } text) request.Headers.Add(name, text);
        }
    }

    private static SiteRefusedException SignedOut() => new("staff.signed-out", "The person was signed out.", []);

    private static TResult Result<TResult>(JsonNode? answer) => answer!["result"].Deserialize<TResult>(Json)!;

    private static string Write(object operation) => JsonSerializer.Serialize(operation, operation.GetType(), Json);

    /// <summary>The name of an operation in the API. Those of a module begin with its name.</summary>
    private static string NameOf(object operation)
    {
        var type = operation.GetType();
        return type.Namespace!.Split('.') is ["Modules", var module, ..] ? $"{module.ToLowerInvariant()}.{type.Name}" : type.Name;
    }

    private static JsonSerializerOptions CreateJson()
    {
        var json = new JsonSerializerOptions(EngineJson.Options);
        json.Converters.Insert(0, new RevealingConverter());
        json.MakeReadOnly(populateMissingResolver: true);
        return json;
    }
}
