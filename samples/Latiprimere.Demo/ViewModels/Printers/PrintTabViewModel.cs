using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// The Print tab, built in DA-3: until then, what it will hold.
/// </summary>
internal sealed class PrintTabViewModel : PrinterTabViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PrintTabViewModel"/> class.
	/// </summary>
	public PrintTabViewModel()
		: base(DemoStrings.PrintTabTitle)
	{
		this.Description = DemoStrings.PrintTabDescription;
	}

	/// <summary>Gets what the tab will hold.</summary>
	public string Description { get; }
}
