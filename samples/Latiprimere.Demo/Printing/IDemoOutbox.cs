using Latiprimere.Outbox;

namespace Latiprimere.Demo.Printing;

/// <summary>
/// The demo's outbox, from Latiprimere.Outbox (ADR 0088): jobs for a printer that is off wait in the demo's folder
/// and are sent when it is back, while the demo runs.
/// </summary>
internal interface IDemoOutbox
{
	/// <summary>
	/// Raised, on the thread that queued it, when a job is queued.
	/// </summary>
	event EventHandler<OutboxJob>? JobQueued;

	/// <summary>
	/// Gets the folder the jobs wait in.
	/// </summary>
	string Folder { get; }

	/// <summary>
	/// Queues a job, starting the outbox if it hasn't started.
	/// </summary>
	/// <param name="printerId">The printer it is for.</param>
	/// <param name="documents">Its documents, read before this returns.</param>
	/// <param name="options">How to print it.</param>
	/// <param name="cancellationToken">A token to stop queueing it.</param>
	/// <returns>The job, on disk.</returns>
	/// <exception cref="NotSupportedException">The job has a secret the outbox won't keep on disk.</exception>
	/// <exception cref="IOException">The folder can't be written, or another copy of the demo has it.</exception>
	Task<OutboxJob> EnqueueAsync(string printerId, IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken);

	/// <summary>
	/// Gets the jobs in the outbox, starting it if it hasn't started.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The jobs, oldest first.</returns>
	/// <exception cref="IOException">The folder can't be read, or another copy of the demo has it.</exception>
	Task<IReadOnlyList<OutboxJob>> GetJobsAsync(CancellationToken cancellationToken);

	/// <summary>
	/// Tries a printer's waiting jobs at once.
	/// </summary>
	/// <param name="printerId">The printer.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once they have been told.</returns>
	Task RetryNowAsync(string printerId, CancellationToken cancellationToken);
}
