using System.Text.Json;
using System.Text.Json.Serialization;
using Engine.Runtime.Json;

namespace App.Web.Json;

/// <summary>How the API reads and writes JSON.</summary>
public static class ApiJson
{
    /// <summary>The settings to use everywhere.</summary>
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(EngineJson.Options)
        {
            // A misspelled "discount" must be an error, not a sale without a discount.
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };
        options.Converters.Insert(0, new AmountConverter());
        options.Converters.Insert(0, new SignInResultConverter());
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
