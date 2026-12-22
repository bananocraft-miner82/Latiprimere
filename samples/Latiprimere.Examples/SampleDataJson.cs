using System.Text.Json.Serialization;

namespace LatiprimereExamples;

/// <summary>
/// The sample data's JSON, written by a source generator, so writing it needs no reflection and survives trimming and
/// Native AOT.
/// </summary>
[JsonSerializable(typeof(Invoice))]
[JsonSerializable(typeof(Order))]
[JsonSerializable(typeof(Shipment))]
internal sealed partial class SampleDataJson : JsonSerializerContext;
