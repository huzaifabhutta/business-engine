using App.Desk.Parts;

namespace App.Desk.Tests;

/// <summary>The app is still open when an update was installed.</summary>
public sealed class NewVersionTests
{
    [Fact]
    public async Task The_app_starts_again_as_soon_as_nobody_is_signed_in()
    {
        await using var node = await Cashier.OpenNodeAsync();
        var (isOutdated, starts) = (false, 0);
        await using var cashier = await Cashier.SignInAsync(node, "Sana", change: options => options with { IsOutdated = () => isOutdated, StartAgain = () => starts++ });
        isOutdated = true;
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(0, starts);
        await cashier.PressAsync(DeskKey.F11);
        for (var i = 0; starts == 0 && i < 200; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Equal(1, starts);
    }

    [Fact]
    public async Task While_it_shows_who_can_sign_in_it_notices_too()
    {
        await using var node = await Cashier.OpenNodeAsync();
        var (isOutdated, starts) = (false, 0);
        await using var cashier = await Cashier.SignInAsync(node, "Sana", change: options => options with { IsOutdated = () => isOutdated, StartAgain = () => starts++ });
        await cashier.PressAsync(DeskKey.F11);
        await cashier.SeesAsync("Sana");
        isOutdated = true;
        for (var i = 0; starts == 0 && i < 200; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.Equal(1, starts);
    }
}
