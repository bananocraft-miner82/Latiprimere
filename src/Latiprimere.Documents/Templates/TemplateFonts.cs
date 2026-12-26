using System.Text.Json;
using Latiprimere.Documents.Resources;
using Values = Latiprimere.Documents.Templates.TemplateJsonValues;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// A template's font families, as <c>document.json</c>'s <c>fonts</c> list holds them (ADR 0089, D9): each family
/// that isn't a standard one, its faces as assets, and the families it falls back to. A template names a family by
/// its name, so it can have one family of each name; a standard family with fallbacks takes its standard name.
/// </summary>
internal sealed class TemplateFonts
{
	/// <summary>The list's name in <c>document.json</c>.</summary>
	public const string Property = "fonts";

	/// <summary>The families listed, by name.</summary>
	private readonly Dictionary<string, FontFamily> byName = new Dictionary<string, FontFamily>(StringComparer.Ordinal);

	/// <summary>The families listed, in the order they were first used.</summary>
	private readonly List<FontFamily> families = new List<FontFamily>();

	/// <summary>The standard families used as they are, which no family listed may then be called.</summary>
	private readonly HashSet<string> standardUsed = new HashSet<string>(StringComparer.Ordinal);

	/// <summary>Gives a face's name in the ZIP, such as <c>assets/….ttf</c>.</summary>
	private readonly Func<FontFace, string> faceName;

	/// <summary>
	/// Initialises a new instance of the <see cref="TemplateFonts"/> class, for writing a template.
	/// </summary>
	/// <param name="faceName">Gives a face's name in the ZIP, such as <c>assets/….ttf</c>, adding it there.</param>
	public TemplateFonts(Func<FontFace, string> faceName)
	{
		this.faceName = faceName;
	}

	/// <summary>Gets the families listed, in the order they were first used.</summary>
	public IReadOnlyList<FontFamily> Families
	{
		get
		{
			return this.families;
		}
	}

	/// <summary>
	/// Gives the name a style's family is written with, listing it, and the families it falls back to, if it isn't
	/// a standard family as it is.
	/// </summary>
	/// <param name="family">The family.</param>
	/// <returns>Its name.</returns>
	/// <exception cref="InvalidOperationException">Another family, not equal to it, has the same name.</exception>
	public string Name(FontFamily family)
	{
		foreach ((FontFamily standard, string name) in TemplateNames.Families)
		{
			if (family.Equals(standard))
			{
				if (this.byName.ContainsKey(name))
				{
					throw new InvalidOperationException(ExceptionMessages.FormatTemplateFontNameClash(name));
				}

				this.standardUsed.Add(name);

				return name;
			}
		}

		if (this.byName.TryGetValue(family.Name, out FontFamily? listed))
		{
			return listed.Equals(family) ? family.Name : throw new InvalidOperationException(ExceptionMessages.FormatTemplateFontNameClash(family.Name));
		}

		if (this.standardUsed.Contains(family.Name))
		{
			throw new InvalidOperationException(ExceptionMessages.FormatTemplateFontNameClash(family.Name));
		}

		this.byName.Add(family.Name, family);
		this.families.Add(family);

		foreach (FontFamily fallback in family.Fallbacks)
		{
			this.Name(fallback);
		}

		return family.Name;
	}

	/// <summary>
	/// Writes the list, if there's anything in it.
	/// </summary>
	/// <param name="writer">Where the JSON goes.</param>
	public void Write(Utf8JsonWriter writer)
	{
		if (this.families.Count == 0)
		{
			return;
		}

		writer.WriteStartArray(TemplateFonts.Property);

		foreach (FontFamily family in this.families)
		{
			writer.WriteStartObject();
			writer.WriteString("name", family.Name);
			this.Face(writer, "regular", family.Regular);
			this.Face(writer, "bold", family.Bold);
			this.Face(writer, "italic", family.Italic);
			this.Face(writer, "boldItalic", family.BoldItalic);

			if (family.Fallbacks.Count > 0)
			{
				writer.WriteStartArray("fallbacks");

				foreach (FontFamily fallback in family.Fallbacks)
				{
					writer.WriteStringValue(this.Name(fallback));
				}

				writer.WriteEndArray();
			}

			writer.WriteEndObject();
		}

		writer.WriteEndArray();
	}

