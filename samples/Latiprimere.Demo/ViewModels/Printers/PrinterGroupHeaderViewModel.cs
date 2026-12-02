namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// The heading above one print system's printers, named as <see cref="PrinterInfo.PrintSystemName"/> gives it.
/// </summary>
internal sealed class PrinterGroupHeaderViewModel : PrinterListEntryViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterGroupHeaderViewModel"/> class.
	/// </summary>
	/// <param name="title">The print system's name.</param>
	public PrinterGroupHeaderViewModel(string title)
	{
		this.Title = title;
	}

	/// <summary>Gets the print system's name.</summary>
	public string Title { get; }

	/// <inheritdoc/>
	public override bool IsSelectable
	{
		get
		{
			return false;
		}
	}
}
