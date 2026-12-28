using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Engine.Runtime.Audit;

/// <summary>One link of the audit chain.</summary>
public sealed record AuditEntry
{
    /// <summary>The fingerprint before the first entry.</summary>
    public const string Start = "";

    /// <summary>Counts up without gaps for each site on each node.</summary>
    public required long Sequence { get; init; }

    /// <summary>The business.</summary>
    public required Guid BusinessId { get; init; }

    /// <summary>The site.</summary>
    public required Guid SiteId { get; init; }

    /// <summary>The computer that wrote it.</summary>
    public required Guid NodeId { get; init; }

    /// <summary>When it was written.</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Who did it.</summary>
    public required Guid UserId { get; init; }

    /// <summary>The device they used.</summary>
    public required Guid DeviceId { get; init; }

    /// <summary>The command it belongs to.</summary>
    public required Guid CommandId { get; init; }

    /// <summary>For example "sale.completed".</summary>
    public required string Action { get; init; }

    /// <summary>What it was done to.</summary>
    public Guid? SubjectId { get; init; }

    /// <summary>What changed.</summary>
    public required string DetailsJson { get; init; }

    /// <summary>The fingerprint of the entry before this one.</summary>
    public required string PreviousFingerprint { get; init; }

    /// <summary>Calculates the fingerprint, which changes if anything in this entry or before it changes.</summary>
    /// <returns>A SHA-256 value.</returns>
    public string CalculateFingerprint()
    {
        var content = string.Join('\n', Parts());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }

    // Only the details are free text, and JSON has no line breaks of its own, so two entries cannot give the same content.
    private string[] Parts() =>
    [
        PreviousFingerprint, Sequence.ToString(CultureInfo.InvariantCulture), $"{BusinessId}", $"{SiteId}", $"{NodeId}",
        At.UtcDateTime.ToString("O", CultureInfo.InvariantCulture), $"{UserId}", $"{DeviceId}", $"{CommandId}", Action, $"{SubjectId}", DetailsJson,
    ];
}