	/// <summary>
	/// Reads the list.
	/// </summary>
	/// <param name="list">The JSON.</param>
	/// <param name="face">Reads a face from an asset, by its name and its number in the file, or gives
	/// <see langword="null"/> when there's no such asset.</param>
	/// <param name="count">Counts a family, at its place, against the template's limit on elements.</param>
	/// <returns>The families, by name.</returns>
	/// <exception cref="DocumentTemplateException">The list isn't one, names a font or a family that isn't there, or
	/// has more families, or fallbacks, than the limits allow.</exception>
	public static Dictionary<string, FontFamily> Read(JsonElement list, Func<string, int, string, FontFace?> face, Action<string> count)
	{
		const string file = TemplateJsonReader.File;

		Dictionary<string, (FontFamily Family, string[] Fallbacks, string Location)> read = new Dictionary<string, (FontFamily, string[], string)>(StringComparer.Ordinal);

		foreach ((JsonElement json, string location) in Values.Items(file, list, TemplateFonts.Property))
		{
			if (json.ValueKind != JsonValueKind.Object)
			{
				throw Values.Problem(file, location, ExceptionMessages.FormatTemplateValueKind("an object"));
			}

			count(location);
			Values.Allowed(file, json, location, "name", "regular", "bold", "italic", "boldItalic", "fallbacks");

			string name = Values.String(file, json, "name", location) ?? throw Values.Problem(file, location, ExceptionMessages.FormatTemplatePropertyMissing("name"));

			if (read.ContainsKey(name))
			{
				throw Values.Problem(file, location + ".name", ExceptionMessages.FormatTemplateFontTwice(name));
			}

			FontFamily family;
			FontFamily? standard = TemplateNames.Families.Where(entry => entry.Name == name).Select(entry => entry.Value).FirstOrDefault();

			if (standard is not null)
			{
				// A standard family is listed only for its fallbacks
				foreach (string style in (string[])["regular", "bold", "italic", "boldItalic"])
				{
					if (json.TryGetProperty(style, out _))
					{
						throw Values.Problem(file, $"{location}.{style}", ExceptionMessages.FormatTemplateFontStandardFaces(name));
					}
				}

				family = standard;
			}
			else
			{
				FontFace regular = TemplateFonts.Face(json, "regular", location, face) ?? throw Values.Problem(file, location, ExceptionMessages.FormatTemplatePropertyMissing("regular"));

				try
				{
					family = FontFamily.Create(name, regular, TemplateFonts.Face(json, "bold", location, face), TemplateFonts.Face(json, "italic", location, face), TemplateFonts.Face(json, "boldItalic", location, face));
				}
				catch (ArgumentException exception)
				{
					throw Values.Problem(file, location + ".name", exception.Message, exception);
				}
			}

			string[] fallbacks = json.TryGetProperty("fallbacks", out JsonElement names)
				? Values.Items(file, names, location + ".fallbacks").Select(item => item.Json.ValueKind == JsonValueKind.String
					? item.Json.GetString()!
					: throw Values.Problem(file, item.Location, ExceptionMessages.FormatTemplateValueKind("a family's name"))).ToArray()
				: [];

			read.Add(name, (family, fallbacks, location));
		}

		// Each family is made after those it falls back to, which can't come round to it again, nor go deeper than a
		// family's fallbacks can, so a long chain can't run the stack out
		Dictionary<string, FontFamily> made = new Dictionary<string, FontFamily>(StringComparer.Ordinal);
		HashSet<string> making = new HashSet<string>(StringComparer.Ordinal);

		FontFamily make(string name, int depth)
		{
			if (made.TryGetValue(name, out FontFamily? family))
			{
				return family;
			}

			(FontFamily listed, string[] fallbacks, string location) = read[name];

			if (fallbacks.Length == 0)
			{
				made.Add(name, listed);

				return listed;
			}

			if (!making.Add(name))
			{
				throw Values.Problem(file, location + ".fallbacks", ExceptionMessages.FormatTemplateFontFallbackCircle(name));
			}

			if (depth >= FontFamily.MaxFallbackDepth || fallbacks.Length > FontFamily.MaxFallbacks)
			{
				throw Values.Problem(file, location + ".fallbacks", depth >= FontFamily.MaxFallbackDepth
					? ExceptionMessages.FormatFontFamilyFallbacksTooDeep(name, FontFamily.MaxFallbackDepth)
					: ExceptionMessages.FormatFontFamilyTooManyFallbacks(name, FontFamily.MaxFallbacks));
			}

			FontFamily[] resolved = new FontFamily[fallbacks.Length];

			for (int index = 0; index < fallbacks.Length; index++)
			{
				string fallback = fallbacks[index];

				if (fallback == name)
				{
					throw Values.Problem(file, $"{location}.fallbacks[{index}]", ExceptionMessages.FormatTemplateFontFallbackCircle(name));
				}

				resolved[index] = read.ContainsKey(fallback) ? make(fallback, depth + 1)
					: TemplateNames.Families.Where(entry => entry.Name == fallback).Select(entry => entry.Value).FirstOrDefault()
					?? throw Values.Problem(file, $"{location}.fallbacks[{index}]", ExceptionMessages.FormatTemplateFontUnknown(fallback));
			}

			making.Remove(name);

			try
			{
				// A fallback made earlier, from another family, may go deeper than this chain has counted
				family = listed.WithFallbacks(resolved);
			}
			catch (ArgumentException exception)
			{
				throw Values.Problem(file, location + ".fallbacks", exception.Message, exception);
			}

			made.Add(name, family);

			return family;
		}

		foreach (string name in read.Keys)
		{
			make(name, 0);
		}

		return made;
	}

