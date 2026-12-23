using System.Runtime.CompilerServices;

namespace Latiprimere;

/// <summary>
/// Follows a job or a printer by reading its status at an interval: what <see cref="IPrintJob.WatchStatusAsync"/> and
/// <see cref="IPrinter.WatchStatusAsync"/> do for implementations that have no events to wait for.
/// </summary>
internal static class StatusPolling
{
	/// <summary>
	/// The reads of a job's status in a row that may fail before following it fails: a printer that drops off the
	/// network for a moment, or restarts, mustn't lose the application a job it then finishes.
	/// </summary>
	internal const int MaxConsecutiveJobReadFailures = 5;

	/// <summary>
	/// Follows a job until it reaches a final state, reading its status at an interval. A read that fails is tried
	/// again at the next interval, up to <see cref="MaxConsecutiveJobReadFailures"/> in a row; a refused password or
	/// certificate isn't, as trying again won't change it.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="pollInterval">How long to wait between reads.</param>
	/// <param name="timeProvider">The clock the waits are timed by.</param>
	/// <param name="cancellationToken">A token to stop following the job.</param>
	/// <returns>Each distinct status, ending with the final one.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="pollInterval"/> is zero or negative.</exception>
	/// <exception cref="PrintException">The status couldn't be read that many times in a row, or the printer refused
	/// the password or certificate.</exception>
	public static async IAsyncEnumerable<PrintJobStatus> WatchJobAsync
	(
		IPrintJob                                  job,
		TimeSpan                                   pollInterval,
		TimeProvider                               timeProvider,
		[EnumeratorCancellation] CancellationToken cancellationToken
	)
	{
		ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(pollInterval, TimeSpan.Zero);

		PrintJobStatus? previous = null;
		int failures = 0;

		while (true)
		{
			PrintJobStatus current;

			try
			{
				current = await job.GetStatusAsync(cancellationToken).ConfigureAwait(false);
				failures = 0;
			}
			catch (PrintException exception)
				when (exception is not (PrintAuthenticationException or PrintCertificateException)
					&& ++failures < StatusPolling.MaxConsecutiveJobReadFailures)
			{
				// Tried again at the next interval; the last status stands meanwhile
				await Task.Delay(pollInterval, timeProvider, cancellationToken).ConfigureAwait(false);

				continue;
			}

			if (StatusPolling.HasChanged(previous, current))
			{
				yield return current;
			}

			if (current.IsTerminal)
			{
				yield break;
			}

			previous = current;
			await Task.Delay(pollInterval, timeProvider, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Follows a printer until cancelled, reading its status at an interval.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="pollInterval">How long to wait between reads.</param>
	/// <param name="timeProvider">The clock the waits are timed by, which also stamps a status that couldn't be
	/// read.</param>
	/// <param name="cancellationToken">A token to stop following the printer.</param>
	/// <returns>Each distinct status.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="pollInterval"/> is zero or negative.</exception>
	public static async IAsyncEnumerable<PrinterStatus> WatchPrinterAsync
	(
		IPrinter                                   printer,
		TimeSpan                                   pollInterval,
		TimeProvider                               timeProvider,
		[EnumeratorCancellation] CancellationToken cancellationToken
	)
	{
		ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(pollInterval, TimeSpan.Zero);

		PrinterStatus? previous = null;

		while (true)
		{
			PrinterStatus current = await StatusPolling.ReadAsync(printer, timeProvider, cancellationToken).ConfigureAwait(false);

			if (StatusPolling.HasChanged(previous, current))
			{
				yield return current;
			}

			previous = current;
			await Task.Delay(pollInterval, timeProvider, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Reads a printer's status, giving a failure to read it, such as a dropped connection, as an unknown state with
	/// why as its message, so a watch with no end isn't ended by one.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="timeProvider">The clock that stamps a status that couldn't be read.</param>
	/// <param name="cancellationToken">A token to stop reading.</param>
	/// <returns>The status.</returns>
	private static async Task<PrinterStatus> ReadAsync(IPrinter printer, TimeProvider timeProvider, CancellationToken cancellationToken)
	{
		try
		{
			return await printer.GetStatusAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (PrintException exception)
		{
			return new PrinterStatus
			{
				PrinterId    = printer.Info.Id,
				State        = PrinterState.Unknown,
				StateMessage = exception.Message,
				Timestamp    = timeProvider.GetUtcNow()
			};
		}
	}

	/// <summary>
	/// Checks whether a job's status has changed in a way worth reporting: its timestamp always changes, so only the
	/// rest is compared.
	/// </summary>
	/// <param name="previous">The status last reported, or <see langword="null"/>.</param>
	/// <param name="current">The status just read.</param>
	/// <returns>Whether its state, message, reasons or counts differ.</returns>
	public static bool HasChanged(PrintJobStatus? previous, PrintJobStatus current)
	{
		return previous is null
			|| previous.State != current.State
			|| previous.StateMessage != current.StateMessage
			|| previous.PagesCompleted != current.PagesCompleted
			|| previous.ImpressionsCompleted != current.ImpressionsCompleted
			|| previous.SheetsCompleted != current.SheetsCompleted
			|| previous.ColorImpressionsCompleted != current.ColorImpressionsCompleted
			|| previous.MonochromeImpressionsCompleted != current.MonochromeImpressionsCompleted
			|| !previous.StateReasons.SequenceEqual(current.StateReasons, StringComparer.Ordinal);
	}

	/// <summary>
	/// Checks whether a printer's status has changed in a way worth reporting.
	/// </summary>
	/// <param name="previous">The status last reported, or <see langword="null"/>.</param>
	/// <param name="current">The status just read.</param>
	/// <returns>Whether its state, message, reasons, whether it accepts jobs, or its supplies differ.</returns>
	public static bool HasChanged(PrinterStatus? previous, PrinterStatus current)
	{
		return previous is null
			|| previous.State != current.State
			|| previous.StateMessage != current.StateMessage
			|| previous.IsAcceptingJobs != current.IsAcceptingJobs
			|| !previous.StateReasons.SequenceEqual(current.StateReasons, StringComparer.Ordinal)
			|| !previous.Supplies.SequenceEqual(current.Supplies);
	}
}
