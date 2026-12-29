using System.Text.Json.Serialization;

namespace App.Updates.Programs;

/// <summary>Reads and writes the small files of the launcher. The code for it is made when the program is built.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(ProgramState))]
internal sealed partial class UpdateJson : JsonSerializerContext;
