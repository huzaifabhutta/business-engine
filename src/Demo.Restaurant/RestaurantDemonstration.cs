using App.DemoKit;

namespace Demo.Restaurant;

/// <summary>An invented restaurant with its guests.</summary>
/// <param name="time">When it plays.</param>
public sealed class RestaurantDemonstration(DemoTime time) : IDemoBusiness
{
    private readonly DemoRestaurant _restaurant = new(time.Clock);
    private readonly DemoStory _story = new(time.Today);
    private DemoDay? _day;

    /// <inheritdoc/>
    public DemoSite Site => new(_restaurant.Business, _restaurant.Site, _restaurant.Counter, _restaurant.Owner.UserId, time.Today);

    /// <inheritdoc/>
    public void Use(DemoProgram program) => _restaurant.Program = program;

    /// <inheritdoc/>
    public Task SetUpAsync(CancellationToken cancel) => _restaurant.SetUpAsync(cancel);

    /// <inheritdoc/>
    public Task PlayDayAsync(DateOnly day, DateTimeOffset? until, CancellationToken cancel)
    {
        _day = new DemoDay(_restaurant, _story, time.Clock, day, time.Offset);
        return _day.PlayAsync(until, cancel);
    }

    /// <inheritdoc/>
    public Task ContinueAsync(DateTimeOffset now, CancellationToken cancel) => _day!.SeatGuestsAsync(now, cancel);
}
