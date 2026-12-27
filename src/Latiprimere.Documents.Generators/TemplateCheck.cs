using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Latiprimere.Documents.Generators.Json;
using Microsoft.CodeAnalysis;

namespace Latiprimere.Documents.Generators;

/// <summary>
/// Checks the <c>.lpdt</c> templates in a project against the models its contexts describe, so a misspelt placeholder
/// is a build warning (ADR 0079, T4). The checks are those <c>DocumentTemplate.Load</c> makes for a model type, by the
/// same rules, with the same messages.
/// </summary>
internal sealed class TemplateCheck
{
	/// <summary>The template's document's name.</summary>
	private const string DocumentFile = "document.json";

	/// <summary>The template's manifest's name.</summary>
	private const string ManifestFile = "manifest.json";

	/// <summary>The latest format version read.</summary>
	private const int FormatVersion = 1;

	/// <summary>The most a template's files may come to unpacked, in mebibytes: DocumentTemplateLimits.MaxSize's default.</summary>
	private const int MaxMebibytes = 64;

	/// <summary>The model types, by key.</summary>
	private readonly Dictionary<string, ModelTypeInfo> types;

	/// <summary>The model at the template's root.</summary>
	private readonly ModelTypeInfo model;

	/// <summary>The problems found: where, and what.</summary>
	private readonly List<(string Location, string Message)> problems = new List<(string Location, string Message)>();

	/// <summary>
	/// Initialises a new instance of the <see cref="TemplateCheck"/> class.
	/// </summary>
	/// <param name="types">The model types, by key.</param>
	/// <param name="model">The model at the template's root.</param>
	private TemplateCheck(Dictionary<string, ModelTypeInfo> types, ModelTypeInfo model)
	{
		this.types = types;
		this.model = model;
	}

