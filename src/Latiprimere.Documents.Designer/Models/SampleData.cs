using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// Makes up data to fill a template with when no sample is given (ADR 0081, D10): each text its property's name, a
/// number, a date, a time or true for the others, the stand-in picture for an image, and three items in each
/// collection. The same each time, so the filled view doesn't change by itself.
/// </summary>
internal static class SampleData
{
	/// <summary>How many items each collection gets.</summary>
	public const int ItemsPerCollection = 3;

	/// <summary>How deep it goes, as a model may refer to itself.</summary>
	private const int MaxDepth = 6;

	/// <summary>The stand-in picture, as base64, which <c>DocumentModel.FromJson</c> reads as an image.</summary>
	private static readonly Lazy<string> Picture = new Lazy<string>(SampleData.LoadPicture);

	/// <summary>
	/// Makes up data for a model.
	/// </summary>
	/// <param name="model">The model.</param>
	/// <returns>The data, a JSON object.</returns>
	public static JsonElement Make(DesignModel model)
	{
		ArgumentNullException.ThrowIfNull(model);

		JsonObject root = SampleData.Make(model, model.Root, null, 0);

		using JsonDocument json = JsonDocument.Parse(root.ToJsonString());

		return json.RootElement.Clone();
	}

	/// <summary>
	/// Makes up an object.
	/// </summary>
	/// <param name="model">The model.</param>
	/// <param name="type">The object's type.</param>
	/// <param name="item">Which item of a collection it is, from 1, or <see langword="null"/>.</param>
	/// <param name="depth">How deep it is.</param>
	/// <returns>The object.</returns>
	private static JsonObject Make(DesignModel model, DocumentModelType type, int? item, int depth)
	{
		JsonObject json = new JsonObject();

		foreach (DocumentModelProperty property in type.Properties)
		{
			JsonNode? value = property.Kind switch
			{
				DocumentModelPropertyKind.Object when depth < SampleData.MaxDepth => SampleData.Make(model, property.Type!, item, depth + 1),
				DocumentModelPropertyKind.Collection when depth < SampleData.MaxDepth => new JsonArray(Enumerable.Range(1, SampleData.ItemsPerCollection)
					.Select(number => (JsonNode?)SampleData.Make(model, property.Type!, number, depth + 1)).ToArray()),
				DocumentModelPropertyKind.Image => JsonValue.Create(SampleData.Picture.Value),
				DocumentModelPropertyKind.Value => SampleData.Value(property.Name, ModelValueSorts.Of(property.ValueType), item ?? 1, item is not null),
				_ => null,
			};

			if (value is not null)
			{
				json[property.Name] = value;
			}
		}

		return json;
	}

	/// <summary>
	/// Makes up a value.
	/// </summary>
	/// <param name="name">The property's name.</param>
	/// <param name="sort">What sort it is.</param>
	/// <param name="number">Which item it's in, from 1.</param>
	/// <param name="numbered">Whether it's in a collection's item, so a text gets the item's number.</param>
	/// <returns>The value.</returns>
	private static JsonValue Value(string name, ModelValueSort sort, int number, bool numbered)
	{
		return sort switch
		{
			ModelValueSort.Number  => JsonValue.Create(12.5m * number),
			ModelValueSort.Date    => JsonValue.Create(new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified).AddDays(number - 1).ToString("s", CultureInfo.InvariantCulture)),
			ModelValueSort.Time    => JsonValue.Create(new TimeSpan(9 + number - 1, 30, 0).ToString("c", CultureInfo.InvariantCulture)),
			ModelValueSort.Boolean => JsonValue.Create(true),
			_                      => JsonValue.Create(numbered ? string.Create(CultureInfo.InvariantCulture, $"{name} {number}") : name),
		};
	}

	/// <summary>
	/// Reads the stand-in picture.
	/// </summary>
	/// <returns>It, as base64.</returns>
	private static string LoadPicture()
	{
		using Stream stream = typeof(SampleData).Assembly.GetManifestResourceStream("Latiprimere.Documents.Designer.Canvas.ImagePlaceholder.png")
			?? throw new InvalidOperationException("The image placeholder isn't in the assembly.");
		using MemoryStream copy = new MemoryStream();
		stream.CopyTo(copy);

		return Convert.ToBase64String(copy.ToArray());
	}
}
