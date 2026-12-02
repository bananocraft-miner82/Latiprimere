using System.Text.Json.Serialization;

namespace Latiprimere.Demo.Settings;

/// <summary>
/// The settings' JSON, written by a source generator, so reading and writing them needs no reflection and survives
/// trimming and Native AOT. A null where the settings don't allow one makes the file unreadable, not half read.
/// </summary>
[JsonSourceGenerationOptions(
	WriteIndented = true,
	PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
	RespectNullableAnnotations = true,
	UseStringEnumConverter = true)]
[JsonSerializable(typeof(DemoSettings))]
internal sealed partial class DemoSettingsJsonContext : JsonSerializerContext
{
}
