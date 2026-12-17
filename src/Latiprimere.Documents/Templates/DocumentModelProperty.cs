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

	/// <summary>The type of the value it holds, if known.</summary>
	private readonly Type? valueType;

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
	/// Gets the type of the value it holds, such as <see cref="DateTime"/> or <see cref="Nullable{T}"/> of
	/// <see cref="decimal"/>, or <see langword="null"/> if it isn't known or the property isn't a
	/// <see cref="DocumentModelPropertyKind.Value"/>.
	/// </summary>
	/// <remarks>
	/// Filling a template doesn't need it: a value is formatted as it comes. Tools do, such as the visual designer,
	/// which offers formats and makes up sample values to suit it (ADR 0081, D9). The source generator sets it for
	/// every value whose type the context can name; a <see cref="DocumentModelDescription"/> sets it from the
	/// description's sort of value: <see cref="string"/>, <see cref="decimal"/>, <see cref="DateTime"/>,
	/// <see cref="TimeSpan"/> or <see cref="bool"/>.
	/// </remarks>
	/// <exception cref="ArgumentException">Set on a property that isn't a value.</exception>
	public Type? ValueType
	{
		get
		{
			return this.valueType;
		}

		init
		{
			if (value is not null && this.Kind != DocumentModelPropertyKind.Value)
			{
				throw new ArgumentException(ExceptionMessages.FormatModelPropertyValueType(this.Name), nameof(value));
			}

			this.valueType = value;
		}
	}

	/// <summary>
	/// Gets what the property is, in a sentence for people, such as the summary of its documentation comment, or
	/// <see langword="null"/>.
	/// </summary>
	/// <remarks>
	/// Filling a template doesn't use it. A model description carries the summaries of the properties' documentation
	/// comments, which the visual designer shows beside them (ADR 0081, D9).
	/// </remarks>
	public string? Summary { get; init; }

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
