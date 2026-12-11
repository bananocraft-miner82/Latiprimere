using System.Text.Json;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// The data a template is filled from: an object of a model type, JSON, or a dictionary (ADR 0079, T4).
/// </summary>
/// <remarks>
/// A typed model's paths are checked when the template is loaded. JSON's and a dictionary's can only be checked as
/// the document is built: a name they lack throws <see cref="DocumentTemplateException"/> then, and a null value is a
/// missing one.
/// </remarks>
public sealed class DocumentModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentModel"/> class.
	/// </summary>
	/// <param name="root">The data.</param>
	private DocumentModel(ModelNode root)
	{
		this.Root = root;
	}

	/// <summary>
	/// Gets the data, as the filler reads it.
	/// </summary>
	internal ModelNode Root { get; }

	/// <summary>
	/// Makes a model from an object of a model type.
	/// </summary>
	/// <typeparam name="T">The model's type.</typeparam>
	/// <param name="value">The object.</param>
	/// <param name="type">Its type, as the generator describes it.</param>
	/// <returns>The model.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="value"/> or <paramref name="type"/> is
	/// <see langword="null"/>.</exception>
	public static DocumentModel From<T>(T value, DocumentModelType<T> type)
	{
		ArgumentNullException.ThrowIfNull(value);
		ArgumentNullException.ThrowIfNull(type);

		return new DocumentModel(new TypedObjectNode(value, type));
	}

	/// <summary>
	/// Makes a model from JSON: an object, whose properties are read by name as cased. A string can be an image, in
	/// Base64.
	/// </summary>
	/// <param name="json">The JSON object.</param>
	/// <returns>The model.</returns>
	/// <exception cref="ArgumentException"><paramref name="json"/> isn't an object.</exception>
	public static DocumentModel FromJson(JsonElement json)
	{
		if (json.ValueKind != JsonValueKind.Object)
		{
			throw new ArgumentException(Resources.ExceptionMessages.ModelJsonNotObject, nameof(json));
		}

		return new DocumentModel(new JsonModelNode(json.Clone()));
	}

	/// <summary>
	/// Makes a model from a dictionary. Its values can be text, numbers, dates and other values; dictionaries of the
	/// same kind; collections of them; an image's bytes, as a <c>byte[]</c>, <see cref="ReadOnlyMemory{T}"/>
	/// or <see cref="Stream"/>; or <see cref="JsonElement"/>s.
	/// </summary>
	/// <param name="values">The values, by name as cased.</param>
	/// <returns>The model.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="values"/> is <see langword="null"/>.</exception>
	public static DocumentModel FromDictionary(IReadOnlyDictionary<string, object?> values)
	{
		ArgumentNullException.ThrowIfNull(values);

		return new DocumentModel(new DictionaryModelNode(values));
	}
}
