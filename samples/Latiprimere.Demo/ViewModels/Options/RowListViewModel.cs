using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Printing;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// A list on the Settings page, such as the trusted fingerprints: rows that can be added and removed, each refused on
/// its own.
/// </summary>
internal sealed partial class RowListViewModel : EditableViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="RowListViewModel"/> class.
	/// </summary>
	/// <param name="field">The list's field, as the settings' checks name it.</param>
	/// <param name="edited">Tells the page it was edited.</param>
	public RowListViewModel(string field, Action edited)
		: base(edited)
	{
		this.Field = field;
	}

	/// <summary>Gets the list's field, as the settings' checks name it.</summary>
	public string Field { get; }

	/// <summary>Gets the rows.</summary>
	public ObservableCollection<RowViewModel> Rows { get; } = [];

	/// <summary>
	/// Shows saved rows in place of those shown.
	/// </summary>
	/// <param name="rows">Each row's first and second values.</param>
	public void Load(IEnumerable<(string First, string Second)> rows)
	{
		ArgumentNullException.ThrowIfNull(rows);

		this.Rows.Clear();

		foreach ((string first, string second) in rows)
		{
			this.Rows.Add(new RowViewModel(this.Edited, this.RemoveRow) { First = first, Second = second });
		}

		this.Edited();
	}

	/// <summary>
	/// Shows saved values, one a row.
	/// </summary>
	/// <param name="values">The values.</param>
	public void Load(IEnumerable<string> values)
	{
		ArgumentNullException.ThrowIfNull(values);

		this.Load(values.Select(value => (value, string.Empty)));
	}

	/// <summary>
	/// Shows what the library refused of each row beside it.
	/// </summary>
	/// <param name="errors">What was refused, by field.</param>
	/// <param name="shown">Where to note the fields shown.</param>
	public void ShowErrors(IReadOnlyDictionary<string, string> errors, ISet<string> shown)
	{
		ArgumentNullException.ThrowIfNull(errors);
		ArgumentNullException.ThrowIfNull(shown);

		this.Error = errors.GetValueOrDefault(this.Field);
		shown.Add(this.Field);

		for (int index = 0; index < this.Rows.Count; index++)
		{
			string row = OptionsCheck.Row(this.Field, index);

			this.Rows[index].Error = errors.GetValueOrDefault(row);
			shown.Add(row);
		}
	}

	/// <summary>
	/// Adds an empty row.
	/// </summary>
	[RelayCommand]
	private void Add()
	{
		this.Rows.Add(new RowViewModel(this.Edited, this.RemoveRow));
		this.Edited();
	}

	/// <summary>
	/// Takes a row out.
	/// </summary>
	/// <param name="row">The row.</param>
	private void RemoveRow(RowViewModel row)
	{
		this.Rows.Remove(row);
		this.Edited();
	}
}
