namespace Latiprimere.Outbox.Storage;

/// <summary>
/// Where a job in the outbox has got to, as it is kept on disk.
/// </summary>
internal enum OutboxRecordState
{
	/// <summary>Waiting to be sent, now or at its next attempt.</summary>
	Waiting = 0,

	/// <summary>Being sent. Found so after a restart, it may have printed.</summary>
	Sending = 1,

	/// <summary>Sent: the printer has it.</summary>
	Sent = 2,

	/// <summary>Failed for a reason that trying again wouldn't mend.</summary>
	Failed = 3,

	/// <summary>Not sent before the retry time ran out.</summary>
	Expired = 4,

	/// <summary>Canceled while waiting.</summary>
	Canceled = 5,

	/// <summary>Interrupted while being sent, so whether it printed isn't known.</summary>
	Unknown = 6,
}
