using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// The Diagnostics page: Latiprimere's logs, traces and metrics, and health checks.
/// </summary>
internal sealed class DiagnosticsPageViewModel : PageViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DiagnosticsPageViewModel"/> class.
	/// </summary>
	public DiagnosticsPageViewModel()
		: base(DemoStrings.DiagnosticsPageTitle, DemoStrings.DiagnosticsPageDescription)
	{
	}
}
