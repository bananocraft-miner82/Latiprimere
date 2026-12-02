using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// The job printed last from the Print tab: followed with <see cref="IPrintJob.WatchStatusAsync"/> while the tab is
/// open, until it ends, and cancelled with <see cref="IPrintJob.CancelAsync"/>.
/// </summary>
internal sealed partial class LastJobViewModel : ActivatableViewModel
{
	private const string ReasonSeparator = ", "; // Between the job's reasons

	private readonly IPrintJob job; // The job

	/// <summary>
	/// Initialises a new instance of the <see cref="LastJobViewModel"/> class.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="contentName">What was printed.</param>
	public LastJobViewModel(IPrintJob job, string contentName)
	{
		ArgumentNullException.ThrowIfNull(job);

		this.job = job;
		this.ContentName = contentName;
		this.StateText = DisplayNames.For(PrintJobState.Pending);
		this.PagesText = string.Empty;
		this.ReasonsText = string.Empty;
	}

	/// <summary>Gets the job's ID.</summary>
	public string JobId
	{
		get
		{
			return this.job.Id;
		}
	}

	/// <summary>Gets what was printed.</summary>
	public string ContentName { get; }

	/// <summary>Gets or sets the job's state.</summary>
	[ObservableProperty]
	public partial string StateText { get; set; }

	/// <summary>Gets or sets the pages printed so far, or empty when the print system doesn't say.</summary>
	[ObservableProperty]
	public partial string PagesText { get; set; }

	/// <summary>Gets or sets the print system's message about the job, or null.</summary>
	[ObservableProperty]
	public partial string? MessageText { get; set; }

	/// <summary>Gets or sets why the job is in its state, as IPP keywords, or empty.</summary>
	[ObservableProperty]
	public partial string ReasonsText { get; set; }

	/// <summary>Gets or sets a value indicating whether the job has ended: printed, cancelled or aborted.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(CancelCommand))]
	public partial bool IsFinished { get; set; }

	/// <summary>Gets or sets what came of cancelling, or null.</summary>
	[ObservableProperty]
	public partial string? CancelResult { get; set; }

	/// <summary>
	/// Shows a status of the job.
	/// </summary>
	/// <param name="status">The status.</param>
	public void Apply(PrintJobStatus status)
	{
		ArgumentNullException.ThrowIfNull(status);

		this.StateText = DisplayNames.For(status.State);

		this.PagesText = status.PagesCompleted is int pages
			? DemoStrings.FormatJobPages(pages.ToString(CultureInfo.CurrentCulture))
			: string.Empty;

		this.MessageText = string.IsNullOrWhiteSpace(status.StateMessage) ? null : status.StateMessage;
		this.ReasonsText = string.Join(LastJobViewModel.ReasonSeparator, status.StateReasons);
		this.IsFinished = status.IsTerminal;
	}

	/// <inheritdoc/>
	protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		// Follow it until it ends, or the tab closes; a job that has ended has nothing more to say
		if (this.IsFinished)
		{
			return;
		}

		await foreach (PrintJobStatus status in this.job.WatchStatusAsync(PrintJobExtensions.DefaultPollInterval, cancellationToken))
		{
			this.Apply(status);
		}
	}

	/// <summary>
	/// Asks the print system to cancel the job.
	/// </summary>
	/// <returns>A task that completes once it has answered.</returns>
	[RelayCommand(CanExecute = nameof(CanCancel))]
	private async Task CancelAsync()
	{
		try
		{
			bool cancelled = await this.job.CancelAsync(CancellationToken.None);

			this.CancelResult = cancelled ? DemoStrings.JobCancelled : DemoStrings.JobNotCancelled;
		}
		catch (PrintException exception)
		{
			this.CancelResult = ErrorPresenter.Describe(exception).Message;
		}
	}

	/// <summary>
	/// Says whether the job can still be cancelled.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanCancel()
	{
		return !this.IsFinished;
	}
}
