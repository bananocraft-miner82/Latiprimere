using System.Collections.ObjectModel;

namespace Latiprimere.Demo.Printing;

/// <summary>
/// The jobs printed in this session, kept in memory until the demo closes.
/// </summary>
internal sealed class SessionJobs : ISessionJobs
{
	private readonly ObservableCollection<SessionJob> jobs = []; // The jobs, newest first

	/// <summary>
	/// Initialises a new instance of the <see cref="SessionJobs"/> class, with none yet.
	/// </summary>
	public SessionJobs()
	{
		this.Jobs = new ReadOnlyObservableCollection<SessionJob>(this.jobs);
	}

	/// <inheritdoc/>
	public ReadOnlyObservableCollection<SessionJob> Jobs { get; }

	/// <inheritdoc/>
	public void Add(SessionJob job)
	{
		ArgumentNullException.ThrowIfNull(job);

		this.jobs.Insert(0, job);
	}
}
