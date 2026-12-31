using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using App.DemoKit;
using App.Printing.Printers;
using App.Screens;
using App.Shipped;
using App.Site.Backups;
using App.Site.Demonstration;
using App.Site.Health;
using App.Site.Practice;
using App.Site.Printing;
using App.Site.Secrets;
using App.Site.Updates;
using App.Updates;
using App.Updates.Exchange;
using App.Updates.Programs;
using Engine.Contracts.Modules;
using Engine.Contracts.Tax;
using Engine.Runtime.Security;
using Engine.Runtime.Taxes;
using Engine.Sync;
using Microsoft.AspNetCore.Http;

namespace App.Site;

/// <summary>How a site node starts.</summary>
/// <param name="DataFolder">Where the database and the logs are.</param>
public sealed record SiteNodeOptions(string DataFolder)
{
    /// <summary>Explains the program.</summary>
    public const string Usage =
        """
        App.Site [--data FOLDER] [--address http://127.0.0.1:5080] [--backups FOLDER]
        App.Site --cloud https://ADDRESS [--data FOLDER] [--address http://127.0.0.1:5080] [--backups FOLDER]
        App.Site --demo [--data FOLDER] [--address http://127.0.0.1:5080]
        App.Site --restore BACKUP-FILE [--data FOLDER]
        App.Site --replace --cloud https://… [--data FOLDER]
        App.Site --recover OLD-FOLDER [--data FOLDER]
        App.Site --renew-access STATION [--data FOLDER]
        App.Site --write-api-file FILE

        --cloud sends a copy of all records there, once this computer was connected with the code of a registered business, or with a key in the
          file cloud-key in the data folder.
        --backups names another place for the encrypted backups of each night, such as a second disk. Otherwise they are in the data folder.
        --restore puts a backup in the place of the records, while the program is stopped. The records that are there now are kept aside.
          On another computer, it asks for the recovery key, which is in the file recovery-key in the data folder of the first one.
        --replace makes this computer the main computer of a site whose old one broke. It asks for the code of our support, and gets all
          records from the cloud. If the connection breaks, do the same again.
        --recover adds what the old computer had not sent before it was replaced. It needs the data folder of that computer, for example from its
          disk, or a backup from it. The program must be stopped. The old files are not changed, and doing it twice does no harm.
        --renew-access gives an owner a new PIN, and connects the browser of this computer as a counter. The program must be stopped.
        --demo makes an invented business with eight weeks of sales, in a folder of its own.

        Only this computer can connect, until a manager shares it over Wi-Fi in the control panel of the Windows app. An address such as
        http://0.0.0.0:5080 shares it from the start. What other devices send is always encrypted.
        """;

    /// <summary>
    /// Where to listen. An address for others means that they may connect from the start. Even then, everything that they send is encrypted.
    /// </summary>
    public string Address { get; init; } = $"http://127.0.0.1:{ThisProgram.Port}";

    /// <summary>The modules that are shipped with the program.</summary>
    public IReadOnlyList<IModule> Modules { get; init; } = ShippedModules.All;

    /// <summary>Which applications the browser of a device can open here.</summary>
    public IReadOnlyList<ScreenApplication> Applications { get; init; } = ScreenApplication.OfSite;

    /// <summary>What the kinds of business add to these applications.</summary>
    internal IReadOnlyList<BusinessPages> Pages => BusinessPages.Find(Modules.Select(m => (m.Name, m.GetType().Assembly)));

    /// <summary>Where a copy of all records is sent, or null for nowhere.</summary>
    public Uri? Cloud { get; init; }

    /// <summary>Where the backups go, or null for the data folder.</summary>
    public string? BackupFolder { get; init; }

    /// <summary>The tax authorities that can be reached. None unless the program names them, so that no test ever sends an invoice by accident.</summary>
    public IReadOnlyList<ITaxConnector> Connectors { get; init; } = [];

    /// <summary>Encrypts the secrets of this computer. On Windows, the program does not keep any without it.</summary>
    public ISecretProtection? Protection { get; init; }

    /// <summary>What people type to start this program, for the instructions on the screen.</summary>
    public string Program { get; init; } = "App.Site";

