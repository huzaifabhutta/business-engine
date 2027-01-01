using System.Globalization;
using App.Desk.Connection;
using App.Desk.Parts;
using App.Shipped;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Online;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;

namespace App.Desk.Start;

/// <summary>
/// The first start on the main computer. The owner says what the business is called and who they are, one small step after the other, and
/// nothing is saved before the last one.
/// </summary>
internal sealed class SetUpScreen : DeskScreen
{
    private const int LastStep = 3;
    private readonly Desk _desk;
    private readonly Action _begin;

    // They stay the same however often the last step is tried, so that a lost answer cannot make a second business.
    private Guid _business;
    private Guid _site;
    private Guid _owner;

    private readonly TextPart _connection;
    private readonly TextPart _name;
    private readonly TextPart _branch;
    private readonly TextPart _code;
    private readonly TextPart _address;
    private readonly ListPart _language;
    private readonly ListPart _area;
    private readonly TextPart _registration;
    private readonly TextPart _cash;
    private readonly TextPart _digital;
    private readonly TextPart _person;
    private readonly TextPart _pin;
    private readonly TextPart _repeated;
    private int _step;
    private bool _isConnecting;
    private string? _registered;

    /// <summary>Creates the screen.</summary>
    /// <param name="desk">The app.</param>
    /// <param name="begin">Looks for the site again.</param>
    public SetUpScreen(Desk desk, Action begin)
    {
        (_desk, _begin) = (desk, begin);
        (_business, _site, _owner) = (desk.Client.CreateId(), desk.Client.CreateId(), desk.Client.CreateId());
        _connection = new TextPart(desk.Words["desk.connect.code"]) { Longest = 24, IsLeftToRight = true };
        _name = Field("name", 60);
        _branch = Field("branch", 60, "branch-hint");
        _code = new TextPart(desk.Words["desk.set-up.code"], "A") { Hint = desk.Words["desk.set-up.code-hint"], Longest = 10, IsLeftToRight = true };
        _address = Field("address", 120);
        _language = new ListPart(desk.Words["desk.set-up.language"]) { Shape = ListShape.Tabs };
        _language.Fill([new Row("English") { Subject = "en" }, new Row("اردو") { Subject = "ur" }]);
        _language.Choose(r => Equals(r.Subject, desk.Words.Language));
        _area = new ListPart(desk.Words["desk.set-up.area"]) { Shape = ListShape.Tabs };
        _area.Fill(TaxArea.All.Select(a => new Row(desk.Words[$"desk.area.{a.Code}"]) { Subject = a }));
        _registration = Field("registration", 30, "optional");
        _cash = Rate("cash");
        _digital = Rate("digital");
        _person = Field("person", 60);
        _pin = Secret("sign-in.pin");
        _repeated = Secret("desk.set-up.pin-again");
        foreach (var field in new[] { _connection, _name, _branch, _code, _address, _cash, _digital, _person, _pin, _repeated }) field.Typed = Refresh;
        _area.Moved = Suggest;
        Suggest();

        TextPart Field(string word, int longest, string? hint = null) =>
            new(desk.Words[$"desk.set-up.{word}"]) { Longest = longest, Hint = hint is null ? null : desk.Words[$"desk.set-up.{hint}"] };
        TextPart Rate(string word) => new(desk.Words[$"desk.set-up.{word}"]) { Longest = 5, IsLeftToRight = true, Hint = desk.Words["desk.set-up.rate-hint"] };
        TextPart Secret(string word) => new(desk.Words[word]) { Longest = 8, IsSecret = true, IsLeftToRight = true };
    }

    public override string Title => _desk.Words[_isConnecting ? "desk.connect.title" : $"desk.set-up.title-{_step + 1}"];

