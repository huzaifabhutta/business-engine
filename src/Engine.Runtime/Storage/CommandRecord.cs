using Engine.Contracts.Commands;

namespace Engine.Runtime.Storage;

/// <summary>A command that was carried out, with its result, so that a repeat gets the same answer.</summary>
/// <param name="Context">Who sent it, from where and when.</param>
/// <param name="Type">The kind of command.</param>
/// <param name="Fingerprint">Shows whether a repeat has the same content.</param>
/// <param name="ResultJson">The first result.</param>
public sealed record CommandRecord(CommandContext Context, string Type, string Fingerprint, string ResultJson);
