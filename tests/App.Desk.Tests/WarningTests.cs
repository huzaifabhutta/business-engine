namespace App.Desk.Tests;

public sealed class WarningTests
{
    [Fact]
    public async Task The_window_warns_when_the_online_copy_is_old_and_says_what_to_do()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");
        await cashier.DoesNotSeeAsync("The online copy is more than one day old.");
        await node.DamageAsync(
            "INSERT INTO sync_state (business_id, site_id, confirmed_number, last_success_at, difference_count) SELECT business_id, site_id, 0, '2026-01-01T10:00:00.0000000Z', 0 FROM site_settings LIMIT 1");
        await cashier.SeesAsync("⚠ The online copy is more than one day old. Check the internet connection of the main computer.");

        // It goes away by itself, so the app still looks.
        await node.DamageAsync($"UPDATE sync_state SET last_success_at = '{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss}.0000000Z'");
        await cashier.DoesNotSeeAsync("The online copy is more than one day old.");
    }
}
