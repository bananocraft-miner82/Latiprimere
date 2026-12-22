using System.Globalization;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// Fills a template's tree from a model (ADR 0079, T3): each placeholder by its value, formatted, or its default;
/// repeated elements and rows once for each item; and elements and rows whose conditions don't hold left out.
/// </summary>
/// <param name="culture">The culture values are formatted in.</param>
/// <param name="maxElements">The most elements, runs, rows and cells it may make, together.</param>
internal sealed class TemplateFiller(CultureInfo culture, int maxElements)
{
	/// <summary>Images made, by what they were made from, so a logo filled on every line is made, and kept, once.</summary>
	private readonly Dictionary<object, DocumentImage> images = new Dictionary<object, DocumentImage>();

	/// <summary>How many elements, runs, rows and cells have been made.</summary>
	private long count;

	/// <summary>Gets what's told of each filled element and the template's element it came from, if anything is.</summary>
	public Action<DocumentElement, DocumentElement>? Filled { get; init; }

	/// <summary>
	/// Fills an element, which may come out as no elements, one, or one for each item.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="scope">Where its paths start.</param>
	/// <param name="location">Where it is in the template, for messages.</param>
	/// <returns>The elements it fills to.</returns>
	/// <exception cref="DocumentTemplateException">A path isn't in an untyped model, or reaches the wrong kind of
	/// value.</exception>
	public IEnumerable<DocumentElement> Fill(DocumentElement element, TemplateScope scope, string location)
	{
		foreach ((TemplateScope itemScope, string itemLocation) in TemplateFiller.Repeat(element.Repeat, scope, location))
		{
			if (TemplateFiller.Holds(element.When, element.Unless, itemScope, itemLocation))
			{
				DocumentElement? filled = this.FillOne(element with { Repeat = null, When = null, Unless = null }, itemScope, itemLocation);

				if (filled is not null)
				{
					this.Count(itemLocation, 1);
					this.Filled?.Invoke(filled, element);
					yield return filled;
				}
			}
		}
	}

	/// <summary>
	/// Fills an element that must come out as one: stacked vertically in a panel if it fills to several, an empty one if
	/// to none.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="scope">Where its paths start.</param>
	/// <param name="location">Where it is.</param>
	/// <returns>The element filled.</returns>
	public DocumentElement FillSingle(DocumentElement element, TemplateScope scope, string location)
	{
		List<DocumentElement> filled = this.Fill(element, scope, location).ToList();

		return filled.Count == 1 ? filled[0] : PanelElement.Stacked(filled);
	}

	/// <summary>
	/// Fills an element whose repetition and conditions are dealt with.
	/// </summary>
	private DocumentElement? FillOne(DocumentElement element, TemplateScope scope, string location)
	{
		switch (element)
		{
			case PanelElement panel:
				return panel with { Items = this.FillItems(panel, scope, location) };

			case DecorationElement decoration:
				return decoration with { Content = this.FillSingle(decoration.Content, scope, location + ".content") };

			case TableElement table:
				return table with
				{
					Header = this.FillRows(table.Header, scope, location + ".header"),
					Rows = this.FillRows(table.Rows, scope, location + ".rows"),
					Footer = this.FillRows(table.Footer, scope, location + ".footer"),
				};

			case TextElement text:
				this.Count(location, text.Runs.Count);

				return text with { Runs = text.Runs.Select((run, index) => this.FillRun(run, scope, $"{location}.runs[{index}]")).ToArray() };

			case BarcodeElement { DataPlaceholder: Placeholder placeholder } barcode:
				string? data = this.Text(placeholder, scope, location + ".data") ?? placeholder.Default;

				return string.IsNullOrEmpty(data) ? null : barcode with { Data = data, DataPlaceholder = null };

			case ImageElement { ImagePlaceholder: Placeholder placeholder } image:
				DocumentImage? filled = this.Image(placeholder, scope, location + ".image");

				return filled is null ? null : image with { Image = filled, ImagePlaceholder = null };

			default:
				return element;
		}
	}

