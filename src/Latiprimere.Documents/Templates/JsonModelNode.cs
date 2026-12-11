using System.Globalization;
using System.Text.Json;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// JSON: an object's properties read by name as cased, an array as a collection, and strings, numbers and
/// <see langword="true"/> or <see langword="false"/> as values. A string can be an image, in Base64.
/// </summary>
/// <param name="json">The JSON.</param>
internal sealed class JsonModelNode(JsonElement json) : ModelNode
{
	/// <inheritdoc/>
	public override bool IsTruthy
	{
		get
		{
			return json.ValueKind switch
			{
				JsonValueKind.False or JsonValueKind.Null or JsonValueKind.Undefined => false,
				JsonValueKind.String => json.GetString()!.Length > 0,
				JsonValueKind.Array  => json.GetArrayLength() > 0,
				_                    => true,
			};
		}
	}

	/// <inheritdoc/>
	public override bool IsObject
	{
		get
		{
			return json.ValueKind == JsonValueKind.Object;
		}
	}

	/// <inheritdoc/>
	public override IEnumerable<ModelNode?>? Items
	{
		get
		{
			return json.ValueKind == JsonValueKind.Array ? json.EnumerateArray().Select(item => (ModelNode?)new JsonModelNode(item)) : null;
		}
	}

	/// <inheritdoc/>
	public override bool TryGetProperty(string name, out ModelNode? node)
	{
		if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty(name, out JsonElement value))
		{
			node = null;

			return false;
		}

		node = ModelNode.Wrap(value);

		return true;
	}

	/// <inheritdoc/>
	public override string? ToText(string? format, CultureInfo culture)
	{
		switch (json.ValueKind)
		{
			case JsonValueKind.String:
				return json.GetString();

			case JsonValueKind.True or JsonValueKind.False:
				return json.GetBoolean().ToString(culture);

			case JsonValueKind.Number:
				if (json.TryGetDecimal(out decimal number))
				{
					return format is null ? number.ToString(culture) : number.ToString(format, culture);
				}

				return json.GetDouble().ToString(format, culture);

			default:
				return null;
		}
	}

	/// <inheritdoc/>
	public override DocumentImage? ToImage()
	{
		if (json.ValueKind != JsonValueKind.String || !json.TryGetBytesFromBase64(out byte[]? bytes))
		{
			return null;
		}

		return DocumentImage.FromBytes(bytes);
	}
}
