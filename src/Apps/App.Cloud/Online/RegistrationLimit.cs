using Engine.Contracts.Commands;

namespace App.Cloud.Online;

/// <summary>How many businesses can be registered in one day, wherever they come from. Nobody can fill the cloud from many addresses.</summary>
/// <param name="time">The clock.</param>
internal sealed class RegistrationLimit(TimeProvider time)
{
    /// <summary>Far more than ever registered in one day.</summary>
    public const int MostInDay = 200;

    private readonly Lock _lock = new();
    private DateOnly _day;
    private int _count;

    /// <summary>Counts one registration.</summary>
    public void Count()
    {
        lock (_lock)
        {
            var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
            if (today != _day) (_day, _count) = (today, 0);
            if (_count == MostInDay) throw new CommandRefusedException("registration.paused", "No more businesses can be registered today. Try again tomorrow, or contact support.");
            _count++;
        }
    }
}
