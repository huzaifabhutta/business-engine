using App.Desk.Parts;
using App.Desk.Payments;
using App.Printing;
using App.Printing.Layout;
using App.Site.Health;
using Engine.Contracts.Devices;

namespace App.Desk.Control;

/// <summary>The page of the control panel that shows how a phone or tablet connects, and lets it in.</summary>
internal sealed class PhonesScreen : ControlScreen, IPictureScreen
{
    /// <summary>Large enough for the camera of a cheap phone, one step away.</summary>
    private const int CodeWidth = 360;

    private readonly ListPart _list;
    private string? _drawn;

    public PhonesScreen(ControlWork work)
        : base(work, ControlPage.Phones) => _list = new ListPart(Words["devices.others"], row => OpenAsync(row.Subject)) { Shape = ListShape.Wide, Take = (row, _) => OpenAsync(row.Subject) };

    public override IReadOnlyList<Fact> Facts => Work.Sharing switch
    {
        { Address: { } address } sharing =>
        [
            new(string.Empty, Words["desk.control.connect"], FactKind.Figure),
            new(string.Empty, Words["desk.control.connect-1"]),
            new(Words["desk.control.connect-2"], address, FactKind.Large),
            new(string.Empty, Words["desk.control.connect-3"]),
            .. sharing.Fingerprint is { } fingerprint ? [new Fact(Words["devices.compare"], fingerprint, FactKind.Hint)] : Array.Empty<Fact>(),
            .. Work.MayChange ? [new Fact(string.Empty, Words["desk.control.private"], FactKind.Hint)] : Array.Empty<Fact>(),
        ],
        { IsOn: true } => [new(string.Empty, Words["sharing.no-network"], FactKind.Warning)],
        { } sharing => [new(string.Empty, Words["devices.only-here"], FactKind.Figure), .. sharing.CanChange ? [new Fact(string.Empty, Words["sharing.explain"])] : Array.Empty<Fact>()],
        null when Work.Describe(SitePart.Sharing) is { } row => [new(string.Empty, row.Middle!), new(string.Empty, row.Detail!, FactKind.Hint)],
        _ => [new(string.Empty, Words["desk.state.Changing"])],
    };

    /// <summary>The address as a code, so that nobody has to type it into a tablet.</summary>
    public IReadOnlyList<DotImage> Picture { get; private set; } = [];

    protected override IReadOnlyList<Part> Main => Work.Devices.Count == 0 ? [] : [_list];

    protected override IReadOnlyList<DeskAction> Own => Work.Sharing is { CanChange: true } sharing
        ? [new(Words[sharing.IsOn ? "sharing.stop" : "sharing.start"], DeskKey.F5, () => Work.ShareAsync(!sharing.IsOn)) { IsMain = !sharing.IsOn }] : [];

    protected override void Fill()
    {
        _list.Fill(Work.Devices.OrderBy(d => d.State).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).Select(Describe));

        // The same picture stays, so that it does not flicker under the camera.
        if (Work.Sharing?.Address == _drawn) return;
        _drawn = Work.Sharing?.Address;
        Picture = _drawn is { } address && QrPicture.Draw(address, CodeWidth, CodeWidth) is { } code ? [code] : [];
    }

    private Row Describe(DeviceInfo device)
    {
        var isThis = device.DeviceId == Desk.Client.Identity.DeviceId;
        return new($"{device.Name} · {DeviceForm.ShortCode(device.DeviceId)}")
        {
            Group = Words[$"devices.{device.State}"],
            Detail = string.Join(" · ", new[]
            {
                device.Use == DeviceUse.Display ? Words["devices.use-Display"] : null,
                device.StationCode is { } station ? $"{Words["devices.station"]}: {station}" : null,
            }.OfType<string>()) is { Length: > 0 } detail ? detail : null,
            Middle = isThis ? Words["devices.this"] : device.State == DeviceState.Waiting ? Words["desk.control.same-code"] : null,
            Tone = device.State switch { DeviceState.Waiting => RowTone.Due, DeviceState.Approved => RowTone.Ready, _ => RowTone.None },
            IsFaint = device.State == DeviceState.Blocked,
            Choices = device.State switch
            {
                DeviceState.Waiting => [new(Words["devices.approve"], string.Empty, true)],
                DeviceState.Approved when !isThis => [new(Words["devices.block"], string.Empty, true)],
                _ => [],
            },
            Subject = device.DeviceId,
        };
    }

    private Task OpenAsync(object? subject)
    {
        if (Work.Devices.FirstOrDefault(d => d.DeviceId.Equals(subject)) is { } device) new DeviceForm(Desk).Open(device);
        return Task.CompletedTask;
    }
}
