using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// Goes through a template's paths: listing them, and, given a model type, checking each reaches what its use needs, so
/// a template that loads never fails to bind for a reason it could have found (ADR 0079, T4).
/// </summary>
internal sealed class TemplateChecker
{
	/// <summary>The paths, in the order they're first used.</summary>
	private readonly List<string> paths = new List<string>();

	/// <summary>The paths seen.</summary>
	private readonly HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

	/// <summary>The model's type, or <see langword="null"/> to list the paths only.</summary>
	private readonly DocumentModelType? model;

	/// <summary>
	/// Initialises a new instance of the <see cref="TemplateChecker"/> class.
	/// </summary>
	/// <param name="model">The model's type, or <see langword="null"/> to list the paths only.</param>
	public TemplateChecker(DocumentModelType? model)
	{
		this.model = model;
	}

	/// <summary>
	/// Gets the paths used, each once, in the order first used.
	/// </summary>
	public IReadOnlyList<string> Paths
	{
		get
		{
			return this.paths;
		}
	}

	/// <summary>
	/// Gets what doesn't fit the model.
	/// </summary>
	public List<DocumentTemplateProblem> Problems { get; } = new List<DocumentTemplateProblem>();

	/// <summary>
	/// Checks an element and what it holds.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="item">The type paths start from: the model's, or an item's inside repetition.</param>
	/// <param name="inRepeat">Whether it is inside a repeated element, so <c>$index</c> means something.</param>
	/// <param name="location">Where it is, for messages.</param>
	public void Check(DocumentElement element, DocumentModelType? item, bool inRepeat, string location)
	{
		(item, inRepeat) = this.Enter(element.Repeat, element.When, element.Unless, item, inRepeat, location);

		switch (element)
		{
			case ColumnElement column:
				this.CheckAll(column.Children, item, inRepeat, location + ".children");
				break;

			case LayersElement layers:
				this.CheckAll(layers.Layers, item, inRepeat, location + ".layers");
				break;

			case RowElement row:
				for (int index = 0; index < row.Items.Count; index++)
				{
					this.Check(row.Items[index].Content, item, inRepeat, $"{location}.items[{index}].content");
				}

				break;

			case AbsoluteElement absolute:
				for (int index = 0; index < absolute.Items.Count; index++)
				{
					this.Check(absolute.Items[index].Content, item, inRepeat, $"{location}.items[{index}].content");
				}

				break;

			case DecorationElement decoration:
				this.Check(decoration.Content, item, inRepeat, location + ".content");
				break;

			case TableElement table:
				this.CheckRows(table.Header, item, inRepeat, location + ".header");
				this.CheckRows(table.Rows, item, inRepeat, location + ".rows");
				this.CheckRows(table.Footer, item, inRepeat, location + ".footer");
				break;

			case TextElement text:
				for (int index = 0; index < text.Runs.Count; index++)
				{
					if (text.Runs[index] is PlaceholderRun run)
					{
						this.Use(run.Placeholder.Path, TemplatePathUse.Text, item, inRepeat, $"{location}.runs[{index}]");
					}
				}

				break;

			case BarcodeElement { DataPlaceholder: Placeholder placeholder }:
				this.Use(placeholder.Path, TemplatePathUse.Text, item, inRepeat, location + ".data");
				break;

			case ImageElement { ImagePlaceholder: Placeholder placeholder }:
				this.Use(placeholder.Path, TemplatePathUse.Image, item, inRepeat, location + ".image");
				break;
		}
	}

	/// <summary>
	/// Checks a list of elements.
	/// </summary>
	private void CheckAll(IReadOnlyList<DocumentElement> elements, DocumentModelType? item, bool inRepeat, string location)
	{
		for (int index = 0; index < elements.Count; index++)
		{
			this.Check(elements[index], item, inRepeat, $"{location}[{index}]");
		}
	}

