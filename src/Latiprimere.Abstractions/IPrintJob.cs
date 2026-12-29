using Latiprimere.Resources;

namespace Latiprimere;

/// <summary>
/// A job that has been submitted to a printer.
/// </summary>
/// <remarks>
/// Safe to use from several threads at once, for example to read its status on one while cancelling it on another.
/// </remarks>
public interface IPrintJob
{
	/// <summary>
	/// Gets the identifier of the job, as assigned by the print system. Unique only within its printer.
	/// </summary>
	string Id { get; }

	/// <summary>
	/// Gets the identifier of the printer the job was submitted to.
	/// </summary>
	string PrinterId { get; }

	/// <summary>
	/// Reads the job's current status from the print system.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The job's current status.</returns>
	/// <exception cref="PrintException">The print system failed to report the job's status.</exception>
	Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Asks the print system to cancel the job.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>
	/// <see langword="true"/> if the print system accepted the cancellation; the job then reports
	/// <see cref="PrintJobState.Canceled"/> once it has stopped. <see langword="false"/> if the job had already
	/// finished, which can happen between reading its status and asking to cancel it.
	/// </returns>
	/// <exception cref="NotSupportedException">The print system can't cancel jobs.</exception>
	/// <exception cref="PrintException">The print system refused or failed to cancel the job.</exception>
	Task<bool> CancelAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Asks the print system to hold the job, so it isn't printed until <see cref="ReleaseAsync"/> is called.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>
	/// <see langword="true"/> if the print system holds the job; it then reports <see cref="PrintJobState.Held"/>.
	/// <see langword="false"/> if the job can no longer be held, as when it has finished, which can happen between
	/// reading its status and asking.
	/// </returns>
	/// <exception cref="NotSupportedException">The print system or printer can't hold jobs. Nothing is sent where that's
	/// known beforehand; where it isn't, as for a CUPS queue, the printer refused the request.</exception>
	/// <exception cref="PrintException">The print system refused or failed to hold the job, as for a job of another
	/// user's that this one may not change.</exception>
	/// <remarks>
	/// <para>
	/// CUPS and network printers hold only jobs that haven't started printing, and give <see langword="false"/> for one
	/// that has. CUPS itself would hold one, stopping it, and print it again from the start once released, so its
	/// state is read first; a job that starts printing between the two requests is still held that way. The Windows
	/// spooler pauses a job that is printing where it is, as its own queue window does, and the
	/// printer may still print the pages it has already received. Check
	/// <see cref="PrinterCapabilities.SupportsHoldingJobs"/> to know beforehand. To hold a job from the start, set
	/// <see cref="PrintOptions.Hold"/> instead.
	/// </para>
	/// <para>
	/// The default implementation throws <see cref="NotSupportedException"/>.
	/// </para>
	/// </remarks>
	Task<bool> HoldAsync(CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException(ExceptionMessages.FormatJobHoldNotSupported(this.Id, this.PrinterId));
	}

	/// <summary>
	/// Asks the print system to release a held job, so it prints.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>
	/// <see langword="true"/> if the print system released the job. <see langword="false"/> if the job isn't held, or
	/// has finished.
	/// </returns>
	/// <exception cref="NotSupportedException">The print system or printer can't release jobs. Nothing is sent where that's
	/// known beforehand; where it isn't, as for a CUPS queue, the printer refused the request.</exception>
	/// <exception cref="PrintException">The print system refused or failed to release the job.</exception>
	/// <remarks>
	/// Releases jobs held with <see cref="HoldAsync"/> or <see cref="PrintOptions.Hold"/>, and on CUPS and network
	/// printers jobs held for a time with the <c>ipp:job-hold-until</c> vendor option. The default implementation
	/// throws <see cref="NotSupportedException"/>.
	/// </remarks>
	Task<bool> ReleaseAsync(CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException(ExceptionMessages.FormatJobReleaseNotSupported(this.Id, this.PrinterId));
	}

	/// <summary>
	/// Asks the print system to print the job again from the start, under the same <see cref="Id"/>.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>
	/// <see langword="true"/> if the print system restarted the job. <see langword="false"/> if it no longer has the
	/// job or its document.
	/// </returns>
	/// <exception cref="NotSupportedException">The print system or printer can't restart jobs. Nothing is sent where that's
	/// known beforehand; where it isn't, as for a CUPS queue, the printer refused the request.</exception>
	/// <exception cref="PrintException">The print system refused or failed to restart the job.</exception>
	/// <remarks>
	/// <para>
	/// What can be restarted is the print system's to decide. CUPS restarts a stopped, cancelled, aborted or finished
	/// job for as long as it keeps the job's files. The Windows spooler restarts a job still in its queue, which for a
	/// printed job means a queue set to keep printed documents. Few network printers restart jobs at all: check
	/// <see cref="PrinterCapabilities.SupportsRestartingJobs"/>.
	/// </para>
	/// <para>
	/// A watch of the job that ended when it first finished has ended; call <see cref="WatchStatusAsync"/> again to
	/// follow the restart. The default implementation throws <see cref="NotSupportedException"/>.
	/// </para>
	/// </remarks>
	Task<bool> RestartAsync(CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException(ExceptionMessages.FormatJobRestartNotSupported(this.Id, this.PrinterId));
	}

