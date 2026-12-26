using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The properties of a table's row, which the outline shows between the table and its cells: the data it's repeated
/// over or shown for.
/// </summary>
internal static class TableRowProperties
{
	/// <summary>
	/// Gets a row's properties.
	/// </summary>
	/// <param name="table">Where the table is.</param>
	/// <param name="section">The row's section.</param>
	/// <param name="row">The row's index in its section.</param>
	/// <returns>Its properties.</returns>
	public static IReadOnlyList<DesignProperty> For(ElementPath table, TableSection section, int row)
	{
		ArgumentNullException.ThrowIfNull(table);

		string group = DesignerStrings.GroupData;
		string hint = DesignerStrings.HintPath;

		return
		[
			TableRowProperties.Text(table, section, row, group, DesignerStrings.PropertyRepeat, hint, r => r.Repeat, (r, v) => r with { Repeat = v }, TemplatePathUse.Repeat),
			TableRowProperties.Text(table, section, row, group, DesignerStrings.PropertyWhen, DesignerStrings.HintCondition, r => r.When, (r, v) => r with { When = v }, TemplatePathUse.Condition),
			TableRowProperties.Text(table, section, row, group, DesignerStrings.PropertyUnless, DesignerStrings.HintCondition, r => r.Unless, (r, v) => r with { Unless = v }, TemplatePathUse.Condition),
		];
	}

	/// <summary>
	/// Makes a property of a row that may be left out, edited as text.
	/// </summary>
	/// <param name="table">Where the table is.</param>
	/// <param name="section">The row's section.</param>
	/// <param name="row">The row's index in its section.</param>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="name">Its name, as shown.</param>
	/// <param name="hint">How to give its value.</param>
	/// <param name="read">Reads the value.</param>
	/// <param name="write">Makes the row with the value changed.</param>
	/// <param name="use">What its path is for.</param>
	/// <returns>The property.</returns>
	private static TextDesignProperty Text(ElementPath table, TableSection section, int row, string group, string name, string hint, Func<TableRow, string?> read, Func<TableRow, string?, TableRow> write, TemplatePathUse use)
	{
		return PropertyFactory.Text<TableElement>(
			table,
			group,
			name,
			hint,
			t => PropertyValues.FormatOptionalText(read(ElementTree.Rows(t, section)[row])),
			(t, v) => ElementTree.WithRow(t, section, row, r => write(r, PropertyValues.ParseOptionalText(v))),
			new PathInput(use, OutlineTarget.TableRow(table, section, row), isPlaceholder: false));
	}
}
