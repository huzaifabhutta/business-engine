using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace App.Site.Tests.Taxes;

/// <summary>Sends everyone on to another address.</summary>
internal sealed class RedirectingService : IAsyncDisposable
{
    private readonly WebApplication _web;

    private RedirectingService(WebApplication web) => _web = web;

    public Uri Address => new(_web.Urls.First());

    public static async Task<RedirectingService> StartAsync(Uri target)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var web = builder.Build();
        web.MapFallback(http =>
        {
            http.Response.Redirect(new Uri(target, http.Request.Path).ToString(), permanent: false, preserveMethod: true);
            return Task.CompletedTask;
        });
        await web.StartAsync();
        return new RedirectingService(web);
    }

    public ValueTask DisposeAsync() => _web.DisposeAsync();
}
