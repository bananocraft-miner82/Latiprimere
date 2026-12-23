using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Latiprimere.Documents.Resources;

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
				// A whole number is formatted as one, as the same number from typed data or a dictionary would be, so
				// formats for whole numbers alone, such as D6 and X, work for it too; TryGetInt64 refuses a literal with a
				// fraction or exponent, so 42.50 keeps its digits as a decimal
				if (json.TryGetInt64(out long whole))
				{
					return format is null ? whole.ToString(culture) : whole.ToString(format, culture);
				}

				if (json.TryGetUInt64(out ulong large))
				{
					return format is null ? large.ToString(culture) : large.ToString(format, culture);
				}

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
		if (json.ValueKind != JsonValueKind.String)
		{
			return null;
		}

		// Four characters of base64 give three bytes; the raw value's length, quotes and all, is known without
		// decoding it, so one too large is refused before it is
		if (JsonMarshal.GetRawUtf8Value(json).Length / 4L * 3 > (long)DocumentImage.MaxMebibytes * 1024 * 1024 + 3)
		{
			throw new ArgumentException(ExceptionMessages.FormatImageDataTooLarge(DocumentImage.MaxMebibytes), "model");
		}

		if (!json.TryGetBytesFromBase64(out byte[]? bytes))
		{
			return null;
		}

		// Decoded for this image alone, so not copied again
		return DocumentImage.FromOwnBytes(bytes, "model");
	}
}