	/// <summary>
	/// Fills a list of elements, each repeated in place.
	/// </summary>
	private DocumentElement[] FillAll(IReadOnlyList<DocumentElement> elements, TemplateScope scope, string location)
	{
		return elements.SelectMany((element, index) => this.Fill(element, scope, $"{location}[{index}]")).ToArray();
	}

	/// <summary>
	/// Fills a panel's items: in a stack or a flow, an item whose element repeats becomes an item for each repetition, with the
	/// item's placement; placed absolutely, where they'd all be in one place, the repetitions are stacked vertically in
	/// the one item (ADR 0078, D1 as amended on 2026-12-20, one Panel, with modes).
	/// </summary>
	private PanelItem[] FillItems(PanelElement panel, TemplateScope scope, string location)
	{
		List<PanelItem> filled = new List<PanelItem>(panel.Items.Count);

		for (int index = 0; index < panel.Items.Count; index++)
		{
			PanelItem item = panel.Items[index];
			string itemLocation = $"{location}.items[{index}].content";

			if (panel.Mode == PanelMode.Absolute)
			{
				filled.Add(item with { Content = this.FillSingle(item.Content, scope, itemLocation) });
			}
			else
			{
				filled.AddRange(this.Fill(item.Content, scope, itemLocation).Select(content => item with { Content = content }));
			}
		}

		return filled.ToArray();
	}

	/// <summary>
	/// Fills a table's rows, each repeated in place, and their cells.
	/// </summary>
	private TableRow[] FillRows(IReadOnlyList<TableRow> rows, TemplateScope scope, string location)
	{
		List<TableRow> filled = new List<TableRow>(rows.Count);

		for (int index = 0; index < rows.Count; index++)
		{
			TableRow row = rows[index];
			string rowLocation = $"{location}[{index}]";

			foreach ((TemplateScope itemScope, string itemLocation) in TemplateFiller.Repeat(row.Repeat, scope, rowLocation))
			{
				if (TemplateFiller.Holds(row.When, row.Unless, itemScope, itemLocation))
				{
					this.Count(itemLocation, 1 + row.Cells.Count);

					filled.Add(row with
					{
						Repeat = null,
						When = null,
						Unless = null,
						Cells = row.Cells.Select((cell, cellIndex) => cell with { Content = this.FillSingle(cell.Content, itemScope, $"{itemLocation}.cells[{cellIndex}].content") }).ToArray(),
					});
				}
			}
		}

		return [.. filled];
	}

	/// <summary>
	/// Fills a run: a placeholder becomes its text.
	/// </summary>
	private TextRun FillRun(TextRun run, TemplateScope scope, string location)
	{
		if (run is not PlaceholderRun placeholder)
		{
			return run;
		}

		return new PlainTextRun { Text = this.Text(placeholder.Placeholder, scope, location) ?? placeholder.Placeholder.Default ?? string.Empty, Style = placeholder.Style };
	}

	/// <summary>
	/// Gives the scopes an element or row is filled in: once where it isn't repeated, once for each item where it is.
	/// </summary>
	private static IEnumerable<(TemplateScope Scope, string Location)> Repeat(string? path, TemplateScope scope, string location)
	{
		if (path is null)
		{
			yield return (scope, location);
			yield break;
		}

		ModelNode? collection = TemplateFiller.Resolve(path, scope, location);

		if (collection is null)
		{
			yield break;
		}

		IEnumerable<ModelNode?> items = collection.Items ?? throw DocumentTemplateException.One(location, path, ExceptionMessages.FormatTemplatePathNotCollection(path));
		int index = 0;

		foreach (ModelNode? item in items)
		{
			index++;

			yield return (scope with { Item = item, Index = index }, $"{location} (item {index} of {path})");
		}
	}

	/// <summary>
	/// Gets whether an element's or a row's conditions hold.
	/// </summary>
	private static bool Holds(string? when, string? unless, TemplateScope scope, string location)
	{
		return (when is null || TemplateFiller.Resolve(when, scope, location)?.IsTruthy == true)
			&& (unless is null || TemplateFiller.Resolve(unless, scope, location)?.IsTruthy != true);
	}

