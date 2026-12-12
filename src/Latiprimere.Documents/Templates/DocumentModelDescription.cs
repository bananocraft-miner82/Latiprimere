using System.Text.Json;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// A model description: the models of a <see cref="DocumentModelContext"/>, as the source generator writes them to an
/// <c>.lpdm</c> file when a project sets <c>LatiprimereWriteDocumentModels</c> (ADR 0081, D9). The visual designer
/// reads one to offer a model's properties; a tool can read one to know a model without loading the application's
/// code.
/// </summary>
/// <remarks>
/// <para>
/// The file is JSON, of format version <see cref="FormatVersion"/>, whose schema is published as
/// <c>document-model-1.json</c> beside the template's. Reading it refuses anything it doesn't know, and a file beyond
/// its limits: 4 MiB, nesting deeper than 8, more than 4,096 types or 4,096 properties in a type, or a name longer
/// than 1,024 characters.
/// </para>
/// <para>
/// The types read describe the models' shape only. Their properties have no values to give:
/// <see cref="DocumentModelProperty.GetValue"/> returns <see langword="null"/>. A value's
/// <see cref="DocumentModelProperty.ValueType"/> stands for the description's sort of value, and its
/// <see cref="DocumentModelProperty.Summary"/> is its documentation comment's summary, where the project parses them.
/// </para>
/// </remarks>
public sealed class DocumentModelDescription
{
	/// <summary>The format version this version of Latiprimere reads and the generator writes.</summary>
	public const int FormatVersion = 1;

	/// <summary>A model description's file extension, with its dot.</summary>
	public const string FileExtension = ".lpdm";

	/// <summary>The largest description read, in bytes.</summary>
	internal const int MaxBytes = 4 * 1024 * 1024;

	/// <summary>The most types in a description, and models named.</summary>
	internal const int MaxTypes = 4096;

	/// <summary>The most properties in a type.</summary>
	internal const int MaxProperties = 4096;

	/// <summary>The longest name: of a context, a type or a property.</summary>
	internal const int MaxNameLength = 1024;

	/// <summary>The longest summary.</summary>
	internal const int MaxSummaryLength = 4096;

	/// <summary>The deepest nesting of the description's JSON.</summary>
	private const int MaxDepth = 8;

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentModelDescription"/> class.
	/// </summary>
	/// <param name="context">The context's full name, or <see langword="null"/>.</param>
	/// <param name="models">The models.</param>
	private DocumentModelDescription(string? context, IReadOnlyList<DocumentModelType> models)
	{
		this.Context = context;
		this.Models = models;
	}

	/// <summary>
	/// Gets the full name of the <see cref="DocumentModelContext"/> described, such as <c>Shop.OrderModels</c>, or
	/// <see langword="null"/> if the description doesn't say.
	/// </summary>
	public string? Context { get; }

	/// <summary>
	/// Gets the models, as the context lists them in its <see cref="DocumentModelAttribute"/>s: at least one. The types
	/// their properties hold are reached through <see cref="DocumentModelProperty.Type"/>.
	/// </summary>
	public IReadOnlyList<DocumentModelType> Models { get; }

	/// <summary>
	/// Reads a model description.
	/// </summary>
	/// <param name="stream">The <c>.lpdm</c> file. It isn't disposed.</param>
	/// <returns>The description.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
	/// <exception cref="InvalidDataException">The file isn't a model description of format version
	/// <see cref="FormatVersion"/>, or is beyond a limit; the message says why.</exception>
	public static DocumentModelDescription Read(Stream stream)
	{
		ArgumentNullException.ThrowIfNull(stream);

		byte[] bytes = DocumentModelDescription.ReadAll(stream);

		try
		{
			using JsonDocument json = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = DocumentModelDescription.MaxDepth });

