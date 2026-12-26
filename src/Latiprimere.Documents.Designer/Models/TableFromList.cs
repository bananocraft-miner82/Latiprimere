using System.Text;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// Makes a table of a model's list (ADR 0081, VD-8 step 4): a column for each value chosen, with its name as the
/// heading, and a body row repeated for each item.
/// </summary>
internal static class TableFromList
{
	/// <summary>
	/// Gets the values a table of a list can have as columns: its items' own, in the model's order, then those of the
	/// objects they hold.
	/// </summary>
	/// <param name="list">The list.</param>
	/// <returns>The values, each with whether it's one of the item's own.</returns>
	public static IReadOnlyList<(ModelField Field, bool IsOwn)> Values(ModelField list)
	{
		ArgumentNullException.ThrowIfNull(list);

		List<ModelField> below = ModelPaths.Below(list).ToList();

		return
		[
			.. below.Where(field => field.Property.Kind == DocumentModelPropertyKind.Value).Select(field => (field, true)),
			.. below.Where(field => field.Property.Kind == DocumentModelPropertyKind.Object)
				.SelectMany(ModelPaths.Below)
				.Where(field => field.Property.Kind == DocumentModelPropertyKind.Value)
				.Select(field => (field, false)),
		];
	}

	/// <summary>
	/// Makes a heading of a value's names, such as "Unit price" of <c>UnitPrice</c>. Letters that stand for words, as in
	/// <c>VatID</c>, are kept as they are.
	/// </summary>
	/// <param name="list">The list.</param>
	/// <param name="field">The value.</param>
	/// <returns>The heading.</returns>
	public static string Heading(ModelField list, ModelField field)
	{
		ArgumentNullException.ThrowIfNull(list);
		ArgumentNullException.ThrowIfNull(field);

		List<string> words = field.Steps.Skip(list.Steps.Count).SelectMany(step => TableFromList.Words(step.Name)).ToList();

		if (words.Count == 0)
		{
			return field.Property.Name;
		}

		IEnumerable<string> cased = words.Select((word, index) => word.Length > 1 && word.All(letter => !char.IsLower(letter)) ? word
			: index == 0 ? char.ToUpperInvariant(word[0]) + word[1..]
			: word.ToLowerInvariant());

		return string.Join(' ', cased);
	}

	/// <summary>
	/// Puts a table of a list in the document: into the panel at a place, last, or after the element there.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="at">The element at the place.</param>
	/// <param name="model">The model.</param>
	/// <param name="list">The list.</param>
	/// <param name="values">The values to make columns of.</param>
	/// <returns>The document with the table, chosen.</returns>
	/// <exception cref="InvalidOperationException">There are no values, or the list can't be repeated there.</exception>
	public static EditResult Make(DesignDocument document, ElementPath at, DesignModel model, ModelField list, IReadOnlyList<ModelField> values)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(at);
		ArgumentNullException.ThrowIfNull(model);
		ArgumentNullException.ThrowIfNull(list);
		ArgumentNullException.ThrowIfNull(values);

		if (values.Count == 0)
		{
			throw new InvalidOperationException(DesignerStrings.MakeTableNoValues);
		}

		// Into a panel, the table is inside whatever repeats the panel; after an element, only inside what repeats
		// what holds it
		bool into = EditCommands.IsList(document.Get(at));
		OutlineTarget place = OutlineTarget.Element(into ? at : EditCommands.Wrapped(document, at));
		string repeat = ModelUse.PathFor(document, place, model, list, includeOwnRepeat: into);

		TableRow header = new TableRow { Cells = values.Select(value => TableFromList.Cell(new PlainTextRun { Text = TableFromList.Heading(list, value) })).ToList() };

		TableRow body = new TableRow
		{
			Repeat = repeat,
			Cells  = values.Select(value => TableFromList.Cell(new PlaceholderRun
			{
				Placeholder = Placeholder.For(string.Join('.', value.Steps.Skip(list.Steps.Count).Select(step => step.Name)), TableFromList.Format(model, value)),
			})).ToList(),
		};

		TableElement table = (TableElement)NewElements.Make(NewElementKind.Table, document) with
		{
			Columns = values.Select(TableFromList.Column).ToList(),
			Header  = [header],
			Rows    = [body],
		};

		return EditCommands.Insert(document, OutlineTarget.Element(at), table);
	}

	/// <summary>
	/// Makes a value's column: a number at the right, and text twice as wide as anything else, which is short.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <returns>The column.</returns>
	private static TableColumn Column(ModelField value)
	{
		return ModelValueSorts.Of(value.Property.ValueType) switch
		{
			ModelValueSort.Number => TableColumn.Relative(1) with { Alignment = HorizontalAlignment.Right },
			ModelValueSort.Text   => TableColumn.Relative(2),
			_                     => TableColumn.Relative(1),
		};
	}

	/// <summary>
	/// Gets the format a value starts with: a short date or time, and a number with two decimals, or none where it's
	/// known to be whole.
	/// </summary>
	/// <param name="model">The model.</param>
	/// <param name="value">The value.</param>
	/// <returns>The format, or <see langword="null"/> for none.</returns>
	internal static string? Format(DesignModel model, ModelField value)
	{
		Type? type = value.Property.ValueType;

		return ModelValueSorts.Of(type) switch
		{
			ModelValueSort.Date   => "d",
			ModelValueSort.Time   => "t",
			ModelValueSort.Number => TableFromList.IsWhole(Nullable.GetUnderlyingType(type!) ?? type!) || ValueFormats.IsWholeInSample(model, value.Steps) ? "N0" : "N2",
			_                     => null,
		};
	}

	/// <summary>
	/// Gets whether a type holds whole numbers only.
	/// </summary>
	/// <param name="type">The number's type.</param>
	/// <returns>Whether it does.</returns>
	private static bool IsWhole(Type type)
	{
		return type != typeof(decimal) && type != typeof(double) && type != typeof(float) && type != typeof(Half);
	}

	/// <summary>
	/// Makes a cell of one run of text.
	/// </summary>
	/// <param name="run">The run.</param>
	/// <returns>The cell.</returns>
	private static TableCell Cell(TextRun run)
	{
		return new TableCell { Content = new TextElement { Runs = [run] } };
	}

	/// <summary>
	/// Splits a property's name into its words, at each capital that starts one, and at underscores.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>The words.</returns>
	private static IEnumerable<string> Words(string name)
	{
		StringBuilder word = new StringBuilder();

		for (int index = 0; index < name.Length; index++)
		{
			char letter = name[index];
			bool starts = char.IsUpper(letter) && index > 0
				&& (!char.IsUpper(name[index - 1]) || (index + 1 < name.Length && char.IsLower(name[index + 1])));

			if ((starts || letter == '_') && word.Length > 0)
			{
				yield return word.ToString();
				word.Clear();
			}

			if (letter != '_')
			{
				word.Append(letter);
			}
		}

		if (word.Length > 0)
		{
			yield return word.ToString();
		}
	}
}
