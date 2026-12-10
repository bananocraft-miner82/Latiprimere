using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// A property of a model's type, as a template reads it: its name, what it holds, and how to read it without
/// reflection, so it works under trimming and Native AOT (ADR 0079, T4).
/// </summary>
/// <remarks>
/// The source generator for <see cref="DocumentModelContext"/> makes these; they can also be made by hand.
/// </remarks>
public sealed class DocumentModelProperty
{
	/// <summary>Reads the property from an instance of its type.</summary>
	private readonly Func<object, object?> getValue;

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentModelProperty"/> class.
	/// </summary>
	/// <param name="name">The name a template's paths use: the property's own.</param>
	/// <param name="kind">What it holds.</param>
	/// <param name="type">For <see cref="DocumentModelPropertyKind.Object"/>, the object's type; for
	/// <see cref="DocumentModelPropertyKind.Collection"/>, its items'; otherwise <see langword="null"/>.</param>
	/// <param name="getValue">Reads the property from an instance of the type it belongs to; for a collection, gives
	/// an <see cref="System.Collections.IEnumerable"/>.</param>
	/// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="getValue"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The name isn't one a path can use, the kind isn't defined, or the type is
	/// given where it isn't wanted, or not where it is.</exception>
	public DocumentModelProperty(string name, DocumentModelPropertyKind kind, DocumentModelType? type, Func<object, object?> getValue)
	{
		ArgumentNullException.ThrowIfNull(name);
		ArgumentNullException.ThrowIfNull(getValue);

		if (PlaceholderPath.Parse(name) is not { FromRoot: false, IsIndex: false, Names.Length: 1 })
		{
			throw new ArgumentException(ExceptionMessages.FormatPlaceholderPathInvalid(name), nameof(name));
		}

		if (!Enum.IsDefined(kind) || (type is null) == (kind is DocumentModelPropertyKind.Object or DocumentModelPropertyKind.Collection))
		{
			throw new ArgumentException(ExceptionMessages.FormatModelPropertyInvalid(name), nameof(type));
		}

		this.Name = name;
		this.Kind = kind;
		this.Type = type;
		this.getValue = getValue;
	}

	/// <summary>
	/// Gets the property's name.
	/// </summary>
	public string Name { get; }

	/// <summary>
	/// Gets what the property holds.
	/// </summary>
	public DocumentModelPropertyKind Kind { get; }

	/// <summary>
	/// Gets the type of the object it holds, or of its collection's items, or <see langword="null"/> for a value or an
	/// image.
	/// </summary>
	public DocumentModelType? Type { get; }

	/// <summary>
	/// Reads the property.
	/// </summary>
	/// <param name="instance">An instance of the type it belongs to.</param>
	/// <returns>Its value, or <see langword="null"/>.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
	public object? GetValue(object instance)
	{
		ArgumentNullException.ThrowIfNull(instance);

		return this.getValue(instance);
	}
}
