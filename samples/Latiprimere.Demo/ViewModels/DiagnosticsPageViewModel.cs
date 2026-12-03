using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels.Diagnostics;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// The Diagnostics page: Latiprimere's logs, traces and metrics, collected since the demo started, and its health
/// check for a printer (ADR 0068, D12 and "DA-6 in detail").
/// </summary>
/// <remarks>
/// What is collected arrives on whatever thread made it. While the page is open, it puts what is new in its lists
/// every <see cref="RefreshInterval"/>, on the UI thread, a batch at a time, so a burst of logging doesn't flood the
/// window; while it is closed, the collectors keep the last entries for it.
/// </remarks>
internal sealed class DiagnosticsPageViewModel : PageViewModel
{
	/// <summary>How often the open page puts what was collected in its lists.</summary>
	public static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(250);

	/// <summary>
	/// Initialises a new instance of the <see cref="DiagnosticsPageViewModel"/> class.
	/// </summary>
	/// <param name="logs">The log entries collected.</param>
	/// <param name="spans">The spans collected.</param>
	/// <param name="metrics">What the instruments measured.</param>
	/// <param name="health">Runs the health check.</param>
	/// <param name="printServices">Latiprimere, built from the settings.</param>
	/// <param name="settings">The settings, with the printer chosen on the Printers page.</param>
	/// <param name="clipboard">Where Copy puts the text.</param>
	public DiagnosticsPageViewModel(
		LogCollector logs,
		SpanCollector spans,
		MetricCollector metrics,
		PrinterHealthCheckRunner health,
		IPrintServices printServices,
		ICurrentSettings settings,
		IClipboardWriter clipboard)
		: base(DemoStrings.DiagnosticsPageTitle, DemoStrings.DiagnosticsPageDescription)
	{
		this.Logs = new LogsViewModel(logs, clipboard);
		this.Traces = new TracesViewModel(spans, clipboard);
		this.Metrics = new MetricsViewModel(metrics, clipboard);
		this.Health = new HealthViewModel(printServices, settings, health, clipboard);
	}

	/// <summary>Gets the Logs tab.</summary>
	public LogsViewModel Logs { get; }

	/// <summary>Gets the Traces tab.</summary>
	public TracesViewModel Traces { get; }

	/// <summary>Gets the Metrics tab.</summary>
	public MetricsViewModel Metrics { get; }

	/// <summary>Gets the Health tab.</summary>
	public HealthViewModel Health { get; }

	/// <summary>
	/// Puts what was collected since the last refresh in the Logs, Traces and Metrics tabs.
	/// </summary>
	public void Refresh()
	{
		this.Logs.Refresh();
		this.Traces.Refresh();
		this.Metrics.Refresh();
	}

	/// <inheritdoc/>
	protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		this.Health.Open(cancellationToken);

		// Until the page closes, which ends the wait quietly
		while (true)
		{
			this.Refresh();
			await Task.Delay(DiagnosticsPageViewModel.RefreshInterval, cancellationToken);
		}
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			this.Health.Dispose();
		}

		base.Dispose(disposing);
	}
}