	/// <summary>
	/// Checks a table's rows and their cells.
	/// </summary>
	private void CheckRows(IReadOnlyList<TableRow> rows, DocumentModelType? item, bool inRepeat, string location)
	{
		for (int index = 0; index < rows.Count; index++)
		{
			TableRow row = rows[index];
			string rowLocation = $"{location}[{index}]";
			(DocumentModelType? rowItem, bool rowInRepeat) = this.Enter(row.Repeat, row.When, row.Unless, item, inRepeat, rowLocation);

			for (int cell = 0; cell < row.Cells.Count; cell++)
			{
				this.Check(row.Cells[cell].Content, rowItem, rowInRepeat, $"{rowLocation}.cells[{cell}].content");
			}
		}
	}

	/// <summary>
	/// Checks an element's or a row's repetition, then its conditions, which are read for each item.
	/// </summary>
	/// <returns>The type its paths start from, and whether it is repeated.</returns>
	private (DocumentModelType? Item, bool InRepeat) Enter(string? repeat, string? when, string? unless, DocumentModelType? item, bool inRepeat, string location)
	{
		if (repeat is not null)
		{
			DocumentModelType? itemType = this.Use(repeat, TemplatePathUse.Repeat, item, inRepeat, location);
			(item, inRepeat) = (itemType, true);
		}

		foreach (string? condition in new[] { when, unless })
		{
			if (condition is not null)
			{
				this.Use(condition, TemplatePathUse.Condition, item, inRepeat, location);
			}
		}

		return (item, inRepeat);
	}

	/// <summary>
	/// Notes a path, and checks it reaches what its use needs.
	/// </summary>
	/// <returns>For repetition, its items' type; otherwise, or where it can't be checked, <see langword="null"/>.</returns>
	private DocumentModelType? Use(string path, TemplatePathUse use, DocumentModelType? item, bool inRepeat, string location)
	{
		if (this.seen.Add(path))
		{
			this.paths.Add(path);
		}

		PlaceholderPath? read = PlaceholderPath.Parse(path);

		if (this.model is null || read is null)
		{
			return null;
		}

		if (read.IsIndex)
		{
			if (!inRepeat)
			{
				this.Problems.Add(new DocumentTemplateProblem(location, path, ExceptionMessages.TemplateIndexOutsideRepeat));
			}
			else if (use is TemplatePathUse.Repeat or TemplatePathUse.Image)
			{
				this.Problems.Add(new DocumentTemplateProblem(location, path, TemplateChecker.Mismatch(use, path)));
			}

			return null;
		}

		// An item's type is unknown where the collection's path was wrong: what is inside it can't be checked
		DocumentModelType? type = read.FromRoot ? this.model : item;

		if (type is null)
		{
			return null;
		}

		for (int step = 0; step < read.Names.Length; step++)
		{
			DocumentModelProperty? property = type.Find(read.Names[step]);

			if (property is null)
			{
				this.Problems.Add(new DocumentTemplateProblem(location, path, ExceptionMessages.FormatTemplatePathNotFound(path, read.Names[step])));

				return null;
			}

			if (step < read.Names.Length - 1)
			{
				if (property.Kind != DocumentModelPropertyKind.Object)
				{
					this.Problems.Add(new DocumentTemplateProblem(location, path, ExceptionMessages.FormatTemplatePathThroughValue(path, string.Join('.', read.Names[..(step + 1)]))));

					return null;
				}

				type = property.Type!;

				continue;
			}

			bool fits = use switch
			{
				TemplatePathUse.Text   => property.Kind == DocumentModelPropertyKind.Value,
				TemplatePathUse.Image  => property.Kind == DocumentModelPropertyKind.Image,
				TemplatePathUse.Repeat => property.Kind == DocumentModelPropertyKind.Collection,
				_                      => true,
			};

			if (!fits)
			{
				this.Problems.Add(new DocumentTemplateProblem(location, path, TemplateChecker.Mismatch(use, path)));

				return null;
			}

			return use == TemplatePathUse.Repeat ? property.Type : null;
		}

		return null;
	}

	/// <summary>
	/// Gives the message for a path that reaches the wrong kind of value for its use.
	/// </summary>
	private static string Mismatch(TemplatePathUse use, string path)
	{
		return use switch
		{
			TemplatePathUse.Image  => ExceptionMessages.FormatTemplatePathNotImage(path),
			TemplatePathUse.Repeat => ExceptionMessages.FormatTemplatePathNotCollection(path),
			_                      => ExceptionMessages.FormatTemplatePathNotValue(path),
		};
	}
}
