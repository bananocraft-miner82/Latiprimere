namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// One of the chosen printer's tabs, active while it is open.
/// </summary>
internal abstract class PrinterTabViewModel : ActivatableViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterTabViewModel"/> class.
	/// </summary>
	/// <param name="title">The tab's title.</param>
	protected PrinterTabViewModel(string title)
	{
		this.Title = title;
	}

	/// <summary>Gets the tab's title.</summary>
	public string Title { get; }
}