	/// <summary>
	/// Gives a placeholder's value as text.
	/// </summary>
	private string? Text(Placeholder placeholder, TemplateScope scope, string location)
	{
		ModelNode? value = TemplateFiller.Resolve(placeholder.Path, scope, location);

		if (value is null)
		{
			return null;
		}

		try
		{
			return value.ToText(placeholder.Format, culture) ?? throw DocumentTemplateException.One(location, placeholder.Path, ExceptionMessages.FormatTemplatePathNotValue(placeholder.Path));
		}
		catch (FormatException exception)
		{
			throw DocumentTemplateException.One(location, placeholder.Path, ExceptionMessages.FormatTemplateFormatInvalid(placeholder.Format, placeholder.Path), exception);
		}
	}

	/// <summary>
	/// Counts what has been made, refusing more than the most.
	/// </summary>
	/// <param name="location">Where it was made, for the message.</param>
	/// <param name="made">How many elements, runs, rows or cells were made.</param>
	/// <exception cref="DocumentTemplateException">More than the most have been made.</exception>
	private void Count(string location, int made)
	{
		this.count += made;

		if (this.count > maxElements)
		{
			throw DocumentTemplateException.One(location, null, ExceptionMessages.FormatTemplateTooManyBuiltElements(maxElements));
		}
	}

	/// <summary>
	/// Gives a placeholder's value as an image: the one already made from the same value, if there is one.
	/// </summary>
	private DocumentImage? Image(Placeholder placeholder, TemplateScope scope, string location)
	{
		ModelNode? value = TemplateFiller.Resolve(placeholder.Path, scope, location);

		if (value is null)
		{
			return null;
		}

		// The same bytes, array or stream gives the same image; and a path from the model's root, the same value
		// wherever it is filled. A stream can only be read once, so this is also what lets one fill several images
		object? key = value.ImageSource ?? (PlaceholderPath.Parse(placeholder.Path) is { FromRoot: true } ? placeholder.Path : null);

		if (key is not null && this.images.TryGetValue(key, out DocumentImage? made))
		{
			return made;
		}

		DocumentImage image;

		try
		{
			image = value.ToImage() ?? throw DocumentTemplateException.One(location, placeholder.Path, ExceptionMessages.FormatTemplatePathNotImage(placeholder.Path));
		}
		catch (ArgumentException exception)
		{
			throw DocumentTemplateException.One(location, placeholder.Path, ExceptionMessages.FormatTemplateImageInvalid(placeholder.Path, exception.Message), exception);
		}

		if (key is not null)
		{
			this.images.Add(key, image);
		}

		return image;
	}

	/// <summary>
	/// Follows a path to its value.
	/// </summary>
	/// <returns>The value, or <see langword="null"/> where it is null, or null along the way.</returns>
	/// <exception cref="DocumentTemplateException">The model has no such name, or the path goes through a value.</exception>
	private static ModelNode? Resolve(string path, TemplateScope scope, string location)
	{
		PlaceholderPath read = PlaceholderPath.Parse(path) ?? throw DocumentTemplateException.One(location, path, ExceptionMessages.FormatPlaceholderPathInvalid(path));

		if (read.IsIndex)
		{
			return scope.Index is int index
				? new ValueModelNode(index)
				: throw DocumentTemplateException.One(location, path, ExceptionMessages.TemplateIndexOutsideRepeat);
		}

		ModelNode? node = read.FromRoot ? scope.Root : scope.Item;

		for (int step = 0; step < read.Names.Length && node is not null; step++)
		{
			if (!node.IsObject)
			{
				throw DocumentTemplateException.One(location, path, ExceptionMessages.FormatTemplatePathThroughValue(path, string.Join('.', read.Names[..step])));
			}

			if (!node.TryGetProperty(read.Names[step], out node))
			{
				throw DocumentTemplateException.One(location, path, ExceptionMessages.FormatTemplatePathNotFound(path, read.Names[step]));
			}
		}

		return node;
	}
}
