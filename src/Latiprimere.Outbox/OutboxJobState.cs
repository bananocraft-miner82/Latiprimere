namespace Latiprimere.Outbox;

/// <summary>
/// Where a job in the outbox has got to.
/// </summary>
public enum OutboxJobState
{
	/// <summary>
	/// Waiting to be sent: now, or at its next attempt while its printer can't be reached.
	/// </summary>
	Waiting = 0,

	/// <summary>
	/// Being sent to its printer.
	/// </summary>
	Sending = 1,

	/// <summary>
	/// Sent: the printer has it, as the job in <see cref="OutboxJobStatus.PrinterJobId"/>, which
	/// <see cref="IPrinter.GetJobAsync(string, CancellationToken)"/> reaches. Final.
	/// </summary>
	Sent = 2,

	/// <summary>
	/// Failed for a reason that trying again wouldn't mend, such as a refusal by the printer, given in
	/// <see cref="OutboxJobStatus.Reason"/>. Final.
	/// </summary>
	Failed = 3,

	/// <summary>
	/// Not sent before <see cref="PrintOutboxOptions.RetryFor"/> ran out. Final.
	/// </summary>
	Expired = 4,

	/// <summary>
	/// Canceled before it was sent. Final.
	/// </summary>
	Canceled = 5,

	/// <summary>
	/// Interrupted while being sent, by the outbox stopping or the process ending, so whether it printed isn't known.
	/// It isn't sent again unless <see cref="PrintOutboxOptions.ResendUnknown"/> is set; cancel it once the
	/// application has decided.
	/// </summary>
	Unknown = 6,
}