    public override IReadOnlyList<Fact> Facts => _step switch
    {
        _ when _isConnecting => [new(string.Empty, _desk.Words["desk.connect.explain"])],
        0 when _registered is { } name => [new(string.Empty, _desk.Words["desk.connect.done", ("name", name)])],
        0 => [new(string.Empty, _desk.Words["desk.set-up.explain"]), new(string.Empty, _desk.Words["desk.set-up.old-records"], FactKind.Warning)],
        1 => [new(string.Empty, _desk.Words["desk.set-up.test-mode"], FactKind.Warning)],
        _ => [new(string.Empty, _desk.Words["desk.set-up.pin-explain"])],
    };

    public override IReadOnlyList<Part> Parts => _step switch
    {
        _ when _isConnecting => [_connection],
        0 => [_name, _branch, _address, _code, _language],
        1 => [_area, _registration, _cash, _digital],
        2 => [_person, _pin],
        _ => [_repeated],
    };

    public override IReadOnlyList<DeskAction> Actions
    {
        get
        {
            if (_isConnecting)
            {
                return
                [
                    new(_desk.Words["desk.connect.go"], DeskKey.Enter, ConnectAsync, () => _connection.Trimmed.Length > 0) { IsMain = true },
                    new(_desk.Words["sign-in.back"], DeskKey.Escape, GoBackAsync),
                ];
            }

            var next = new DeskAction(_desk.Words[_step == LastStep ? "desk.set-up.go" : "desk.set-up.next"], DeskKey.Enter, NextAsync, IsFilledIn) { IsMain = true };

            // Another language begins again, so it can only be chosen at the beginning.
            if (_step > 0) return [next, new(_desk.Words["sign-in.back"], DeskKey.Escape, GoBackAsync)];
            var language = new DeskAction(_desk.Words["language"], DeskKey.F12, _desk.SwitchLanguageAsync);
            return _registered is null ? [next, new(_desk.Words["desk.connect"], DeskKey.F2, BeginConnectingAsync), new(_desk.Words["desk.restore.backup"], DeskKey.F3, RestoreAsync), language] : [next, language];
        }
    }

    internal override Func<Task>? Back => _step == 0 && !_isConnecting ? null : GoBackAsync;

    private static decimal? ReadRate(TextPart field) =>
        decimal.TryParse(field.Trimmed, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate) ? rate : null;

    private bool IsFilledIn() => _step switch
    {
        0 => _name.Trimmed.Length > 0 && _address.Trimmed.Length > 0 && _code.Trimmed.Length > 0,
        1 => ReadRate(_cash) is not null && ReadRate(_digital) is not null,
        2 => _person.Trimmed.Length > 0 && _pin.Text.Length > 0,
        _ => _repeated.Text.Length > 0,
    };

