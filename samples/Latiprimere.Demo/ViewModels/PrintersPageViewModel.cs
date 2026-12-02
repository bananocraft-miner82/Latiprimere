using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// The Printers page: the printers Latiprimere finds, with their details, status and capabilities, and printing.
/// </summary>
internal sealed class PrintersPageViewModel : PageViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PrintersPageViewModel"/> class.
	/// </summary>
	public PrintersPageViewModel()
		: base(DemoStrings.PrintersPageTitle, DemoStrings.PrintersPageDescription)
	{
	}
}
