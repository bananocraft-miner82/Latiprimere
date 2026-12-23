using System.Globalization;
using System.Text.Json;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// Reads the values a template's JSON files hold: text, numbers, flags, lengths, edges, colours and names, each
/// checked, a wrong one naming where it is (ADR 0079, T5).
/// </summary>
internal static class TemplateJsonValues
{
	/// <summary>
	/// Makes the exception for something wrong at a place in a file.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="location">Where in it.</param>
	/// <param name="message">What.</param>
	/// <param name="inner">The cause, or <see langword="null"/>.</param>
	/// <returns>The exception.</returns>
	public static DocumentTemplateException Problem(string file, string location, string message, Exception? inner = null)
	{
		return DocumentTemplateException.One(file + ": " + location, null, message, inner);
	}

	/// <summary>
	/// Checks a value is an object with no properties but those named.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="json">The value.</param>
	/// <param name="location">Where it is.</param>
	/// <param name="names">The properties it may have.</param>
	/// <exception cref="DocumentTemplateException">It isn't an object, or has another property.</exception>
	public static void Allowed(string file, JsonElement json, string location, params string[] names)
	{
		if (json.ValueKind != JsonValueKind.Object)
		{
			throw TemplateJsonValues.Problem(file, location, ExceptionMessages.FormatTemplateValueKind("an object"));
		}

		foreach (JsonProperty property in json.EnumerateObject())
		{
			if (Array.IndexOf(names, property.Name) < 0)
			{
				throw TemplateJsonValues.Problem(file, location, ExceptionMessages.FormatTemplatePropertyUnknown(property.Name));
			}
		}
	}

	/// <summary>
	/// Reads a string property, if there is one.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="json">The object.</param>
	/// <param name="name">The property.</param>
	/// <param name="location">Where the object is.</param>
	/// <returns>The text, or <see langword="null"/>.</returns>
	/// <exception cref="DocumentTemplateException">It isn't a string.</exception>
	public static string? String(string file, JsonElement json, string name, string location)
	{
		if (!json.TryGetProperty(name, out JsonElement value))
		{
			return null;
		}

		return value.ValueKind == JsonValueKind.String
			? value.GetString()
			: throw TemplateJsonValues.Problem(file, $"{location}.{name}", ExceptionMessages.FormatTemplateValueKind("text"));
	}

	/// <summary>
	/// Reads a number property, if there is one.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="json">The object.</param>
	/// <param name="name">The property.</param>
	/// <param name="location">Where the object is.</param>
	/// <returns>The number, or <see langword="null"/>.</returns>
	/// <exception cref="DocumentTemplateException">It isn't a number.</exception>
	public static double? Number(string file, JsonElement json, string name, string location)
	{
		if (!json.TryGetProperty(name, out JsonElement value))
		{
			return null;
		}

		return value.ValueKind == JsonValueKind.Number
			? value.GetDouble()
			: throw TemplateJsonValues.Problem(file, $"{location}.{name}", ExceptionMessages.FormatTemplateValueKind("a number"));
	}

