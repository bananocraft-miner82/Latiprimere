using Latiprimere.Documents.Barcodes;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// The document as the canvas draws it (ADR 0081, D6): a template has no model in the designer, so each placeholder is
/// shown as itself, such as <c>{{Customer.Name}}</c>, an image from the model as a stand-in picture, and a barcode
/// from the model with its default or a sample its kind can encode. Repetitions and conditions are dropped, so each
/// element is drawn once, whatever the data would make of it.
/// </summary>
internal static class DesignView
{
	/// <summary>A placeholder's colour, so it stands out from the text around it (ADR 0081, D10).</summary>
	private static readonly Color PlaceholderColor = Color.FromRgb(0x15, 0x65, 0xC0);

	/// <summary>The colour of a placeholder whose path isn't in the model, which is underlined too (D9).</summary>
	private static readonly Color UnknownColor = Color.FromRgb(0xC6, 0x28, 0x28);

	/// <summary>The stand-in for an image filled from the model, loaded once.</summary>
	private static readonly Lazy<DocumentImage> PlaceholderImage = new Lazy<DocumentImage>(DesignView.LoadPlaceholderImage);

	/// <summary>
	/// Makes the document the canvas lays out, and where each of its elements is in the design.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <returns>The document, and the path of each element in it, by the element object.</returns>
	public static (Document Document, IReadOnlyDictionary<DocumentElement, ElementPath> Paths) Build(DesignDocument design)
	{
		return DesignView.Build(design, []);
	}

	/// <summary>
	/// Makes the document the canvas shows for a design, marking the placeholders whose paths don't fit the model.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="problems">The paths that don't fit the model.</param>
	/// <returns>The document, and the path of each of its elements, by the element object.</returns>
	public static (Document Document, IReadOnlyDictionary<DocumentElement, ElementPath> Paths) Build(DesignDocument design, IReadOnlyList<TemplateProblem> problems)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(problems);

		HashSet<(ElementPath, int)> unknown = problems
			.Where(problem => problem is { Target: { Kind: OutlineTargetKind.Element, Path: not null }, Run: not null })
			.Select(problem => (problem.Target.Path!, problem.Run!.Value))
			.ToHashSet();

		// By the object, as two elements alike are still two elements, each with its own place
		Dictionary<DocumentElement, ElementPath> paths = new Dictionary<DocumentElement, ElementPath>(ReferenceEqualityComparer.Instance);
		DocumentElement content = DesignView.Shown(design.Content, ElementPath.Root(DesignPart.Content), paths, unknown, design.DefaultTextStyle);
		DocumentElement? header = design.Header is null ? null : DesignView.Shown(design.Header, ElementPath.Root(DesignPart.Header), paths, unknown, design.DefaultTextStyle);
		DocumentElement? footer = design.Footer is null ? null : DesignView.Shown(design.Footer, ElementPath.Root(DesignPart.Footer), paths, unknown, design.DefaultTextStyle);

		Document document = new Document(design.Page, content)
		{
			Header           = header,
			Footer           = footer,
			DefaultTextStyle = design.DefaultTextStyle,
			Title            = design.Title,
			Author           = design.Author,
			Subject          = design.Subject,
		};