    private void Suggest()
    {
        var area = (TaxArea)_area.Chosen!.Subject!;
        _cash.Text = Text(area.Cash);
        _digital.Text = Text(area.Digital);

        static string Text(decimal? rate) => rate?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private Task GoBackAsync()
    {
        TurnTo(_isConnecting ? 0 : _step - 1);
        return Task.CompletedTask;
    }

    private Task BeginConnectingAsync()
    {
        _isConnecting = true;
        Activate(_connection);
        Refresh();
        return Task.CompletedTask;
    }

    private Task RestoreAsync() => _desk.GoAsync(new RestoreScreen(_desk, _begin, () =>
    {
        _begin();
        return Task.CompletedTask;
    }));

    /// <summary>What our team entered is filled in. The rates of tax and the PIN are still entered here.</summary>
    private async Task ConnectAsync()
    {
        ConnectedSite site;
        try
        {
            site = await _desk.Client.ConnectSiteAsync(_connection.Trimmed, _desk.Session).ConfigureAwait(true);
        }
        catch (SiteRefusedException refusal)
        {
            _desk.Say(_desk.Words.Explain(refusal.Code, refusal.Message), isBad: true);
            return;
        }

        if (site.IsReplacement)
        {
            var takeover = await _desk.Client.FindTakeoverAsync(_desk.Session).ConfigureAwait(true);
            await _desk.GoAsync(new ReplaceScreen(_desk, takeover, _begin) { Branch = site.Settings.SiteName }).ConfigureAwait(true);
            return;
        }

        (_business, _site, _owner, _registered) = (site.BusinessId, site.SiteId, site.OwnerId, site.Settings.BusinessName);
        (_name.Text, _branch.Text, _address.Text, _code.Text) = (site.Settings.BusinessName, site.Settings.SiteName, site.Settings.Address, site.Settings.SiteCode);
        _person.Text = site.Settings.Staff.Single(s => s.UserId == _owner).Name;
        _language.Choose(r => Equals(r.Subject, site.Settings.Language));
        _area.Choose(r => ((TaxArea)r.Subject!).Code == site.Settings.Authority.Code);
        Suggest();
        TurnTo(0);
    }

    private void TurnTo(int step)
    {
        (_step, _isConnecting) = (step, false);
        Activate(Parts[0]);
        Refresh();
    }

    private async Task NextAsync()
    {
        try
        {
            Check();
        }
        catch (RefusedException refusal)
        {
            _desk.Say(_desk.Words.Explain(refusal.Code, refusal.Message), isBad: true);
            return;
        }

        if (_step < LastStep)
        {
            TurnTo(_step + 1);
            return;
        }

        if (_repeated.Text != _pin.Text)
        {
            (_pin.Text, _repeated.Text) = (string.Empty, string.Empty);
            TurnTo(LastStep - 1);
            Activate(_pin);
            _desk.Say(_desk.Words["desk.set-up.pin-different"], isBad: true);
            return;
        }

        await SetUpAsync().ConfigureAwait(true);
    }

    /// <summary>Uses the rules of the engine for this step, long before the last one.</summary>
    private void Check()
    {
        if (_step == 0) SiteSettings.CheckCode(Code);
        if (_step == 1) _ = (new TaxRate(ReadRate(_cash)!.Value), new TaxRate(ReadRate(_digital)!.Value));
        if (_step == 2) PinHasher.CheckPin(new SecretText(_pin.Text));
    }

    private string Code => _code.Trimmed.ToUpperInvariant();

    private async Task SetUpAsync()
    {
        var (owner, pin) = (new StaffInfo(_owner, _person.Trimmed, StaffRole.Owner), new SecretText(_pin.Text));
        try
        {
            await _desk.Client.SetUpAsync(_business, _site, owner, CreateSettings(), pin, _desk.Words["desk.set-up.device"], _desk.Session).ConfigureAwait(true);
        }
        catch (SiteRefusedException refusal) when (refusal.Code == "settings.exist")
        {
            // Someone else was faster, or an answer got lost and something was changed since.
            _begin();
            throw;
        }

        _ = await _desk.Client.SignInAsync(owner, pin, _desk.Session).ConfigureAwait(true);
        await RecoveryKeyPage.ShowAsync(_desk, pin, _begin).ConfigureAwait(true);
    }

    private SiteSettings CreateSettings()
    {
        var area = (TaxArea)_area.Chosen!.Subject!;

        // Before five in the morning, it is still the business day before.
        var start = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_desk.Time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi")).DateTime).AddDays(-1);
        return new SiteSettings
        {
            BusinessName = _name.Trimmed,
            SiteName = _branch.Trimmed.Length > 0 ? _branch.Trimmed : _name.Trimmed,
            SiteCode = Code,
            Address = _address.Trimmed,
            TaxRegistration = _registration.Trimmed.Length > 0 ? _registration.Trimmed : null,
            TimeZone = "Asia/Karachi",
            Language = (string)_language.Chosen!.Subject!,
            Authority = new TaxAuthority(area.Code, area.Basis),

            // Nobody confirmed the rates yet, and only a confirmed one can be used for real.
            Mode = OperatingMode.Test,
            TaxRules = [Rule(PaymentKind.Cash, _cash), Rule(PaymentKind.Digital, _digital)],
            Modules = ShippedModules.AtStart,
            Staff = [new StaffMember(_owner, _person.Trimmed, StaffRole.Owner)],
        };

        TaxRule Rule(PaymentKind kind, TextPart rate) => new(area.Code, "standard", kind, new TaxRate(ReadRate(rate)!.Value), start, null);
    }
}