			return DocumentModelDescription.Read(json.RootElement);
		}
		catch (JsonException exception)
		{
			throw DocumentModelDescription.Invalid(exception.Message);
		}
	}

	/// <summary>
	/// Finds a model by its name.
	/// </summary>
	/// <param name="name">The model's name, as <see cref="DocumentModelType.Name"/> gives it.</param>
	/// <returns>The model, or <see langword="null"/> if the description has none of that name.</returns>
	public DocumentModelType? Find(string name)
	{
		return this.Models.FirstOrDefault(model => string.Equals(model.Name, name, StringComparison.Ordinal));
	}

	/// <summary>
	/// The type standing for a description's sort of value.
	/// </summary>
	/// <param name="sort">The sort: <c>text</c>, <c>number</c>, <c>date</c>, <c>time</c> or <c>boolean</c>.</param>
	/// <returns>The type, or <see langword="null"/> if the sort isn't one of those.</returns>
	internal static Type? TypeOfSort(string sort)
	{
		return sort switch
		{
			"text"    => typeof(string),
			"number"  => typeof(decimal),
			"date"    => typeof(DateTime),
			"time"    => typeof(TimeSpan),
			"boolean" => typeof(bool),
			_         => null,
		};
	}

	/// <summary>
	/// Reads the stream within the size limit.
	/// </summary>
	/// <param name="stream">The stream.</param>
	/// <returns>Its bytes.</returns>
	private static byte[] ReadAll(Stream stream)
	{
		using MemoryStream copy = new MemoryStream();
		byte[] buffer = new byte[81920];
		int read;

		while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
		{
			if (copy.Length + read > DocumentModelDescription.MaxBytes)
			{
				throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionTooLarge(DocumentModelDescription.MaxBytes / (1024 * 1024)));
			}

			copy.Write(buffer, 0, read);
		}

		return copy.ToArray();
	}

	/// <summary>
	/// Reads the description's JSON.
	/// </summary>
	/// <param name="json">The JSON.</param>
	/// <returns>The description.</returns>
	private static DocumentModelDescription Read(JsonElement json)
	{
		DocumentModelDescription.Object(json, "$", "$schema", "formatVersion", "context", "models", "types");

		if (!json.TryGetProperty("formatVersion", out JsonElement version) || version.ValueKind != JsonValueKind.Number
			|| !version.TryGetInt32(out int number) || number != DocumentModelDescription.FormatVersion)
		{
			throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionVersion(DocumentModelDescription.FormatVersion));
		}

		string? context = json.TryGetProperty("context", out JsonElement contextJson) ? DocumentModelDescription.Name(contextJson, "context") : null;
		JsonElement typesJson = DocumentModelDescription.Array(json, "types", DocumentModelDescription.MaxTypes);
		JsonElement modelsJson = DocumentModelDescription.Array(json, "models", DocumentModelDescription.MaxTypes);

		// The types first, by name, so a property can name one described after it, or its own
		Dictionary<string, JsonElement> described = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
		int index = 0;

		foreach (JsonElement type in typesJson.EnumerateArray())
		{
			string location = $"types[{index++}]";
			DocumentModelDescription.Object(type, location, "name", "properties");
			string name = DocumentModelDescription.Name(DocumentModelDescription.Required(type, "name", location), location + ".name");

			if (!described.TryAdd(name, type))
			{
				throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionTypeTwice(name));
			}
		}

		Dictionary<string, DocumentModelType> types = new Dictionary<string, DocumentModelType>(StringComparer.Ordinal);
		Dictionary<string, IReadOnlyList<DocumentModelProperty>> properties = new Dictionary<string, IReadOnlyList<DocumentModelProperty>>(StringComparer.Ordinal);

		foreach (string name in described.Keys)
		{
			types.Add(name, new DocumentModelType<object>(name, () => properties[name]));
		}

		index = 0;

		foreach ((string name, JsonElement type) in described)
		{
			properties[name] = DocumentModelDescription.Properties(type, $"types[{index++}]", types);
		}

		List<DocumentModelType> models = new List<DocumentModelType>();
		index = 0;

		foreach (JsonElement model in modelsJson.EnumerateArray())
		{
			string name = DocumentModelDescription.Name(model, $"models[{index++}]");

			if (!types.TryGetValue(name, out DocumentModelType? type))
			{
				throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionTypeMissing(name));
			}

			if (!models.Contains(type))
			{
				models.Add(type);
			}
		}

		return models.Count > 0
			? new DocumentModelDescription(context, models.AsReadOnly())
			: throw DocumentModelDescription.Invalid(ExceptionMessages.ModelDescriptionNoModels);
	}

	/// <summary>
	/// Reads a type's properties.
	/// </summary>
	/// <param name="type">The type's JSON.</param>
	/// <param name="location">Where it is.</param>
	/// <param name="types">The types, by name.</param>
	/// <returns>The properties.</returns>
	private static DocumentModelProperty[] Properties(JsonElement type, string location, Dictionary<string, DocumentModelType> types)
	{
		JsonElement list = DocumentModelDescription.Array(type, "properties", DocumentModelDescription.MaxProperties);
		List<DocumentModelProperty> properties = new List<DocumentModelProperty>();
		HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
		int index = 0;

		foreach (JsonElement property in list.EnumerateArray())
		{
			string at = $"{location}.properties[{index++}]";
			DocumentModelDescription.Object(property, at, "name", "kind", "type", "value", "summary");
			string name = DocumentModelDescription.Name(DocumentModelDescription.Required(property, "name", at), at + ".name");

			DocumentModelPropertyKind kind = DocumentModelDescription.String(DocumentModelDescription.Required(property, "kind", at), at + ".kind") switch
			{
				"value"      => DocumentModelPropertyKind.Value,
				"object"     => DocumentModelPropertyKind.Object,
				"collection" => DocumentModelPropertyKind.Collection,
				"image"      => DocumentModelPropertyKind.Image,
				string other => throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionValueUnknown(at + ".kind", other)),
			};

			bool hasType = kind is DocumentModelPropertyKind.Object or DocumentModelPropertyKind.Collection;
			DocumentModelType? propertyType = null;

			if (property.TryGetProperty("type", out JsonElement typeName) != hasType)
			{
				throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionTypeWrong(at));
			}

			if (hasType)
			{
				string named = DocumentModelDescription.Name(typeName, at + ".type");
				propertyType = types.GetValueOrDefault(named) ?? throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionTypeMissing(named));
			}

			// A value's sort, text unless it says
			Type? valueType = kind == DocumentModelPropertyKind.Value ? typeof(string) : null;

			if (property.TryGetProperty("value", out JsonElement value))
			{
				string sort = DocumentModelDescription.String(value, at + ".value");

				valueType = kind != DocumentModelPropertyKind.Value
					? throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionTypeWrong(at))
					: DocumentModelDescription.TypeOfSort(sort) ?? throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionValueUnknown(at + ".value", sort));
			}

			string? summary = null;

			if (property.TryGetProperty("summary", out JsonElement summaryJson))
			{
				summary = DocumentModelDescription.String(summaryJson, at + ".summary");

				if (summary.Length > DocumentModelDescription.MaxSummaryLength)
				{
					throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionTooLong(at + ".summary", DocumentModelDescription.MaxSummaryLength));
				}
			}

			if (!names.Add(name))
			{
				throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionPropertyTwice(at, name));
			}

			try
			{
				properties.Add(new DocumentModelProperty(name, kind, propertyType, static _ => null) { ValueType = valueType, Summary = summary });
			}
			catch (ArgumentException exception)
			{
				throw DocumentModelDescription.Invalid(exception.Message);
			}
		}

		return [.. properties];
	}

	/// <summary>
	/// Checks that a value is an object with only names it knows.
	/// </summary>
	/// <param name="json">The value.</param>
	/// <param name="location">Where it is.</param>
	/// <param name="allowed">The names it may have.</param>
	private static void Object(JsonElement json, string location, params string[] allowed)
	{
		if (json.ValueKind != JsonValueKind.Object)
		{
			throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionNotObject(location));
		}

		foreach (JsonProperty property in json.EnumerateObject())
		{
			if (!allowed.Contains(property.Name, StringComparer.Ordinal))
			{
				throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionNameUnknown(location, property.Name));
			}
		}
	}

	/// <summary>
	/// Gets a value that must be there.
	/// </summary>
	/// <param name="json">The object.</param>
	/// <param name="name">The value's name.</param>
	/// <param name="location">Where the object is.</param>
	/// <returns>The value.</returns>
	private static JsonElement Required(JsonElement json, string name, string location)
	{
		return json.TryGetProperty(name, out JsonElement value) ? value : throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionNameMissing(location, name));
	}

	/// <summary>
	/// Gets an array that must be there, within a size.
	/// </summary>
	/// <param name="json">The object.</param>
	/// <param name="name">The array's name.</param>
	/// <param name="max">The most items it may have.</param>
	/// <returns>The array.</returns>
	private static JsonElement Array(JsonElement json, string name, int max)
	{
		JsonElement array = DocumentModelDescription.Required(json, name, "$");

		return array.ValueKind == JsonValueKind.Array && array.GetArrayLength() <= max
			? array
			: throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionArray(name, max));
	}

	/// <summary>
	/// Gets a string.
	/// </summary>
	/// <param name="json">The value.</param>
	/// <param name="location">Where it is.</param>
	/// <returns>The string.</returns>
	private static string String(JsonElement json, string location)
	{
		return json.ValueKind == JsonValueKind.String ? json.GetString()! : throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionNotString(location));
	}

	/// <summary>
	/// Gets a name: a string, not empty and not too long.
	/// </summary>
	/// <param name="json">The value.</param>
	/// <param name="location">Where it is.</param>
	/// <returns>The name.</returns>
	private static string Name(JsonElement json, string location)
	{
		string name = DocumentModelDescription.String(json, location);

		return name.Length is > 0 and <= DocumentModelDescription.MaxNameLength
			? name
			: throw DocumentModelDescription.Invalid(ExceptionMessages.FormatModelDescriptionNotString(location));
	}

	/// <summary>
	/// Makes the error for a file this can't read.
	/// </summary>
	/// <param name="reason">Why.</param>
	/// <returns>The error.</returns>
	private static InvalidDataException Invalid(string reason)
	{
		return new InvalidDataException(ExceptionMessages.FormatModelDescriptionInvalid(reason));
	}
}