		return (document, paths);
	}

	/// <summary>
	/// Makes an element as it's shown, with its children, each a new object recorded with its path.
	/// </summary>
	/// <param name="element">The element in the design.</param>
	/// <param name="path">Its path.</param>
	/// <param name="paths">The paths recorded so far.</param>
	/// <param name="unknown">The text runs whose placeholders' paths aren't in the model.</param>
	/// <param name="inherited">The text style around it.</param>
	/// <returns>The element as shown.</returns>
	private static DocumentElement Shown(DocumentElement element, ElementPath path, Dictionary<DocumentElement, ElementPath> paths, HashSet<(ElementPath, int)> unknown, TextStyle inherited)
	{
		DocumentElement shown = element;
		IReadOnlyList<DocumentElement> children = ElementTree.Children(element);

		for (int index = 0; index < children.Count; index++)
		{
			// A run with no style of its own is in the style around it, which a placeholder's colour is added to
			TextStyle childStyle = element switch
			{
				DefaultTextStyleElement styled => styled.Style,
				TableElement { HeaderStyle: TextStyle header } styledTable when ElementTree.Locate(styledTable, index).Section == TableSection.Header => header,
				_ => inherited,
			};

			shown = ElementTree.WithChild(shown, index, DesignView.Shown(children[index], path.Child(index), paths, unknown, childStyle));
		}

		if (shown is TableElement table)
		{
			shown = DesignView.EveryRowOnce(table);
		}

		// Always a new object, so an element the design holds in two places is two objects here
		shown = DesignView.WithoutData(shown, path, unknown, inherited) with { Repeat = null, When = null, Unless = null };
		paths.Add(shown, path);

		return shown;
	}

	/// <summary>
	/// Puts what an element shows in place of what it takes from the model.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="path">Its path.</param>
	/// <param name="unknown">The text runs whose placeholders' paths aren't in the model.</param>
	/// <param name="inherited">The text style around it.</param>
	/// <returns>The element with no placeholders.</returns>
	private static DocumentElement WithoutData(DocumentElement element, ElementPath path, HashSet<(ElementPath, int)> unknown, TextStyle inherited)
	{
		return element switch
		{
			TextElement text when text.Runs.Any(run => run is PlaceholderRun) => text with
			{
				Runs = text.Runs.Select((run, index) => DesignView.Shown(run, unknown.Contains((path, index)), inherited)).ToList(),
			},
			ImageElement { ImagePlaceholder: not null } image => image with
			{
				Image            = image.Image ?? DesignView.PlaceholderImage.Value,
				ImagePlaceholder = null,
			},
			BarcodeElement { DataPlaceholder: Placeholder placeholder } barcode => DesignView.Sample(barcode, placeholder),
			_ => element,
		};
	}

	/// <summary>
	/// Shows a text's placeholders as themselves in a design about to be filled, as while it's typed in.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="path">The text's path.</param>
	/// <returns>The design, with no placeholders in that text.</returns>
	public static DesignDocument WithTyped(DesignDocument design, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(design);

		TextElement text = (TextElement)design.Get(path);
		TextStyle inherited = design.StyleAround(path);

		return design.With(path, text with { Runs = text.Runs.Select(run => DesignView.Shown(run, isUnknown: false, inherited)).ToList() });
	}

	/// <summary>
	/// Shows a placeholder as itself.
	/// </summary>
	/// <param name="run">A run of text.</param>
	/// <param name="isUnknown">Whether its path isn't in the model.</param>
	/// <param name="inherited">The text style around it, for a run with none of its own.</param>
	/// <returns>The run, or for a placeholder its text, coloured.</returns>
	private static TextRun Shown(TextRun run, bool isUnknown, TextStyle inherited)
	{
		if (run is not PlaceholderRun placeholder)
		{
			return run;
		}

		TextStyle style = placeholder.Style ?? inherited;
		style = isUnknown
			? style with { Color = DesignView.UnknownColor, IsUnderlined = true }
			: style with { Color = DesignView.PlaceholderColor };

		return new PlainTextRun { Text = placeholder.Placeholder.ToString(), Style = style };
	}

	/// <summary>
	/// Gives a barcode from the model data it can encode: the placeholder's default, the placeholder itself, or a
	/// sample of its kind.
	/// </summary>
	/// <param name="barcode">The barcode.</param>
	/// <param name="placeholder">Its placeholder.</param>
	/// <returns>The barcode with data.</returns>
	private static BarcodeElement Sample(BarcodeElement barcode, Placeholder placeholder)
	{
		string?[] candidates = [placeholder.Default, placeholder.ToString(), DesignView.SampleData(barcode.Kind)];
		BarcodeElement? last = null;

		foreach (string? data in candidates)
		{
			if (string.IsNullOrEmpty(data))
			{
				continue;
			}

			last = barcode with { Data = data, DataPlaceholder = null };

			try
			{
				_ = BarcodeEncoder.Encode(last);

				return last;
			}
			catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidOperationException or DocumentLayoutException)
			{
				// The next candidate, then
			}
		}

		return last!;
	}

	/// <summary>
	/// Gets data every barcode of a kind can encode.
	/// </summary>
	/// <param name="kind">The kind.</param>
	/// <returns>The data.</returns>
	private static string SampleData(BarcodeKind kind)
	{
		return kind switch
		{
			BarcodeKind.Ean13           => "590123412345",
			BarcodeKind.Ean8            => "9638507",
			BarcodeKind.UpcA            => "03600029145",
			BarcodeKind.Interleaved2Of5 => "12345670",
			BarcodeKind.Code39          => "ABC-1234",
			_                           => "Latiprimere",
		};
	}

	/// <summary>
	/// Shows every row of a table once, whatever it's repeated over or shown for.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <returns>The table with no row repeated or conditional.</returns>
	private static TableElement EveryRowOnce(TableElement table)
	{
		foreach (TableSection section in new[] { TableSection.Header, TableSection.Body, TableSection.Footer })
		{
			IReadOnlyList<TableRow> rows = ElementTree.Rows(table, section);

			for (int row = 0; row < rows.Count; row++)
			{
				if (rows[row].Repeat is not null || rows[row].When is not null || rows[row].Unless is not null)
				{
					table = ElementTree.WithRow(table, section, row, kept => kept with { Repeat = null, When = null, Unless = null });
				}
			}
		}

		return table;
	}

	/// <summary>
	/// Loads the stand-in picture for an image from the model.
	/// </summary>
	/// <returns>The picture.</returns>
	private static DocumentImage LoadPlaceholderImage()
	{
		using Stream stream = typeof(DesignView).Assembly.GetManifestResourceStream("Latiprimere.Documents.Designer.Canvas.ImagePlaceholder.png")
			?? throw new InvalidOperationException("The image placeholder isn't in the assembly.");

		return DocumentImage.FromStream(stream);
	}
}
