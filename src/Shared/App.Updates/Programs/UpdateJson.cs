using System.Text.Json.Serialization;
using App.Updates.Packages;

namespace App.Updates.Programs;

/// <summary>Reads and writes the small files of the launcher. The code for it is made when the program is built.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(PackageInfo))]
[JsonSerializable(typeof(ProgramState))]
[JsonSerializable(typeof(SignedPackage))]
internal sealed partial class UpdateJson : JsonSerializerContext;
