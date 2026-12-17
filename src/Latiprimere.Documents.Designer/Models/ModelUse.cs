using System.Globalization;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// Puts a model's property into the template where it's dropped or used (ADR 0081, D9): a value as a placeholder at
/// the end of a text or as a barcode's data, an image as an image's source, a collection as the repeat of a column or
/// a table's row. The path is written as the template reads it there: relative to the items of the repeat around it,
/// or from the root.
/// </summary>
internal static class ModelUse
{
	/// <summary>
	/// Puts a property into an element or a table's row.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="target">Where it goes.</param>
	/// <param name="model">The model.</param>
	/// <param name="field">The property.</param>
	/// <param name="format">For a value, its format, such as <c>d</c>, or <see langword="null"/>.</param>
	/// <returns>The document, with the target still chosen.</returns>
	/// <exception cref="InvalidOperationException">It can't go there; the message says why.</exception>
	public static EditResult Use(DesignDocument document, OutlineTarget target, DesignModel model, ModelField field, string? format)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(target);
		ArgumentNullException.ThrowIfNull(model);
		ArgumentNullException.ThrowIfNull(field);

		DocumentModelProperty property = field.Property;
		format = string.IsNullOrWhiteSpace(format) ? null : format.Trim();

		switch (property.Kind)
		{
			case DocumentModelPropertyKind.Object:
				throw new InvalidOperationException(DesignerStrings.UseObject);

			case DocumentModelPropertyKind.Collection:
				return ModelUse.Repeat(document, target, model, field);
		}

		if (target is not { Kind: OutlineTargetKind.Element, Path: ElementPath path })
		{
			throw new InvalidOperationException(property.Kind == DocumentModelPropertyKind.Image ? DesignerStrings.UseNeedsImage : DesignerStrings.UseNeedsTextOrBarcode);
		}

		DocumentElement element = document.Get(path);
		string placeholderPath = ModelUse.PathFor(document, target, model, field, includeOwnRepeat: true);

		DocumentElement changed = (property.Kind, element) switch
		{
			(DocumentModelPropertyKind.Value, TextElement text) => text with
			{
				Runs = [.. text.Runs, new PlaceholderRun { Placeholder = Placeholder.For(placeholderPath, format), Style = text.Runs.Count > 0 ? text.Runs[^1].Style : null }],
			},
			(DocumentModelPropertyKind.Value, BarcodeElement barcode) => barcode with { DataPlaceholder = Placeholder.For(placeholderPath, format) },
			(DocumentModelPropertyKind.Image, ImageElement image)     => image with { ImagePlaceholder = Placeholder.For(placeholderPath) },
			(DocumentModelPropertyKind.Image, _)                      => throw new InvalidOperationException(DesignerStrings.UseNeedsImage),
			_                                                         => throw new InvalidOperationException(DesignerStrings.UseNeedsTextOrBarcode),
		};

