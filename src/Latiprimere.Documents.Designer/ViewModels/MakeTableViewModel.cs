using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// The choice of columns for a table made from a model's list (ADR 0081, VD-8 step 4).
/// </summary>
internal sealed partial class MakeTableViewModel : ObservableObject
{
	private readonly Action<IReadOnlyList<ModelField>> make;

	private readonly Action? repeat;

	/// <summary>
	/// Makes the choice.
	/// </summary>
	/// <param name="list">The list.</param>
	/// <param name="make">Makes the table, of the values chosen.</param>
	/// <param name="repeat">Repeats what the list was dropped on instead, or <see langword="null"/> where it can't be.</param>
	public MakeTableViewModel(ModelField list, Action<IReadOnlyList<ModelField>> make, Action? repeat)
	{
		ArgumentNullException.ThrowIfNull(list);
		ArgumentNullException.ThrowIfNull(make);

		this.make = make;
		this.repeat = repeat;
		this.Title = DesignerStrings.FormatMakeTableTitle(list.Property.Name);
		this.RepeatText = DesignerStrings.FormatMakeTableRepeat(list.Property.Name);
		this.Columns = TableFromList.Values(list).Select(value => new MakeTableColumnViewModel(value.Field, TableFromList.Heading(list, value.Field), value.IsOwn)).ToList();

		foreach (MakeTableColumnViewModel column in this.Columns)
		{
			column.PropertyChanged += this.OnColumnChanged;
		}
	}

	/// <summary>Raised when it's been answered, so it closes.</summary>
	public event EventHandler? Done;

	/// <summary>Gets its title, such as "Make a table of Lines".</summary>
	public string Title { get; }

	/// <summary>Gets the words for repeating the panel instead.</summary>
	public string RepeatText { get; }

	/// <summary>Gets the values offered.</summary>
	public IReadOnlyList<MakeTableColumnViewModel> Columns { get; }

	/// <summary>Gets a value indicating whether what the list was dropped on can be repeated for it instead.</summary>
	public bool CanRepeat
	{
		get
		{
			return this.repeat is not null;
		}
	}

	/// <summary>
	/// Makes the table.
	/// </summary>
	[RelayCommand(CanExecute = nameof(HasChosen))]
	private void Make()
	{
		this.Done?.Invoke(this, EventArgs.Empty);
		this.make(this.Columns.Where(column => column.IsChosen).Select(column => column.Field).ToList());
	}

	/// <summary>
	/// Repeats what the list was dropped on instead.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanRepeat))]
	private void Repeat()
	{
		this.Done?.Invoke(this, EventArgs.Empty);
		this.repeat?.Invoke();
	}

	/// <summary>
	/// Closes it, with nothing changed.
	/// </summary>
	[RelayCommand]
	private void Cancel()
	{
		this.Done?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>Gets a value indicating whether a value is ticked, as a table needs a column.</summary>
	/// <returns>Whether one is.</returns>
	private bool HasChosen()
	{
		return this.Columns.Any(column => column.IsChosen);
	}

	/// <summary>
	/// Tells the button whether there's a column to make.
	/// </summary>
	/// <param name="sender">The value.</param>
	/// <param name="e">What changed.</param>
	private void OnColumnChanged(object? sender, PropertyChangedEventArgs e)
	{
		this.MakeCommand.NotifyCanExecuteChanged();
	}
}
