namespace Latiprimere.Documents.Generators.Json;

/// <summary>
/// What a JSON value is.
/// </summary>
internal enum JsonNodeKind
{
	/// <summary>An object.</summary>
	Object,

	/// <summary>An array.</summary>
	Array,

	/// <summary>A string.</summary>
	String,

	/// <summary>A number, <c>true</c>, <c>false</c> or <c>null</c>.</summary>
	Other,
}