	/// <summary>
	/// Asks the print system to change the priority of a job that hasn't printed yet.
	/// </summary>
	/// <param name="priority">The new priority, from <see cref="PrintOptions.MinimumPriority"/> (1, the lowest) to
	/// <see cref="PrintOptions.MaximumPriority"/> (100, the highest).</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>
	/// <see langword="true"/> if the print system changed it. <see langword="false"/> if the job has started printing
	/// or finished, when its priority no longer matters.
	/// </returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="priority"/> is outside 1 to 100.</exception>
	/// <exception cref="NotSupportedException">The print system or printer can't change a job's priority. Nothing is
	/// sent where that's known beforehand; where it isn't, as for most network printers, the printer refused the
	/// request.</exception>
	/// <exception cref="PrintException">The print system refused or failed to change it.</exception>
	/// <remarks>
	/// The Windows spooler's priorities run from 1 to 99, so 100 is set as 99. Read a job's priority from
	/// <see cref="PrintJobInfo.Priority"/>, through <see cref="IPrinter.GetJobsAsync"/>. The default implementation
	/// throws <see cref="NotSupportedException"/>.
	/// </remarks>
	Task<bool> SetPriorityAsync(int priority, CancellationToken cancellationToken = default)
	{
		PrintOptions.ValidatePriority(priority, nameof(priority));

		throw new NotSupportedException(ExceptionMessages.FormatJobPriorityNotSupported(this.Id, this.PrinterId));
	}

	/// <summary>
	/// Follows the job until it reaches a final state, reporting each change of its status as it happens.
	/// </summary>
	/// <param name="pollInterval">How long to wait between reads of the status when the print system can't say when
	/// it changes, so it is polled (see the remarks).</param>
	/// <param name="cancellationToken">A token to stop following the job. This doesn't cancel the job itself.</param>
	/// <returns>
	/// Each distinct status the job reports, ending with its final status (completed, canceled or aborted). A status
	/// is reported again only when its state, message, reasons or page count change, never twice the same.
	/// </returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="pollInterval"/> is zero or negative, which would
	/// ask the print system for the status again and again without pause.</exception>
	/// <exception cref="PrintException">The print system failed to report the job's status: for CUPS and network
	/// printers, five reads in a row, or a password or certificate it refused.</exception>
	/// <remarks>
	/// <para>
	/// The Windows spooler signals each change to its queue, so a job there is read when one comes, rather than every
	/// <paramref name="pollInterval"/>, and at least every 30 seconds in case a change goes unsignalled. CUPS and
	/// network printers are read every <paramref name="pollInterval"/>; a read that fails, as when a printer drops off
	/// the network for a moment, is tried again at the next interval, so a job it then finishes isn't lost.
	/// </para>
	/// <para>
	/// Arguments are checked when enumeration starts. A job whose state the print system doesn't report is
	/// <see cref="PrintJobState.Unknown"/>, which isn't final, so following it goes on until
	/// <paramref name="cancellationToken"/> is cancelled: pass one with a timeout when that matters. One that has ended,
	/// but not known how (<see cref="PrintJobStatus.IsEndUnknown"/>), ends it. The default
	/// implementation reads <see cref="GetStatusAsync"/> every <paramref name="pollInterval"/>.
	/// </para>
	/// </remarks>
	IAsyncEnumerable<PrintJobStatus> WatchStatusAsync(TimeSpan pollInterval, CancellationToken cancellationToken = default)
	{
		return StatusPolling.WatchJobAsync(this, pollInterval, TimeProvider.System, cancellationToken);
	}

	/// <summary>
	/// Gets what a job of one print system offers beyond <see cref="IPrintJob"/>, or <see langword="null"/> if it
	/// offers none of that kind.
	/// </summary>
	/// <typeparam name="T">The interface asked for.</typeparam>
	/// <returns>The job as <typeparamref name="T"/>, or <see langword="null"/>.</returns>
	/// <remarks>
	/// Use this rather than a cast: jobs from printers the <see cref="IPrinterCatalog"/> gives are Latiprimere's own,
	/// around the print system's. The default implementation casts this job.
	/// </remarks>
	T? GetFeature<T>()
		where T : class
	{
		return this as T;
	}
}