	/// <summary>
	/// Reads a whole number property, if there is one.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="json">The object.</param>
	/// <param name="name">The property.</param>
	/// <param name="location">Where the object is.</param>
	/// <returns>The number, or <see langword="null"/>.</returns>
	/// <exception cref="DocumentTemplateException">It isn't a whole number.</exception>
	public static int? Integer(string file, JsonElement json, string name, string location)
	{
		if (!json.TryGetProperty(name, out JsonElement value))
		{
			return null;
		}

		return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int read)
			? read
			: throw TemplateJsonValues.Problem(file, $"{location}.{name}", ExceptionMessages.FormatTemplateValueKind("a whole number"));
	}

	/// <summary>
	/// Reads a true-or-false property, if there is one.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="json">The object.</param>
	/// <param name="name">The property.</param>
	/// <param name="location">Where the object is.</param>
	/// <returns>The flag, or <see langword="null"/>.</returns>
	/// <exception cref="DocumentTemplateException">It isn't <see langword="true"/> or <see langword="false"/>.</exception>
	public static bool? Flag(string file, JsonElement json, string name, string location)
	{
		if (!json.TryGetProperty(name, out JsonElement value))
		{
			return null;
		}

		return value.ValueKind switch
		{
			JsonValueKind.True  => true,
			JsonValueKind.False => false,
			_                   => throw TemplateJsonValues.Problem(file, $"{location}.{name}", ExceptionMessages.FormatTemplateValueKind("true or false")),
		};
	}

	/// <summary>
	/// Reads a length: a number of points, or text with a unit, such as <c>"15mm"</c>, <c>"2cm"</c>, <c>"1in"</c> or
	/// <c>"12pt"</c>.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="value">The value.</param>
	/// <param name="location">Where it is.</param>
	/// <returns>The length.</returns>
	/// <exception cref="DocumentTemplateException">It isn't a length.</exception>
	public static Length Length(string file, JsonElement value, string location)
	{
		Length? length = value.ValueKind switch
		{
			JsonValueKind.Number when double.IsFinite(value.GetDouble()) => Documents.Length.FromPoints(value.GetDouble()),
			JsonValueKind.String                                        => TemplateJsonValues.ParseLength(value.GetString()!),
			_                                                           => null,
		};

		return length ?? throw TemplateJsonValues.Problem(file, location, ExceptionMessages.FormatTemplateValueKind("a length: points, or text such as 15mm"));
	}

	/// <summary>
	/// Reads a length property, if there is one.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="json">The object.</param>
	/// <param name="name">The property.</param>
	/// <param name="location">Where the object is.</param>
	/// <returns>The length, or <see langword="null"/>.</returns>
	/// <exception cref="DocumentTemplateException">It isn't a length.</exception>
	public static Length? Length(string file, JsonElement json, string name, string location)
	{
		return json.TryGetProperty(name, out JsonElement value) ? TemplateJsonValues.Length(file, value, $"{location}.{name}") : null;
	}

	/// <summary>
	/// Reads edges: one length for all four, or an object of <c>left</c>, <c>top</c>, <c>right</c> and <c>bottom</c>,
	/// each 0 if left out.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="value">The value.</param>
	/// <param name="location">Where it is.</param>
	/// <returns>The edges.</returns>
	/// <exception cref="DocumentTemplateException">They aren't edges.</exception>
	public static Edges Edges(string file, JsonElement value, string location)
	{
		if (value.ValueKind != JsonValueKind.Object)
		{
			return Documents.Edges.All(TemplateJsonValues.Length(file, value, location));
		}

		TemplateJsonValues.Allowed(file, value, location, "left", "top", "right", "bottom");

		return new Edges(
			TemplateJsonValues.Length(file, value, "left", location) ?? Documents.Length.Zero,
			TemplateJsonValues.Length(file, value, "top", location) ?? Documents.Length.Zero,
			TemplateJsonValues.Length(file, value, "right", location) ?? Documents.Length.Zero,
			TemplateJsonValues.Length(file, value, "bottom", location) ?? Documents.Length.Zero);
	}

	/// <summary>
	/// Reads a colour property, if there is one: <c>#RRGGBB</c>.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="json">The object.</param>
	/// <param name="name">The property.</param>
	/// <param name="location">Where the object is.</param>
	/// <returns>The colour, or <see langword="null"/>.</returns>
	/// <exception cref="DocumentTemplateException">It isn't a colour.</exception>
	public static Color? Color(string file, JsonElement json, string name, string location)
	{
		string? hex = TemplateJsonValues.String(file, json, name, location);

		if (hex is null)
		{
			return null;
		}

		try
		{
			return Documents.Color.FromHex(hex);
		}
		catch (Exception exception) when (exception is FormatException or ArgumentException)
		{
			// FromHex throws FormatException for text that isn't a colour
			throw TemplateJsonValues.Problem(file, $"{location}.{name}", exception.Message, exception);
		}
	}

	/// <summary>
	/// Reads a value by its name in the format, if there is one.
	/// </summary>
	/// <typeparam name="T">The kind of value.</typeparam>
	/// <param name="file">The file.</param>
	/// <param name="json">The object.</param>
	/// <param name="name">The property.</param>
	/// <param name="names">The values' names.</param>
	/// <param name="location">Where the object is.</param>
	/// <param name="value">The value, if there is one.</param>
	/// <returns>Whether there is one.</returns>
	/// <exception cref="DocumentTemplateException">It isn't one of the names.</exception>
	public static bool Name<T>(string file, JsonElement json, string name, (T Value, string Name)[] names, string location, out T value)
	{
		string? read = TemplateJsonValues.String(file, json, name, location);
		value = default!;

		if (read is null)
		{
			return false;
		}

		foreach ((T known, string knownName) in names)
		{
			if (knownName == read)
			{
				value = known;

				return true;
			}
		}

		throw TemplateJsonValues.Problem(file, $"{location}.{name}", ExceptionMessages.FormatTemplateValueUnknown(read, string.Join(", ", names.Select(entry => entry.Name))));
	}

	/// <summary>
	/// Gives an array's items, each with where it is.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="list">The array.</param>
	/// <param name="location">Where it is.</param>
	/// <returns>The items.</returns>
	/// <exception cref="DocumentTemplateException">It isn't an array.</exception>
	public static IEnumerable<(JsonElement Json, string Location)> Items(string file, JsonElement list, string location)
	{
		if (list.ValueKind != JsonValueKind.Array)
		{
			throw TemplateJsonValues.Problem(file, location, ExceptionMessages.FormatTemplateValueKind("a list"));
		}

		return list.EnumerateArray().Select((item, index) => (item, $"{location}[{index}]"));
	}

	/// <summary>
	/// Reads text with a unit.
	/// </summary>
	private static Length? ParseLength(string text)
	{
		if (text.Length < 3 || !double.TryParse(text.AsSpan(0, text.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value))
		{
			return null;
		}

		return text[^2..] switch
		{
			"pt" => Documents.Length.FromPoints(value),
			"mm" => Documents.Length.FromMillimeters(value),
			"cm" => Documents.Length.FromCentimeters(value),
			"in" => Documents.Length.FromInches(value),
			_    => null,
		};
	}
}
