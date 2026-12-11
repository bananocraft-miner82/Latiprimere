using Microsoft.CodeAnalysis;

namespace Latiprimere.Documents.Generators;

/// <summary>
/// What a type holds, as a template uses it, or why a template can't.
/// </summary>
/// <param name="Kind">What it holds: <see cref="ModelKinds"/>.</param>
/// <param name="Element">For an object, its type; for a collection, its items' type; otherwise
/// <see langword="null"/>.</param>
/// <param name="Reason">Why a template can't use it, or <see langword="null"/> if it can.</param>
internal readonly record struct Classified(int Kind, INamedTypeSymbol? Element, string? Reason)
{
	/// <summary>
	/// Gives a value or an image.
	/// </summary>
	/// <param name="kind">Which.</param>
	/// <returns>What it holds.</returns>
	public static Classified Of(int kind)
	{
		return new Classified(kind, null, null);
	}

	/// <summary>
	/// Gives an object.
	/// </summary>
	/// <param name="type">Its type.</param>
	/// <returns>What it holds.</returns>
	public static Classified Object(INamedTypeSymbol type)
	{
		return new Classified(ModelKinds.Object, type, null);
	}

	/// <summary>
	/// Gives a collection of objects.
	/// </summary>
	/// <param name="item">Its items' type.</param>
	/// <returns>What it holds.</returns>
	public static Classified Collection(INamedTypeSymbol item)
	{
		return new Classified(ModelKinds.Collection, item, null);
	}

	/// <summary>
	/// Gives something a template can't use.
	/// </summary>
	/// <param name="reason">Why.</param>
	/// <returns>Why not.</returns>
	public static Classified Skipped(string reason)
	{
		return new Classified(ModelKinds.Value, null, reason);
	}
}
