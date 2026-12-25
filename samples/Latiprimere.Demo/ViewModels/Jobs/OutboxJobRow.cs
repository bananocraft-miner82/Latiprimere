using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Resources;
using Latiprimere.Outbox;

namespace Latiprimere.Demo.ViewModels.Jobs;

/// <summary>
/// A job in the outbox, as the Jobs page lists it, following its changes while the page is open (ADR 0088).
/// </summary>
internal sealed partial class OutboxJobRow : ObservableObject
{
	private CancellationToken followToken; // The page's token the job is followed with, while it is

	/// <summary>
	/// Initialises a new instance of the <see cref="OutboxJobRow"/> class.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="status">Its status now.</param>
	public OutboxJobRow(OutboxJob job, OutboxJobStatus status)
	{
		ArgumentNullException.ThrowIfNull(job);

		this.Job = job;
		this.StateText = string.Empty;
		this.DetailText = string.Empty;
		this.Show(status);
	}

	/// <summary>Gets the job.</summary>
	public OutboxJob Job { get; }

	/// <summary>Gets the printer it is for.</summary>
	public string PrinterText
	{
		get
		{
			return this.Job.PrinterId;
		}
	}

	/// <summary>Gets or sets its state, as shown.</summary>
	[ObservableProperty]
	public partial string StateText { get; set; }

	/// <summary>Gets or sets what more there is to say: its attempts, when it is tried next and why, or the printer's job.</summary>
	[ObservableProperty]
	public partial string DetailText { get; set; }

	/// <summary>Gets or sets whether it can be canceled: while waiting, or unknown.</summary>
	[ObservableProperty]
	public partial bool CanCancel { get; set; }

	/// <summary>Gets or sets whether it is waiting for its printer, so can be tried now.</summary>
	[ObservableProperty]
	public partial bool CanRetry { get; set; }

	/// <summary>Gets whether it changes no more on its own: finished, or unknown.</summary>
	public bool IsSettled { get; private set; }

	/// <summary>Gets the following last started, which the tests wait for.</summary>
	public Task FollowTask { get; private set; } = Task.CompletedTask;

	/// <summary>
	/// Follows the job's changes until it settles or the page closes, unless it is followed already.
	/// </summary>
	/// <param name="pageToken">Cancelled when the page closes.</param>
	public void Follow(CancellationToken pageToken)
	{
		if (this.IsSettled || pageToken.IsCancellationRequested || (!this.FollowTask.IsCompleted && this.followToken == pageToken))
		{
			return;
		}

		this.followToken = pageToken;
		this.FollowTask = this.FollowAsync(pageToken);
	}

	/// <summary>
	/// Shows a status of the job.
	/// </summary>
	/// <param name="status">The status.</param>
	public void Show(OutboxJobStatus status)
	{
		ArgumentNullException.ThrowIfNull(status);

		this.StateText = status.State switch
		{
			OutboxJobState.Waiting  => DemoStrings.OutboxStateWaiting,
			OutboxJobState.Sending  => DemoStrings.OutboxStateSending,
			OutboxJobState.Sent     => DemoStrings.OutboxStateSent,
			OutboxJobState.Failed   => DemoStrings.OutboxStateFailed,
			OutboxJobState.Expired  => DemoStrings.OutboxStateExpired,
			OutboxJobState.Canceled => DemoStrings.OutboxStateCanceled,
			_                       => DemoStrings.OutboxStateUnknown
		};
		this.DetailText = status switch
		{
			{ State: OutboxJobState.Waiting, NextAttemptAt: DateTimeOffset next } when status.Attempts > 0
				=> string.Format(CultureInfo.CurrentCulture, DemoStrings.OutboxWaitingDetail, status.Attempts, next.ToLocalTime(), status.Reason),
			{ State: OutboxJobState.Sent }
				=> string.Format(CultureInfo.CurrentCulture, DemoStrings.OutboxSentDetail, status.PrinterJobId ?? DemoStrings.NotReported),
			{ Reason: string reason } => reason,
			_ => string.Format(CultureInfo.CurrentCulture, DemoStrings.OutboxQueuedDetail, status.QueuedAt.ToLocalTime())
		};
		this.CanCancel = status.State is OutboxJobState.Waiting or OutboxJobState.Unknown;
		this.CanRetry = status.State == OutboxJobState.Waiting;
		this.IsSettled = status.IsFinished || status.State == OutboxJobState.Unknown;
	}

	/// <summary>
	/// Shows each change until the job settles or the page closes.
	/// </summary>
	/// <param name="pageToken">Cancelled when the page closes.</param>
	/// <returns>A task that completes once following has stopped.</returns>
	private async Task FollowAsync(CancellationToken pageToken)
	{
		try
		{
			await foreach (OutboxJobStatus status in this.Job.WatchStatusAsync(pageToken))
			{
				this.Show(status);
			}
		}
		catch (OperationCanceledException) when (pageToken.IsCancellationRequested)
		{
			// The page closed: followed again when it opens
		}
	}
}
