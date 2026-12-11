using Avalonia.Controls;

namespace Latiprimere.Demo.Views;

/// <summary>
/// The Diagnostics page: tabs for Logs, Traces, Metrics and Health.
/// </summary>
public sealed partial class DiagnosticsPageView : UserControl
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DiagnosticsPageView"/> class.
	/// </summary>
	public DiagnosticsPageView()
	{
		this.InitializeComponent();
	}
}
