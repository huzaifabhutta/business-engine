using Microsoft.Extensions.Hosting;

namespace App.Site.Sharing;

/// <summary>An additional address begins and ends with the program. It does not listen to Windows or the keyboard itself.</summary>
internal sealed class NoLifetime : IHostLifetime
{
    /// <inheritdoc/>
    public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
