using System.Globalization;
using System.Text.RegularExpressions;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Checks a design's paths against its model with the template's own checks, as <c>Load</c> and the generator report
/// them (ADR 0081, D9), and finds the element each problem is in from the location the check gives.
/// </summary>
internal static partial class TemplateProblems
{
	/// <summary>
	/// Checks a design's paths.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="model">The model.</param>
	/// <returns>The paths that don't fit, in the order the check found them.</returns>
	public static IReadOnlyList<TemplateProblem> Of(DesignDocument design, DesignModel model)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(model);

		IReadOnlyList<DocumentTemplateProblem> found = design.ToTemplate().ProblemsWith(model.Root);

		if (found.Count == 0)
		{
			return [];
		}

		Dictionary<string, OutlineTarget> places = new Dictionary<string, OutlineTarget>(StringComparer.Ordinal);

		foreach (DesignPart part in new[] { DesignPart.Header, DesignPart.Content, DesignPart.Footer })
		{
			if (design.Root(part) is DocumentElement root)
			{
				TemplateProblems.Map(root, ElementPath.Root(part), part.ToString().ToLowerInvariant(), places);
			}
		}

		List<TemplateProblem> problems = new List<TemplateProblem>(found.Count);

		foreach (DocumentTemplateProblem problem in found)
		{
			Match match = TemplateProblems.Use().Match(problem.Location);
			string at = match.Success ? problem.Location[..match.Index] : problem.Location;
			int? run = match.Success && match.Groups["run"].Success ? int.Parse(match.Groups["run"].Value, CultureInfo.InvariantCulture) : null;

			if (places.TryGetValue(at, out OutlineTarget? target))
			{
				problems.Add(new TemplateProblem(target, run, problem.Path, problem.Message));
			}
		}

		return problems;
	}

	/// <summary>
	/// Notes the location the template's check gives each element and table row, as its JSON names them.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="path">Its path.</param>
	/// <param name="location">Its location.</param>
	/// <param name="places">Where each goes.</param>
	private static void Map(DocumentElement element, ElementPath path, string location, Dictionary<string, OutlineTarget> places)
	{
		places[location] = OutlineTarget.Element(path);

		switch (element)
		{
			case ColumnElement column:
				for (int index = 0; index < column.Children.Count; index++)
				{
					TemplateProblems.Map(column.Children[index], path.Child(index), $"{location}.children[{index}]", places);
				}

				break;

			case LayersElement layers:
				for (int index = 0; index < layers.Layers.Count; index++)
				{
					TemplateProblems.Map(layers.Layers[index], path.Child(index), $"{location}.layers[{index}]", places);
				}

				break;

			case RowElement or AbsoluteElement:
				IReadOnlyList<DocumentElement> items = ElementTree.Children(element);

				for (int index = 0; index < items.Count; index++)
				{
					TemplateProblems.Map(items[index], path.Child(index), $"{location}.items[{index}].content", places);
				}

				break;

			case DecorationElement decoration:
				TemplateProblems.Map(decoration.Content, path.Child(0), location + ".content", places);
				break;

			case TableElement table:
				int child = 0;

				foreach (TableSection section in new[] { TableSection.Header, TableSection.Body, TableSection.Footer })
				{
					IReadOnlyList<TableRow> rows = ElementTree.Rows(table, section);
					string name = section switch
					{
						TableSection.Header => "header",
						TableSection.Footer => "footer",
						_                   => "rows",
					};

					for (int row = 0; row < rows.Count; row++)
					{
						string rowLocation = $"{location}.{name}[{row}]";
						places[rowLocation] = OutlineTarget.TableRow(path, section, row);

						for (int cell = 0; cell < rows[row].Cells.Count; cell++)
						{
							TemplateProblems.Map(rows[row].Cells[cell].Content, path.Child(child++), $"{rowLocation}.cells[{cell}].content", places);
						}
					}
				}

				break;
		}
	}

	/// <summary>
	/// Matches the end of a location that names a use within an element: a text's run, a barcode's data or an
	/// image's picture.
	/// </summary>
	/// <returns>The expression.</returns>
	[GeneratedRegex(@"\.(runs\[(?<run>\d+)\]|data|image)$", RegexOptions.CultureInvariant)]
	private static partial Regex Use();
}