		return new EditResult(document.With(path, changed), target);
	}

	/// <summary>
	/// Gets the paths of the repeats around a target, outermost first.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="target">An element or a table's row.</param>
	/// <param name="includeOwn">Whether the target's own repeat counts, as it does for what the target shows, but
	/// not for the target's repeat itself.</param>
	/// <returns>The repeats' paths.</returns>
	public static IReadOnlyList<string> RepeatsAround(DesignDocument document, OutlineTarget target, bool includeOwn)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(target);

		List<string> repeats = new List<string>();

		if (target.Path is not ElementPath path)
		{
			return repeats;
		}

		DocumentElement element = document.Root(path.Part)!;

		for (int depth = 0; ; depth++)
		{
			bool isTarget = depth == path.Indexes.Length;

			if (element.Repeat is string repeat && (!isTarget || includeOwn || target.Kind == OutlineTargetKind.TableRow))
			{
				repeats.Add(repeat);
			}

			if (isTarget)
			{
				break;
			}

			int index = path.Indexes[depth];

			if (element is TableElement table)
			{
				TableCellLocation cell = ElementTree.Locate(table, index);

				if (ElementTree.Rows(table, cell.Section)[cell.Row].Repeat is string rowRepeat)
				{
					repeats.Add(rowRepeat);
				}
			}

			element = ElementTree.Children(element)[index];
		}

		if (target is { Kind: OutlineTargetKind.TableRow } && element is TableElement rowTable
			&& ElementTree.Rows(rowTable, target.Section)[target.Row].Repeat is string own && includeOwn)
		{
			repeats.Add(own);
		}

		return repeats;
	}

	/// <summary>
	/// Gets the path a template reads a property by at a target.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="target">Where it's used.</param>
	/// <param name="model">The model.</param>
	/// <param name="field">The property.</param>
	/// <param name="includeOwnRepeat">Whether the target's own repeat is around it.</param>
	/// <returns>The path.</returns>
	/// <exception cref="InvalidOperationException">The template can't reach it there.</exception>
	public static string PathFor(DesignDocument document, OutlineTarget target, DesignModel model, ModelField field, bool includeOwnRepeat)
	{
		ArgumentNullException.ThrowIfNull(field);

		List<DocumentModelProperty>? scope = ModelUse.Scope(model, ModelUse.RepeatsAround(document, target, includeOwnRepeat));
		IReadOnlyList<DocumentModelProperty> steps = field.Steps;

		// The collection the property is inside, if any: the last collection on the way to it
		int inside = -1;

		for (int step = 0; step < steps.Count - 1; step++)
		{
			if (steps[step].Kind == DocumentModelPropertyKind.Collection)
			{
				inside = step;
			}
		}

		if (inside < 0)
		{
			// From the root, said so inside a repeat
			return scope is null ? field.FullPath : PlaceholderPath.Root + field.FullPath;
		}

		string collection = string.Join('.', steps.Take(inside + 1).Select(step => step.Name));

		if (scope is not null && scope.Count == inside + 1 && scope.Zip(steps).All(pair => ReferenceEquals(pair.First, pair.Second)))
		{
			return string.Join('.', steps.Skip(inside + 1).Select(step => step.Name));
		}

		throw new InvalidOperationException(string.Format(CultureInfo.CurrentCulture, DesignerStrings.UseOutsideRepeat, field.FullPath, collection));
	}

	/// <summary>
	/// Sets a collection as the repeat of a column or a table's row.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="target">The column or the row.</param>
	/// <param name="model">The model.</param>
	/// <param name="field">The collection.</param>
	/// <returns>The document.</returns>
	private static EditResult Repeat(DesignDocument document, OutlineTarget target, DesignModel model, ModelField field)
	{
		bool fits = target switch
		{
			{ Kind: OutlineTargetKind.TableRow }                        => true,
			{ Kind: OutlineTargetKind.Element, Path: ElementPath path } => document.Get(path) is ColumnElement,
			_                                                           => false,
		};

		if (!fits)
		{
			throw new InvalidOperationException(DesignerStrings.UseNeedsRepeat);
		}

		string repeat = ModelUse.PathFor(document, target, model, field, includeOwnRepeat: false);
		ElementPath at = target.Path!;

		DesignDocument changed = target.Kind == OutlineTargetKind.TableRow
			? document.With(at, ElementTree.WithRow((TableElement)document.Get(at), target.Section, target.Row, row => row with { Repeat = repeat }))
			: document.With(at, document.Get(at) with { Repeat = repeat });

		return new EditResult(changed, target);
	}

	/// <summary>
	/// Follows the repeats around a target to the collection whose items are in scope there.
	/// </summary>
	/// <param name="model">The model.</param>
	/// <param name="repeats">The repeats' paths, outermost first.</param>
	/// <returns>The steps to the innermost repeat's collection, or <see langword="null"/> outside any.</returns>
	/// <exception cref="InvalidOperationException">A repeat's path isn't in the model, so what's in scope isn't
	/// known.</exception>
	private static List<DocumentModelProperty>? Scope(DesignModel model, IReadOnlyList<string> repeats)
	{
		List<DocumentModelProperty>? scope = null;

		foreach (string repeat in repeats)
		{
			PlaceholderPath? read = PlaceholderPath.Parse(repeat);
			List<DocumentModelProperty> steps = read is { FromRoot: false } && scope is not null ? [.. scope] : [];
			DocumentModelType? type = steps.Count == 0 ? model.Root : steps[^1].Type;

			foreach (string name in read is { IsIndex: false } ? read.Names : [])
			{
				DocumentModelProperty? property = type?.Find(name);

				if (property is null)
				{
					throw new InvalidOperationException(string.Format(CultureInfo.CurrentCulture, DesignerStrings.UseRepeatUnknown, repeat));
				}

				steps.Add(property);
				type = property.Type;
			}

			if (steps.Count == 0 || steps[^1].Kind != DocumentModelPropertyKind.Collection)
			{
				throw new InvalidOperationException(string.Format(CultureInfo.CurrentCulture, DesignerStrings.UseRepeatUnknown, repeat));
			}

			scope = steps;
		}

		return scope;
	}
}
