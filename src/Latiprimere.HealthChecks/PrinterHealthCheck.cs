using Latiprimere.HealthChecks.Resources;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Latiprimere.HealthChecks;

/// <summary>
/// Checks that a printer answers and takes jobs, through the application's <see cref="IPrinterCatalog"/> (ADR 0065).
/// </summary>
/// <remarks>
/// Healthy when the printer is idle or printing and doesn't say it refuses jobs; degraded when it answers but is
/// stopped, refuses jobs, or its state is unknown; and the registration's failure status when it can't be found or
/// read. The state, its message and its reasons go in the result's data.
/// </remarks>
internal sealed class PrinterHealthCheck : IHealthCheck
{
	/// <summary>The data key for the printer's state.</summary>
	internal const string StateKey = "state";

	/// <summary>The data key for the printer's message about its state.</summary>
	internal const string StateMessageKey = "stateMessage";

	/// <summary>The data key for the reasons the printer gives for its state.</summary>
	internal const string StateReasonsKey = "stateReasons";

	/// <summary>The data key for whether the printer takes jobs.</summary>
	internal const string IsAcceptingJobsKey = "isAcceptingJobs";

	/// <summary>The data key for the printer's supplies, when it reports any (ADR 0066).</summary>
	internal const string SuppliesKey = "supplies";

	private readonly IPrinterCatalog catalog; // Where the printer is found
	private readonly string printerId;        // The printer checked

	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterHealthCheck"/> class.
	/// </summary>
	/// <param name="catalog">The application's printer catalog.</param>
	/// <param name="printerId">The printer to check.</param>
	public PrinterHealthCheck(IPrinterCatalog catalog, string printerId)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentException.ThrowIfNullOrWhiteSpace(printerId);

		this.catalog = catalog;
		this.printerId = printerId;
	}

	/// <inheritdoc/>
	public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);

		PrinterStatus status;

		try
		{
			IPrinter printer = await this.catalog.GetPrinterAsync(this.printerId, cancellationToken).ConfigureAwait(false);
			status = await printer.GetStatusAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (PrintException exception)
		{
			// Not found, or not answering: the failure the application chose for this check
			string description = HealthCheckMessages.FormatPrinterUnavailable(this.printerId, exception.Message);

			return new HealthCheckResult(context.Registration.FailureStatus, description, exception);
		}

		return PrinterHealthCheck.ToResult(this.printerId, status);
	}

	/// <summary>
	/// Judges a printer's status: healthy when it is idle or printing and doesn't say it refuses jobs, otherwise
	/// degraded, as it answers.
	/// </summary>
	/// <param name="printerId">The printer's ID.</param>
	/// <param name="status">Its status.</param>
	/// <returns>The result, with the status in its data.</returns>
	internal static HealthCheckResult ToResult(string printerId, PrinterStatus status)
	{
		Dictionary<string, object> data = new Dictionary<string, object>
		{
			[PrinterHealthCheck.StateKey]        = status.State.ToString(),
			[PrinterHealthCheck.StateReasonsKey] = status.StateReasons,
		};

		if (status.StateMessage is not null)
		{
			data[PrinterHealthCheck.StateMessageKey] = status.StateMessage;
		}

		if (status.IsAcceptingJobs is bool isAcceptingJobs)
		{
			data[PrinterHealthCheck.IsAcceptingJobsKey] = isAcceptingJobs;
		}

		// Low or empty supplies don't change the result: a printer low on ink still prints (ADR 0066)
		if (status.Supplies.Count > 0)
		{
			data[PrinterHealthCheck.SuppliesKey] = status.Supplies;
		}

		string state = status.State.ToString().ToLowerInvariant();
		bool isReady = status.State is PrinterState.Idle or PrinterState.Processing && status.IsAcceptingJobs != false;

		if (isReady)
		{
			return HealthCheckResult.Healthy(HealthCheckMessages.FormatPrinterReady(printerId, state), data);
		}

		string refusal = status.IsAcceptingJobs == false ? HealthCheckMessages.PrinterRefusesJobs : string.Empty;

		return HealthCheckResult.Degraded(HealthCheckMessages.FormatPrinterNotReady(printerId, state, refusal), data: data);
	}
}
