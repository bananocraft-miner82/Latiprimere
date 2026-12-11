using System.Diagnostics.CodeAnalysis;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// What a model's property holds, which says where a template can use it (ADR 0079, T4).
/// </summary>
public enum DocumentModelPropertyKind
{
	/// <summary>A value printed as text, such as a string, a number or a date, and tested by conditions.</summary>
	Value = 0,

	/// <summary>An object with properties of its own, reached along a path.</summary>
	[SuppressMessage("Naming", "CA1720:Identifier contains type name", Justification = "An object in the model, as JSON names one; it isn't System.Object.")]
	Object = 1,

	/// <summary>A collection of objects, which an element or a table's row is repeated for.</summary>
	Collection = 2,

	/// <summary>An image's bytes: a <c>byte[]</c>, <see cref="ReadOnlyMemory{T}"/> of bytes or
	/// <see cref="Stream"/>.</summary>
	Image = 3,
}
