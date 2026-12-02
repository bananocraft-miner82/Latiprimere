using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// A print system the listing left out because it failed, with why.
/// </summary>
/// <param name="Skipped">The skipped print system, as the listing gave it.</param>
internal sealed record SkippedPrintSystemViewModel(SkippedPrintSystem Skipped)
{
	/// <summary>Gets what the banner says: the print system's name, and its exception's message.</summary>
	public string Text
	{
		get
		{
			return DemoStrings.FormatPrintSystemSkipped(this.Skipped.PrintSystemName, this.Skipped.Exception.Message);
		}
	}
}