	/// <summary>
	/// Finds a family a style names: one listed, or a standard one.
	/// </summary>
	/// <param name="families">The families listed.</param>
	/// <param name="name">The name.</param>
	/// <param name="location">Where it is, for messages.</param>
	/// <returns>The family.</returns>
	/// <exception cref="DocumentTemplateException">There's no family of that name.</exception>
	public static FontFamily Find(IReadOnlyDictionary<string, FontFamily> families, string name, string location)
	{
		if (families.TryGetValue(name, out FontFamily? family))
		{
			return family;
		}

		return TemplateNames.Families.Where(entry => entry.Name == name).Select(entry => entry.Value).FirstOrDefault()
			?? throw Values.Problem(TemplateJsonReader.File, location, ExceptionMessages.FormatTemplateFontUnknown(name));
	}

	/// <summary>
	/// Reads one of a family's faces: an asset's name, or an object of its name and its number in the file.
	/// </summary>
	private static FontFace? Face(JsonElement family, string style, string location, Func<string, int, string, FontFace?> face)
	{
		const string file = TemplateJsonReader.File;

		if (!family.TryGetProperty(style, out JsonElement json))
		{
			return null;
		}

		string at = $"{location}.{style}";
		string source;
		int index = 0;

		if (json.ValueKind == JsonValueKind.Object)
		{
			Values.Allowed(file, json, at, "file", "index");
			source = Values.String(file, json, "file", at) ?? throw Values.Problem(file, at, ExceptionMessages.FormatTemplatePropertyMissing("file"));
			index = Values.Integer(file, json, "index", at) ?? 0;

			if (index < 0)
			{
				throw Values.Problem(file, at + ".index", ExceptionMessages.FormatTemplateValueKind("a face's number, 0 or more"));
			}
		}
		else if (json.ValueKind == JsonValueKind.String)
		{
			source = json.GetString()!;
		}
		else
		{
			throw Values.Problem(file, at, ExceptionMessages.FormatTemplateValueKind("a font's asset, or an object of its file and index"));
		}

		return face(source, index, at) ?? throw Values.Problem(file, at, ExceptionMessages.FormatTemplateFontAssetMissing(source));
	}

	/// <summary>
	/// Writes one of a family's faces, if it has it: its asset's name, with its number where it's in a collection.
	/// </summary>
	private void Face(Utf8JsonWriter writer, string style, FontFace? face)
	{
		if (face is null)
		{
			return;
		}

		string name = this.faceName(face);

		if (face.Index == 0)
		{
			writer.WriteString(style, name);

			return;
		}

		writer.WriteStartObject(style);
		writer.WriteString("file", name);
		writer.WriteNumber("index", face.Index);
		writer.WriteEndObject();
	}
}