    /// <summary>The clock.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>How long it takes to try out one PIN. Only tests use fewer rounds.</summary>
    internal int PinRounds { get; init; } = PinHasher.StandardRounds;

    /// <summary>How long to wait for a tax authority.</summary>
    internal TaxSenderTimes TaxTimes { get; init; } = new();

    /// <summary>The printers that this computer knows by a name, or null if it knows none. Only the Windows app has it.</summary>
    public ISpooler? Spooler { get; init; }

    /// <summary>Makes the connection to a printer.</summary>
    internal Func<LinkedPrinter, ISpooler?, IPrinter> ConnectPrinter { get; init; } = PrinterConnection.Create;

    /// <summary>Tells whether a printer may be at an address of the network.</summary>
    internal Func<IPAddress, CancellationToken, Task<bool>> TryPrinter { get; init; } = PrinterSearch.AnswersAsync;

    /// <summary>How long printing waits.</summary>
    internal PrintTimes PrintTimes { get; init; } = new();

    /// <summary>How often to look whether a backup is due.</summary>
    internal BackupTimes BackupTimes { get; init; } = new();

    /// <summary>
    /// The public keys of the online service for licences. A program that was built without any asks for no licence, such as here and in tests.
    /// </summary>
    internal IReadOnlyList<string> LicenceKeys { get; init; } = BuiltInKeys.Licences;

    /// <summary>The folder with all installed versions, or null if this program was not installed.</summary>
    internal ProgramFolder? Programs { get; init; } = ProgramFolder.Around(AppContext.BaseDirectory);

    /// <summary>The kind of this computer, as the names of updates have it.</summary>
    internal string ComputerKind { get; init; } = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();

    /// <summary>How often to look for updates.</summary>
    internal UpdateTimes UpdateTimes { get; init; } = new();

    /// <summary>How often to look at the computer.</summary>
    internal HealthTimes HealthTimes { get; init; } = new();

    /// <summary>How often to look whether the licence has to be renewed.</summary>
    internal TimeSpan LicencePause { get; init; } = TimeSpan.FromHours(1);

    /// <summary>The folder of the real records, if this is the test database beside them.</summary>
    internal string? RealFolder { get; init; }

    /// <summary>Where the real one listens, if this is the test database beside it.</summary>
    internal int? RealPort { get; init; }

    /// <summary>Where the test database listens, for the port of the real one.</summary>
    internal Func<int, int> TestPort { get; init; } = port => port + 1;

    /// <summary>What to start for the test database, and its first words. It is this program once more.</summary>
    internal IReadOnlyList<string> SandboxProgram { get; init; } = SandboxServer.OwnProgram;

    /// <summary>How long to wait for the test database.</summary>
    internal SandboxTimes SandboxTimes { get; init; } = new();

    /// <summary>Finds the addresses of this computer in the networks of the building, the most useful one first.</summary>
    internal Func<IReadOnlyList<string>> ReadNetworks { get; init; } = NetworkAddress.ReadShared;