	/// <summary>
	/// Checks every template, reporting what is wrong.
	/// </summary>
	/// <param name="output">Where diagnostics go.</param>
	/// <param name="parts">The templates' unpacked files.</param>
	/// <param name="contexts">The project's contexts.</param>
	public static void Report(SourceProductionContext output, ImmutableArray<TemplatePart> parts, ImmutableArray<ContextInfo> contexts)
	{
		Dictionary<string, ModelTypeInfo> byKey = new Dictionary<string, ModelTypeInfo>();
		Dictionary<string, ModelTypeInfo> byName = new Dictionary<string, ModelTypeInfo>();

		foreach (ModelTypeInfo type in contexts.SelectMany(context => context.Types))
		{
			if (!byKey.ContainsKey(type.Key))
			{
				byKey.Add(type.Key, type);
			}

			if (!byName.ContainsKey(type.Name))
			{
				byName.Add(type.Name, type);
			}
		}

		foreach (IGrouping<string, TemplatePart> template in parts.GroupBy(part => part.Template, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
		{
			output.CancellationToken.ThrowIfCancellationRequested();

			foreach (DiagnosticInfo diagnostic in TemplateCheck.Check(template.Key, template.ToList(), byKey, byName))
			{
				output.ReportDiagnostic(diagnostic.ToDiagnostic());
			}
		}
	}

	/// <summary>
	/// Checks a template.
	/// </summary>
	/// <param name="template">Its path.</param>
	/// <param name="parts">Its unpacked files.</param>
	/// <param name="byKey">The model types, by key.</param>
	/// <param name="byName">The model types, by model name.</param>
	/// <returns>What is wrong.</returns>
	internal static IEnumerable<DiagnosticInfo> Check(string template, IReadOnlyList<TemplatePart> parts, Dictionary<string, ModelTypeInfo> byKey, Dictionary<string, ModelTypeInfo> byName)
	{
		LocationInfo where = LocationInfo.File(template);
		string? manifestText = parts.FirstOrDefault(part => part.FileName == TemplateCheck.ManifestFile)?.Text;
		string? documentText = parts.FirstOrDefault(part => part.FileName == TemplateCheck.DocumentFile)?.Text;

		if (manifestText is null || documentText is null)
		{
			return new[] { DiagnosticInfo.Create(GeneratorDiagnostics.TemplateUnreadable, where, "its manifest.json and document.json weren't unpacked from it; is it a template?") };
		}

		// What Load would refuse isn't parsed: a template compresses well, so a small one can unpack to a great deal. A
		// UTF-8 byte is never more than a character, so the count is needed only where the characters are few enough
		long most = TemplateCheck.MaxMebibytes * 1024L * 1024L;

		if ((long)manifestText.Length + documentText.Length > most
			|| (((long)manifestText.Length + documentText.Length) * 3 > most && (long)Encoding.UTF8.GetByteCount(manifestText) + Encoding.UTF8.GetByteCount(documentText) > most))
		{
			return new[] { DiagnosticInfo.Create(GeneratorDiagnostics.TemplateUnreadable, where, $"it's larger than {TemplateCheck.MaxMebibytes} MiB unpacked, more than a template can be") };
		}

		JsonNode manifest;
		JsonNode document;

		try
		{
			manifest = JsonParser.Parse(manifestText);
			document = JsonParser.Parse(documentText);
		}
		catch (FormatException exception)
		{
			return new[] { DiagnosticInfo.Create(GeneratorDiagnostics.TemplateUnreadable, where, "its JSON can't be read: " + exception.Message) };
		}

		if (manifest["formatVersion"] is { Kind: JsonNodeKind.Other } version && version.Text != "1")
		{
			return new[] { DiagnosticInfo.Create(GeneratorDiagnostics.TemplateUnreadable, where, $"it isn't in format version {TemplateCheck.FormatVersion}, the one this release reads") };
		}

		string? modelName = manifest.StringOf("model");

		if (modelName is null)
		{
			// A template for untyped data: there's nothing to check its paths against
			return Array.Empty<DiagnosticInfo>();
		}

		if (!byName.TryGetValue(modelName, out ModelTypeInfo? model))
		{
			return new[] { DiagnosticInfo.Create(GeneratorDiagnostics.TemplateModelUnknown, where, modelName) };
		}

		TemplateCheck check = new TemplateCheck(byKey, model);

		foreach (string part in new[] { "header", "content", "footer" })
		{
			if (document[part] is JsonNode element)
			{
				check.Element(element, part, model, inRepeat: false);
			}
		}

		return check.problems.Select(problem => DiagnosticInfo.Create(GeneratorDiagnostics.TemplatePath, where, TemplateCheck.DocumentFile + ": " + problem.Location, problem.Message));
	}

	/// <summary>
	/// Checks an element and what is inside it.
	/// </summary>
	private void Element(JsonNode element, string location, ModelTypeInfo? item, bool inRepeat)
	{
		if (element.Kind != JsonNodeKind.Object)
		{
			return;
		}

		(item, inRepeat) = this.Enter(element, location, item, inRepeat);

		switch (element.StringOf("type"))
		{
			case "panel":
				IReadOnlyList<JsonNode> items = element.ItemsOf("items");

				for (int index = 0; index < items.Count; index++)
				{
					this.Content(items[index], $"{location}.items[{index}]", item, inRepeat);
				}

				break;

			case "table":
				foreach (string part in new[] { "header", "rows", "footer" })
				{
					this.Rows(element.ItemsOf(part), $"{location}.{part}", item, inRepeat);
				}

				break;

			case "text":
				IReadOnlyList<JsonNode> runs = element.ItemsOf("runs");

				if (element["runs"] is null)
				{
					this.Text(element.StringOf("text"), location, item, inRepeat);
				}

				for (int index = 0; index < runs.Count; index++)
				{
					this.Text(runs[index].Kind == JsonNodeKind.Object ? runs[index].StringOf("text") : null, $"{location}.runs[{index}]", item, inRepeat);
				}

				break;

			case "barcode":
				this.Barcode(element.StringOf("data"), location + ".data", item, inRepeat);
				break;

			case "image":
				this.Image(element.StringOf("image"), location + ".image", item, inRepeat);
				break;

			default:
				this.Content(element, location, item, inRepeat);
				break;
		}
	}

	/// <summary>
	/// Checks a list of elements.
	/// </summary>
	private void Elements(JsonNode element, string name, string location, ModelTypeInfo? item, bool inRepeat)
	{
		IReadOnlyList<JsonNode> children = element.ItemsOf(name);

		for (int index = 0; index < children.Count; index++)
		{
			this.Element(children[index], $"{location}.{name}[{index}]", item, inRepeat);
		}
	}

	/// <summary>
	/// Checks a decoration's, an item's or a cell's content, if it has one.
	/// </summary>
	private void Content(JsonNode holder, string location, ModelTypeInfo? item, bool inRepeat)
	{
		if (holder.Kind == JsonNodeKind.Object && holder["content"] is JsonNode content)
		{
			this.Element(content, location + ".content", item, inRepeat);
		}
	}

	/// <summary>
	/// Checks a table's rows, each repeated or shown on its condition, and their cells.
	/// </summary>
	private void Rows(IReadOnlyList<JsonNode> rows, string location, ModelTypeInfo? item, bool inRepeat)
	{
		for (int index = 0; index < rows.Count; index++)
		{
			if (rows[index].Kind != JsonNodeKind.Object)
			{
				continue;
			}

			string rowLocation = $"{location}[{index}]";
			(ModelTypeInfo? rowItem, bool rowInRepeat) = this.Enter(rows[index], rowLocation, item, inRepeat);
			IReadOnlyList<JsonNode> cells = rows[index].ItemsOf("cells");

			for (int cell = 0; cell < cells.Count; cell++)
			{
				this.Content(cells[cell], $"{rowLocation}.cells[{cell}]", rowItem, rowInRepeat);
			}
		}
	}

	/// <summary>
	/// Checks an element's or a row's repeat and conditions, giving the item and whether it is in a repeat inside it.
	/// </summary>
	private (ModelTypeInfo? Item, bool InRepeat) Enter(JsonNode element, string location, ModelTypeInfo? item, bool inRepeat)
	{
		if (element.StringOf("repeat") is string repeat)
		{
			if (repeat == PlaceholderSyntax.Index || !PlaceholderSyntax.TryParse(repeat, out _, out _, out _))
			{
				this.problems.Add((location, PlaceholderSyntax.PathInvalid(repeat)));
				(item, inRepeat) = (null, true);
			}
			else
			{
				(item, inRepeat) = (this.Use(repeat, ModelKinds.Collection, item, inRepeat, location), true);
			}
		}

		foreach (string name in new[] { "when", "unless" })
		{
			if (element.StringOf(name) is string condition)
			{
				this.Use(condition, -1, item, inRepeat, location);
			}
		}

		return (item, inRepeat);
	}

	/// <summary>
	/// Checks text with placeholders in it.
	/// </summary>
	private void Text(string? text, string location, ModelTypeInfo? item, bool inRepeat)
	{
		if (text is null)
		{
			return;
		}

		List<string> paths = new List<string>();
		string? problem = PlaceholderSyntax.Read(text, paths, out _);

		if (problem is not null)
		{
			this.problems.Add((location, problem));

			return;
		}

		foreach (string path in paths)
		{
			this.Use(path, ModelKinds.Value, item, inRepeat, location);
		}
	}

	/// <summary>
	/// Checks a barcode's data: text, or one placeholder alone.
	/// </summary>
	private void Barcode(string? data, string location, ModelTypeInfo? item, bool inRepeat)
	{
		if (data is null)
		{
			return;
		}

		List<string> paths = new List<string>();
		string? problem = PlaceholderSyntax.Read(data, paths, out bool hasLiteral);

		if (problem is null && paths.Count > 0 && (hasLiteral || paths.Count > 1))
		{
			problem = "A barcode's data must be text, or one placeholder alone, not text and placeholders together.";
		}

		if (problem is not null)
		{
			this.problems.Add((location, problem));

			return;
		}

		foreach (string path in paths)
		{
			this.Use(path, ModelKinds.Value, item, inRepeat, location);
		}
	}

	/// <summary>
	/// Checks an image's source, if it is a placeholder.
	/// </summary>
	private void Image(string? source, string location, ModelTypeInfo? item, bool inRepeat)
	{
		if (source is null || !source.StartsWith("{{", StringComparison.Ordinal) || source.StartsWith("{{{{", StringComparison.Ordinal))
		{
			return;
		}

		List<string> paths = new List<string>();
		string? problem = PlaceholderSyntax.Read(source, paths, out bool hasLiteral);

		if (problem is null && (hasLiteral || paths.Count != 1))
		{
			problem = "An image's source must be an asset's name, or one placeholder alone.";
		}

		if (problem is not null)
		{
			this.problems.Add((location, problem));

			return;
		}

		this.Use(paths[0], ModelKinds.Image, item, inRepeat, location);
	}

	/// <summary>
	/// Checks a path is in the model and holds what it is used for, giving a repeat's items' type.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <param name="use">What it is used for: a kind, or -1 for a condition, which takes any.</param>
	/// <param name="item">The item it starts at, or <see langword="null"/> where that isn't known.</param>
	/// <param name="inRepeat">Whether it is in a repeat.</param>
	/// <param name="location">Where it is.</param>
	/// <returns>For a repeat, its items' type; otherwise <see langword="null"/>.</returns>
	private ModelTypeInfo? Use(string path, int use, ModelTypeInfo? item, bool inRepeat, string location)
	{
		if (!PlaceholderSyntax.TryParse(path, out bool fromRoot, out bool isIndex, out string[] names))
		{
			this.problems.Add((location, PlaceholderSyntax.PathInvalid(path)));

			return null;
		}

		if (isIndex)
		{
			if (!inRepeat)
			{
				this.problems.Add((location, "$index is only known inside an element that repeats."));
			}
			else if (use is ModelKinds.Collection or ModelKinds.Image)
			{
				this.problems.Add((location, TemplateCheck.Mismatch(use, path)));
			}

			return null;
		}

		// An item's type is unknown where the collection's path was wrong: what is inside it can't be checked
		ModelTypeInfo? type = fromRoot ? this.model : item;

		for (int step = 0; type is not null && step < names.Length; step++)
		{
			ModelProperty? property = type.Properties.FirstOrDefault(candidate => candidate.Name == names[step]);

			if (property is null)
			{
				this.problems.Add((location, $"{path} isn't in the model: it has no {names[step]}."));

				return null;
			}

			if (step < names.Length - 1)
			{
				if (property.Kind != ModelKinds.Object)
				{
					this.problems.Add((location, $"{path} can't be followed: {string.Join(".", names.Take(step + 1))} is a value, with nothing in it."));

					return null;
				}

				type = this.types.TryGetValue(property.ElementKey!, out ModelTypeInfo? next) ? next : null;

				continue;
			}

			if (use >= 0 && property.Kind != use)
			{
				this.problems.Add((location, TemplateCheck.Mismatch(use, path)));

				return null;
			}

			return use == ModelKinds.Collection && property.ElementKey is not null && this.types.TryGetValue(property.ElementKey, out ModelTypeInfo? items) ? items : null;
		}

		return null;
	}

	/// <summary>
	/// Says a path holds the wrong kind of value for its use.
	/// </summary>
	private static string Mismatch(int use, string path)
	{
		return use switch
		{
			ModelKinds.Image      => $"{path} isn't an image, so an image can't show it.",
			ModelKinds.Collection => $"{path} isn't a collection, so nothing can repeat over it.",
			_                     => $"{path} is an object or a collection, which can't be printed as text.",
		};
	}
}
