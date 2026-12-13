using System.Collections;
using System.Globalization;
using System.Text.Json;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// A value in a model, as a template reads it, whatever the model is made of (ADR 0079, T3 and T4).
/// </summary>
internal abstract class ModelNode
{
	/// <summary>
	/// Gets a value indicating whether a condition holds for it: <see langword="true"/>, or a value that isn't an empty
	/// string or collection.
	/// </summary>
	public abstract bool IsTruthy { get; }

	/// <summary>
	/// Gets the items of a collection, or <see langword="null"/> if it isn't one; a null item is
	/// <see langword="null"/>.
	/// </summary>
	public virtual IEnumerable<ModelNode?>? Items
	{
		get
		{
			return null;
		}
	}

	/// <summary>
	/// Gets a value indicating whether it has properties.
	/// </summary>
	public virtual bool IsObject
	{
		get
		{
			return false;
		}
	}

	/// <summary>
	/// Wraps a value from a dictionary or a typed model's value property.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <returns>Its node, or <see langword="null"/> for null.</returns>
	public static ModelNode? Wrap(object? value)
	{
		return value switch
		{
			null                                      => null,
			JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
			JsonElement json                          => new JsonModelNode(json),
			IReadOnlyDictionary<string, object?> dictionary => new DictionaryModelNode(dictionary),
			string                                    => new ValueModelNode(value),
			byte[] or ReadOnlyMemory<byte> or Memory<byte> or Stream => new ImageModelNode(value),
			IEnumerable items                         => new CollectionModelNode(items.Cast<object?>().Select(ModelNode.Wrap)),
			_                                         => new ValueModelNode(value),
		};
	}

	/// <summary>
	/// Reads a property.
	/// </summary>
	/// <param name="name">Its name.</param>
	/// <param name="value">Its value, or <see langword="null"/> when null.</param>
	/// <returns><see langword="false"/> if it has no property of that name.</returns>
	public virtual bool TryGetProperty(string name, out ModelNode? value)
	{
		value = null;

		return false;
	}

	/// <summary>
	/// Gives it as text.
	/// </summary>
	/// <param name="format">A .NET format, or <see langword="null"/>.</param>
	/// <param name="culture">The culture.</param>
	/// <returns>The text, or <see langword="null"/> if it isn't a value.</returns>
	public virtual string? ToText(string? format, CultureInfo culture)
	{
		return null;
	}

	/// <summary>
	/// Gives it as an image.
	/// </summary>
	/// <returns>The image, or <see langword="null"/> if it isn't an image's bytes.</returns>
	/// <exception cref="ArgumentException">The bytes aren't a JPEG or PNG, or are damaged.</exception>
	public virtual DocumentImage? ToImage()
	{
		return null;
	}

	/// <summary>
	/// Gets what its image would be made from, compared as the same value wherever it is reached: an array, a segment
	/// of one, or a stream. Or <see langword="null"/>, if that can't be told.
	/// </summary>
	public virtual object? ImageSource
	{
		get
		{
			return null;
		}
	}
}
