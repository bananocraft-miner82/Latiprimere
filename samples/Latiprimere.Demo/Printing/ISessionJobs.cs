using System.Collections.ObjectModel;

namespace Latiprimere.Demo.Printing;

/// <summary>
/// The jobs printed in this session, newest first, for the Jobs page (DA-4).
/// </summary>
internal interface ISessionJobs
{
	/// <summary>Gets the jobs, newest first.</summary>
	ReadOnlyObservableCollection<SessionJob> Jobs { get; }

	/// <summary>
	/// Records a job just printed.
	/// </summary>
	/// <param name="job">The job.</param>
	void Add(SessionJob job);
}
