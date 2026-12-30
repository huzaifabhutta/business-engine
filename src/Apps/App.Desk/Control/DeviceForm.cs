using App.Desk.Parts;
using Engine.Contracts.Devices;

namespace App.Desk.Control;

/// <summary>Lets a tablet or another computer in, or blocks it.</summary>
/// <param name="desk">The app.</param>
internal sealed class DeviceForm(Desk desk)
{
    /// <summary>Compared by eye with what the device shows, so that nobody approves a stranger.</summary>
    public static string ShortCode(Guid deviceId) => $"{deviceId}"[^4..].ToUpperInvariant();

    public void Open(DeviceInfo device)
    {
        if (device.State == DeviceState.Waiting) Approve(device);
        if (device.State == DeviceState.Approved && device.DeviceId != desk.Client.Identity.DeviceId) Block(device);
    }

    private void Approve(DeviceInfo device)
    {
        var station = new TextPart(desk.Words["devices.station"]) { Hint = desk.Words["devices.station-hint"], Longest = 10, IsLeftToRight = true };
        var form = new DeskForm($"{device.Name}, {ShortCode(device.DeviceId)}", station);
        form.Do =
        [
            new(desk.Words["devices.approve"], DeskKey.Enter, () => ApproveAsync(station.Trimmed.Length > 0 ? station.Trimmed.ToUpperInvariant() : null, DeviceUse.Staff)) { IsMain = true },
            .. desk.HasDisplays ? [new DeskAction(desk.Words["devices.approve-display"], DeskKey.F8, () => ApproveAsync(null, DeviceUse.Display))] : Array.Empty<DeskAction>(),
        ];
        desk.Open(form);

        Task ApproveAsync(string? code, DeviceUse use) => DoAsync(form, () => desk.Client.SendAsync(new ApproveDevice(device.DeviceId, code, use), desk.Session));
    }

    private void Block(DeviceInfo device)
    {
        var reason = new TextPart(desk.Words["devices.reason"]);
        var form = new DeskForm($"{desk.Words["devices.block"]}: {device.Name}", reason);
        form.Do = [new(desk.Words["devices.block"], DeskKey.Enter, () => DoAsync(form, () => desk.Client.SendAsync(
            new BlockDevice(device.DeviceId, reason.Trimmed), desk.Session)), () => reason.Trimmed.Length > 0) { IsMain = true, IsDanger = true }];
        reason.Typed = form.Update;
        desk.Open(form);
    }

    private async Task DoAsync(DeskForm form, Func<Task> work)
    {
        await work().ConfigureAwait(true);
        desk.Close(form);
    }
}
