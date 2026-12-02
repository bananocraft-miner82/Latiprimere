using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// A print system the listing left out, with why, and what can be done about it, such as trusting a CUPS server's
/// certificate.
/// </summary>
/// <param name="Skipped">The print system, as the listing gave it.</param>
internal sealed record SkippedPrintSystemViewModel(SkippedPrintSystem Skipped)
{
	/// <summary>Gets the banner's text.</summary>
	public string Text
	{
		get
		{
			return DemoStrings.FormatPrintSystemSkipped(this.Skipped.PrintSystemName, this.Skipped.Exception.Message);
		}
	}

	/// <summary>Gets what can be done about it, or null.</summary>
	public ErrorFix? Fix
	{
		get
		{
			return ErrorPresenter.Describe(this.Skipped.Exception, this.Skipped.PrintSystemName).Fix;
		}
	}
}