    /// <summary>How often to look whether the router gave this computer another address.</summary>
    internal TimeSpan SharingPause { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Whether nobody chose an address for other devices on purpose.</summary>
    internal bool IsOnlyForThisComputer => BindingAddress.Parse(Address).Host is "localhost" or "127.0.0.1" or "[::1]";

    /// <summary>Where this computer itself connects. Nothing leaves it there, so it needs no encryption.</summary>
    internal string OwnAddress => IsOnlyForThisComputer ? Address : $"http://127.0.0.1:{BindingAddress.Parse(Address).Port}";

    /// <summary>Whether others may connect at an address of this computer. Someone may have chosen a single one at the start.</summary>
    /// <param name="network">The address.</param>
    internal bool MayShare(string network) => IsOnlyForThisComputer || BindingAddress.Parse(Address).Host is var host && (host is "0.0.0.0" or "[::]" or "*" or "+" || host == network);

    /// <summary>Tells how many bytes are free on the disk of a file.</summary>
    internal Func<string, long?> ReadFreeSpace { get; init; } = DiskSpace.ReadFree;

    /// <summary>Where to write the description of the API, instead of starting.</summary>
    internal string? DescriptionFile { get; init; }

    /// <summary>The backup to restore, instead of starting.</summary>
    internal string? RestoreFile { get; init; }

    /// <summary>Whether to get the records from the cloud, instead of starting.</summary>
    internal bool IsReplacement { get; init; }

    /// <summary>The folder or backup of the replaced computer to get records from, instead of starting.</summary>
    internal string? RecoverySource { get; init; }

    /// <summary>The counter to connect again, instead of starting.</summary>
    internal string? AccessStation { get; init; }

    /// <summary>Whether to stop when the input ends. The launcher closes it, and Windows does if the launcher is gone.</summary>
    internal bool EndsWithInput { get; init; }

    /// <summary>Whether to start only once and without the outside world, to see whether this version works with the records.</summary>
    internal bool IsTrial { get; init; }

    /// <summary>Whether every sale waits until the disk has it. Only the invented weeks of a demonstration do not, while they are made.</summary>
    internal bool WaitsForDisk { get; init; } = true;

    /// <summary>Whether to show an invented business.</summary>
    public bool IsDemonstration { get; init; }

    /// <summary>Which kind of business a demonstration shows.</summary>
    public Func<DemoTime, IDemoBusiness> Demonstration { get; init; } = ShippedModules.Demonstrate;

    /// <summary>Whether to do one thing and end, instead of running the site.</summary>
    public bool IsForOneThing => DescriptionFile is not null || RestoreFile is not null || IsReplacement || RecoverySource is not null || AccessStation is not null || IsTrial;

    /// <summary>Reads what was typed after the name of the program.</summary>
    /// <param name="args">The words.</param>
    /// <returns>The options, or null if something is not understood.</returns>
    public static SiteNodeOptions? Read(IReadOnlyList<string> args)
    {
        var options = new SiteNodeOptions(ThisProgram.DataFolder);
        if (args.Contains("--demo"))
        {
            options = options with { IsDemonstration = true, DataFolder = DemoMaker.DefaultFolder };
            args = [.. args.Where(a => a != "--demo")];
        }

        if (args.Contains("--replace"))
        {
            options = options with { IsReplacement = true };
            args = [.. args.Where(a => a != "--replace")];
        }

        if (args.Contains(SiteSupervisor.UntilInputEnds))
        {
            options = options with { EndsWithInput = true };
            args = [.. args.Where(a => a != SiteSupervisor.UntilInputEnds)];
        }

        if (args.Contains(UpdateExchange.Trial))
        {
            options = options with { IsTrial = true };
            args = [.. args.Where(a => a != UpdateExchange.Trial)];
        }

        int? realPort = null;
        if (args.Count % 2 != 0) return null;
        for (var i = 0; i < args.Count; i += 2)
        {
            switch (args[i])
            {
                case "--data": options = options with { DataFolder = args[i + 1] }; break;
                case "--address": options = options with { Address = args[i + 1] }; break;
                case "--restore": options = options with { RestoreFile = args[i + 1] }; break;
                case "--recover": options = options with { RecoverySource = args[i + 1] }; break;
                case "--renew-access": options = options with { AccessStation = args[i + 1] }; break;
                case "--backups": options = options with { BackupFolder = args[i + 1] }; break;
                case "--cloud" when Uri.TryCreate(args[i + 1], UriKind.Absolute, out var cloud) && CloudConnection.IsSafe(cloud):
                    options = options with { Cloud = cloud };
                    break;
                case SandboxLines.Beside when int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var port): realPort = port; break;
                case "--write-api-file": options = options with { DescriptionFile = args[i + 1] }; break;
                default: return null;
            }
        }

        // The words name the folder of the real one. The records of the test database are in a folder there.
        if (realPort is not null) return options with { RealFolder = options.DataFolder, RealPort = realPort, DataFolder = Path.Combine(options.DataFolder, App.Site.DataFolder.TestName), Programs = null };
        // An invented business has nothing to send.
        if (!options.IsDemonstration) options = options with { Cloud = options.Cloud ?? BuiltInKeys.OnlineService };
        return options is { IsReplacement: true, Cloud: null } ? null : options;
    }
}
