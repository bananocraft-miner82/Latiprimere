using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// One line of the printer list: a print system's heading, or a printer.
/// </summary>
internal abstract class PrinterListEntryViewModel : ObservableObject
{
	/// <summary>Gets a value indicating whether the line can be chosen: printers can, headings can't.</summary>
	public abstract bool IsSelectable { get; }
}
