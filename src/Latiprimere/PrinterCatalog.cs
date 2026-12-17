using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Latiprimere.Resources;
using Latiprimere.Telemetry;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Latiprimere;

/// <summary>
/// Finds printers across every print system supported on the current platform.
/// </summary>
/// <remarks>
/// <para>
/// Print systems are supplied by Latiprimere platform adapters. Those that report themselves as unsupported on the
/// current platform are ignored. When several print systems are supported, their printers are combined, and a print
/// system that fails while listing printers or finding the default is skipped with a logged warning, so one
/// unreachable print system doesn't hide the printers of the others. The call fails only if every print system fails.
/// </para>
/// <para>
/// The printers it returns are its own, around the print system's. A job that sets a <see cref="PrintOptions"/>
/// setting the print system's printer doesn't apply (<see cref="IPrinter.AppliedOptions"/>) is refused with
/// <see cref="NotSupportedException"/> before anything is sent. Reach what a print system's printer offers beyond
/// <see cref="IPrinter"/> with <see cref="IPrinter.GetFeature{T}"/>, not a cast.
/// </para>
/// <para>
/// The catalog doesn't own the print systems it is given and never disposes them. A dependency injection container
/// disposes the ones it created; an application that created them with a factory disposes them itself, after it has
/// finished with the catalog.
/// </para>
/// </remarks>
public sealed partial class PrinterCatalog : IPrinterCatalog
{
	private readonly IReadOnlyList<IPrintSystem> printSystems; // Print systems supported on this platform
	private readonly ILogger<PrinterCatalog> logger;           // Diagnostic logger

	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterCatalog"/> class.
	/// </summary>
	/// <param name="printSystems">The print systems registered by platform adapters.</param>
	/// <param name="logger">The diagnostic logger, or <see langword="null"/> to disable logging.</param>
	/// <exception cref="ArgumentNullException"><paramref name="printSystems"/> is <see langword="null"/>.</exception>
	public PrinterCatalog(IEnumerable<IPrintSystem> printSystems, ILogger<PrinterCatalog>? logger = null)
	{
		// Validate the arguments, falling back to a logger that discards everything
		ArgumentNullException.ThrowIfNull(printSystems);
		this.logger = logger ?? NullLogger<PrinterCatalog>.Instance;

		// Keep only the print systems that can run on this platform
		this.printSystems = printSystems.Where(printSystem => printSystem.IsSupported).ToList();

		this.LogAvailablePrintSystems();
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A print system that fails is skipped and a warning is logged. If every print system fails, the single failure
	/// is rethrown, or, when there are several, a <see cref="PrintException"/> wrapping them in an
	/// <see cref="AggregateException"/> is thrown.
	/// </remarks>
	public Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken = default)
	{
		return PrinterCatalog.TrackAsync
		(
			CatalogTelemetry.ListSpan,
			null,
			async activity =>
			{
				PrinterListing listing = await this.ListAsync(cancellationToken).ConfigureAwait(false);
				this.ThrowIfEveryPrintSystemFailed(listing.SkippedPrintSystems);

				return listing.Printers;
			},
			cancellationToken
		);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A print system that fails is skipped, a warning is logged, and it is listed in
	/// <see cref="PrinterListing.SkippedPrintSystems"/>. A failure that isn't a <see cref="PrintException"/>, such as
	/// a network error, is given as one, with it as the inner exception.
	/// </remarks>
	public Task<PrinterListing> GetPrinterListingAsync(CancellationToken cancellationToken = default)
	{
		return PrinterCatalog.TrackAsync(CatalogTelemetry.ListSpan, null, activity => this.ListAsync(cancellationToken), cancellationToken);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A printer identifier belongs to one print system, so a failure while looking it up is not skipped.
	/// </remarks>
	public Task<IPrinter> GetPrinterAsync(string printerId, CancellationToken cancellationToken = default)
	{
		// Validate the request before asking any print system
		ArgumentException.ThrowIfNullOrWhiteSpace(printerId);

		return PrinterCatalog.TrackAsync(CatalogTelemetry.GetPrinterSpan, printerId, activity => this.FindPrinterAsync(printerId, activity, cancellationToken), cancellationToken);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A print system that fails is skipped and a warning is logged. The call fails only if no default printer is
	/// found and every print system failed.
	/// </remarks>
	public Task<IPrinter?> GetDefaultPrinterAsync(CancellationToken cancellationToken = default)
	{
		return PrinterCatalog.TrackAsync(CatalogTelemetry.GetPrinterSpan, null, activity => this.FindDefaultPrinterAsync(activity, cancellationToken), cancellationToken);
	}

	/// <summary>
	/// Runs one of the catalog's operations in a span, recording its failure (ADR 0065).
	/// </summary>
	/// <typeparam name="T">What it returns.</typeparam>
	/// <param name="spanName">The span's name.</param>
	/// <param name="printerId">The printer it is about, if one is asked for.</param>
	/// <param name="operationAsync">The operation, given the span, or <see langword="null"/> if nothing listens.</param>
	/// <param name="cancellationToken">The caller's token, to tell its cancellation from a failure.</param>
	/// <returns>What it returned.</returns>
	private static async Task<T> TrackAsync<T>
	(
		string                   spanName,
		string?                  printerId,
		Func<Activity?, Task<T>> operationAsync,
		CancellationToken        cancellationToken
	)
	{
		using Activity? activity = CatalogTelemetry.StartSpan(spanName, printerId: printerId);

		try
		{
			return await operationAsync(activity).ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			// Recorded and thrown on as it was
			CatalogTelemetry.RecordException(activity, exception, cancellationToken);

			throw;
		}
	}

	/// <summary>
	/// Lists every print system's printers at once, skipping those that fail.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the listing.</param>
	/// <returns>The printers, and the print systems skipped.</returns>
	/// <exception cref="PrintSystemUnavailableException">No supported print system is available.</exception>
	private async Task<PrinterListing> ListAsync(CancellationToken cancellationToken)
	{
		// Fail clearly when nothing can print on this platform
		this.EnsurePrintSystemAvailable();

		// Ask every print system at once, so listing takes as long as the slowest, such as network discovery, rather
		// than all of them added up
		Task<(IReadOnlyList<PrinterInfo>? Printers, PrintException? Failure)>[] listings =
			new Task<(IReadOnlyList<PrinterInfo>? Printers, PrintException? Failure)>[this.printSystems.Count];

		for (int index = 0; index < this.printSystems.Count; index++)
		{
			listings[index] = PrinterCatalog.ListPrintersAsync(this.printSystems[index], cancellationToken);
		}

		(IReadOnlyList<PrinterInfo>? Printers, PrintException? Failure)[] results = await Task.WhenAll(listings).ConfigureAwait(false);

		// Combine the printers from every print system that answered, in the order the print systems were registered,
		// each named with its print system (ADR 0069), replacing any name a print system gave
		List<PrinterInfo> printers = new List<PrinterInfo>();
		List<SkippedPrintSystem> skipped = new List<SkippedPrintSystem>();

		for (int index = 0; index < results.Length; index++)
		{
			if (results[index].Failure is PrintException failure)
			{
				this.RecordFailure(this.printSystems[index], failure, skipped);
				continue;
			}

			string printSystemName = this.printSystems[index].Name;

			foreach (PrinterInfo printer in results[index].Printers ?? [])
			{
				printers.Add(printer with { PrintSystemName = printSystemName });
			}
		}

		return new PrinterListing { Printers = printers, SkippedPrintSystems = skipped };
	}

	/// <summary>
	/// Asks each print system in turn for a printer, until one knows it.
	/// </summary>
	/// <param name="printerId">The printer's ID.</param>
	/// <param name="activity">The span, given the print system that knows it, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token to cancel the lookup.</param>
	/// <returns>The catalog's printer.</returns>
	/// <exception cref="PrinterNotFoundException">No print system knows it.</exception>
	/// <exception cref="PrintSystemUnavailableException">No supported print system is available.</exception>
	private async Task<IPrinter> FindPrinterAsync(string printerId, Activity? activity, CancellationToken cancellationToken)
	{
		this.EnsurePrintSystemAvailable();

		// Ask each print system in turn; the first one that knows the printer wins
		IPrinter? foundPrinter = null;
		using IEnumerator<IPrintSystem> printSystemEnumerator = this.printSystems.GetEnumerator();

		while (foundPrinter is null && printSystemEnumerator.MoveNext())
		{
			foundPrinter = await printSystemEnumerator.Current
				.FindPrinterAsync(printerId, cancellationToken)
				.ConfigureAwait(false);
		}

		// Report a missing printer with its identifier so callers can show it
		if (foundPrinter is null)
		{
			throw PrinterNotFoundException.FromPrinterId(printerId);
		}

		activity?.SetTag(CatalogTelemetry.PrintSystemTag, printSystemEnumerator.Current.Name);

		return CatalogPrinter.Wrap(foundPrinter, printSystemEnumerator.Current.Name)!;
	}

	/// <summary>
	/// Asks each print system in turn for its default printer, until one has one, skipping those that fail.
	/// </summary>
	/// <param name="activity">The span, given the printer found, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token to cancel the lookup.</param>
	/// <returns>The catalog's printer, or <see langword="null"/> if no print system has a default.</returns>
	/// <exception cref="PrintException">Every print system failed.</exception>
	/// <exception cref="PrintSystemUnavailableException">No supported print system is available.</exception>
	private async Task<IPrinter?> FindDefaultPrinterAsync(Activity? activity, CancellationToken cancellationToken)
	{
		// Fail clearly when nothing can print on this platform
		this.EnsurePrintSystemAvailable();

		// Use the default printer of the first print system that answers with one
		IPrinter? defaultPrinter = null;
		List<SkippedPrintSystem> failures = new List<SkippedPrintSystem>();
		using IEnumerator<IPrintSystem> printSystemEnumerator = this.printSystems.GetEnumerator();

		while (defaultPrinter is null && printSystemEnumerator.MoveNext())
		{
			try
			{
				defaultPrinter = await printSystemEnumerator.Current
					.FindDefaultPrinterAsync(cancellationToken)
					.ConfigureAwait(false);
			}
			catch (PrintException exception)
			{
				this.RecordFailure(printSystemEnumerator.Current, exception, failures);
			}
			catch (Exception exception) when (PrinterCatalog.IsFailureOf(exception, cancellationToken))
			{
				// A failure of its surroundings mustn't keep the next from giving its default either
				this.RecordFailure(printSystemEnumerator.Current, PrinterCatalog.ToPrintException(printSystemEnumerator.Current, exception), failures);
			}
		}

		if (defaultPrinter is null)
		{
			this.ThrowIfEveryPrintSystemFailed(failures);

			return null;
		}

		activity?.SetTag(CatalogTelemetry.PrintSystemTag, printSystemEnumerator.Current.Name);
		activity?.SetTag(CatalogTelemetry.PrinterIdTag, PrinterIdRedaction.WithoutUserInfo(defaultPrinter.Info.Id));

		return CatalogPrinter.Wrap(defaultPrinter, printSystemEnumerator.Current.Name);
	}

	/// <summary>
	/// Logs that a print system is available and will be used.
	/// </summary>
	/// <param name="logger">The logger to write to.</param>
	/// <param name="printSystemName">The name of the print system.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "Print system {PrintSystemName} is available.")]
	private static partial void LogPrintSystemAvailable(ILogger logger, string printSystemName);

	/// <summary>
	/// Logs that no supported print system is available.
	/// </summary>
	/// <param name="logger">The logger to write to.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "No supported print system is available on this platform.")]
	private static partial void LogNoPrintSystemAvailable(ILogger logger);

	/// <summary>
	/// Logs that a print system failed and was skipped.
	/// </summary>
	/// <param name="logger">The logger to write to.</param>
	/// <param name="printSystemName">The name of the print system.</param>
	/// <param name="exception">The failure.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "Print system {PrintSystemName} failed and was skipped.")]
	private static partial void LogPrintSystemSkipped(ILogger logger, string printSystemName, Exception exception);

	/// <summary>
	/// Logs which print systems the catalog will use.
	/// </summary>
	private void LogAvailablePrintSystems()
	{
		// Warn once at construction if printing cannot work, rather than on every call
		if (this.printSystems.Count == 0)
		{
			PrinterCatalog.LogNoPrintSystemAvailable(this.logger);
		}

		foreach (IPrintSystem printSystem in this.printSystems)
		{
			PrinterCatalog.LogPrintSystemAvailable(this.logger, printSystem.Name);
		}
	}

	/// <summary>
	/// Lists one print system's printers, catching its failure so the others' printers are still returned.
	/// </summary>
	/// <param name="printSystem">The print system.</param>
	/// <param name="cancellationToken">A token to cancel the listing.</param>
	/// <returns>Its printers, or its failure.</returns>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
	private static async Task<(IReadOnlyList<PrinterInfo>? Printers, PrintException? Failure)> ListPrintersAsync
	(
		IPrintSystem      printSystem,
		CancellationToken cancellationToken
	)
	{
		try
		{
			IReadOnlyList<PrinterInfo> printers = await printSystem.GetPrintersAsync(cancellationToken).ConfigureAwait(false);

			return (printers, null);
		}
		catch (PrintException exception)
		{
			return (null, exception);
		}
		catch (Exception exception) when (PrinterCatalog.IsFailureOf(exception, cancellationToken))
		{
			// A failure of its surroundings, such as a network that can't take multicast, mustn't lose the others'
			// printers either
			return (null, PrinterCatalog.ToPrintException(printSystem, exception));
		}
	}

	/// <summary>
	/// Checks whether an exception other than a <see cref="PrintException"/> is a failure of a print system's
	/// surroundings, as a <see cref="PrintException"/> is: the network, a file, the operating system, or a timeout.
	/// A bug, such as <see cref="InvalidOperationException"/>, passes through to be seen, as does the caller's
	/// cancellation.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <param name="cancellationToken">The caller's token.</param>
	/// <returns>Whether it is such a failure.</returns>
	private static bool IsFailureOf(Exception exception, CancellationToken cancellationToken)
	{
		return exception switch
		{
			OperationCanceledException => !cancellationToken.IsCancellationRequested,
			System.Net.Sockets.SocketException or IOException or HttpRequestException or TimeoutException => true,
			UnauthorizedAccessException or System.ComponentModel.Win32Exception => true,
			_ => false,
		};
	}

	/// <summary>
	/// Wraps a print system's failure that isn't a <see cref="PrintException"/>, as one, keeping it as the inner
	/// exception.
	/// </summary>
	/// <param name="printSystem">The print system.</param>
	/// <param name="exception">Its failure.</param>
	/// <returns>The exception.</returns>
	private static PrintException ToPrintException(IPrintSystem printSystem, Exception exception)
	{
		return new PrintException(ExceptionMessages.FormatPrintSystemFailed(printSystem.Name, exception.Message), exception);
	}

	/// <summary>
	/// Logs a print system's failure and keeps it, to report, and in case every print system fails.
	/// </summary>
	/// <param name="printSystem">The print system that failed.</param>
	/// <param name="exception">The failure.</param>
	/// <param name="failures">The failures so far, which this one is added to.</param>
	private void RecordFailure(IPrintSystem printSystem, PrintException exception, List<SkippedPrintSystem> failures)
	{
		PrinterCatalog.LogPrintSystemSkipped(this.logger, printSystem.Name, exception);
		CatalogTelemetry.RecordSkipped(printSystem.Name, exception);
		failures.Add(new SkippedPrintSystem { PrintSystemName = printSystem.Name, Exception = exception });
	}

	/// <summary>
	/// Throws if every print system failed, so callers never mistake a total failure for "no printers".
	/// </summary>
	/// <param name="failures">The failures recorded during the call.</param>
	/// <exception cref="PrintException">Every print system failed.</exception>
	private void ThrowIfEveryPrintSystemFailed(IReadOnlyList<SkippedPrintSystem> failures)
	{
		if (failures.Count < this.printSystems.Count)
		{
			return;
		}

		// A single failure is rethrown as it was, keeping its stack trace and native error code
		if (failures.Count == 1)
		{
			ExceptionDispatchInfo.Throw(failures[0].Exception);
		}

		throw new PrintException(ExceptionMessages.AllPrintSystemsFailed, new AggregateException(failures.Select(failure => failure.Exception)));
	}

	/// <summary>
	/// Ensures at least one print system is available.
	/// </summary>
	/// <exception cref="PrintSystemUnavailableException">No supported print system is available.</exception>
	private void EnsurePrintSystemAvailable()
	{
		if (this.printSystems.Count == 0)
		{
			throw new PrintSystemUnavailableException();
		}
	}
}
