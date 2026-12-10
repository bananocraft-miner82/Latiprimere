namespace Latiprimere.Documents.Generators;

/// <summary>
/// What a property holds, as <c>DocumentModelPropertyKind</c> numbers it.
/// </summary>
internal static class ModelKinds
{
	/// <summary>A value printed as text.</summary>
	public const int Value = 0;

	/// <summary>An object with properties of its own.</summary>
	public const int Object = 1;

	/// <summary>A collection of objects.</summary>
	public const int Collection = 2;

	/// <summary>An image's bytes.</summary>
	public const int Image = 3;

	/// <summary>
	/// Gives a kind's name in <c>DocumentModelPropertyKind</c>.
	/// </summary>
	/// <param name="kind">The kind.</param>
	/// <returns>Its name.</returns>
	public static string Name(int kind)
	{
		return kind switch
		{
			ModelKinds.Object     => "Object",
			ModelKinds.Collection => "Collection",
			ModelKinds.Image      => "Image",
			_                     => "Value",
		};
	}
}
