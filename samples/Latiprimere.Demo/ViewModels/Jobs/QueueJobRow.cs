using System.Globalization;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Jobs;

/// <summary>
/// A job in a printer's queue, as <see cref="IPrinter.GetJobsAsync"/> lists it (ADR 0070).
/// </summary>
/// <param name="Job">The job's description.</param>
internal sealed record QueueJobRow(PrintJobInfo Job)
{
	/// <summary>Gets the job's ID.</summary>
	public string JobId
	{
		get
		{
			return this.Job.JobId;
		}
	}

	/// <summary>Gets the job's name, or says the print system doesn't give it.</summary>
	public string NameText
	{
		get
		{
			return this.Job.Name ?? DemoStrings.NotReported;
		}
	}

	/// <summary>Gets the job's state.</summary>
	public string StateText
	{
		get
		{
			return DisplayNames.For(this.Job.Status.State);
		}
	}

	/// <summary>Gets who sent it and when, each or both possibly not reported.</summary>
	public string DetailText
	{
		get
		{
			string submitted = this.Job.SubmittedAt?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) ?? DemoStrings.NotReported;

			return DemoStrings.FormatQueueJobDetail(this.Job.JobId, this.Job.UserName ?? DemoStrings.NotReported, submitted);
		}
	}
}
