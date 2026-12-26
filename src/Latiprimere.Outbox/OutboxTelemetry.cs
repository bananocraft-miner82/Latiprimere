using System.Diagnostics;
using System.Diagnostics.Metrics;
using Latiprimere.Outbox.Storage;

namespace Latiprimere.Outbox;

/// <summary>
/// The outbox's spans and metrics, under <see cref="LatiprimereTelemetry.Name"/>, as the catalog's are.
/// </summary>
/// <remarks>
/// Its metrics carry the printer's ID, unlike the catalog's, as which printer's jobs are backing up is what they are
/// for; an outbox has as many printers as the application sends to.
/// </remarks>
internal static class OutboxTelemetry
{
	/// <summary>
	/// A span for each attempt to send a job: its lookup and submission, whose spans are the catalog's.
	/// </summary>
	internal const string SendSpan = "latiprimere.outbox.send";

	/// <summary>
	/// The job's identifier in the outbox.
	/// </summary>
	internal const string JobIdTag = "latiprimere.outbox.job.id";

	/// <summary>
	/// The printer's identifier, as the catalog's spans name it.
	/// </summary>
	internal const string PrinterIdTag = "latiprimere.printer.id";

	/// <summary>
	/// The attempt's number, from 1.
	/// </summary>
	internal const string AttemptTag = "latiprimere.outbox.attempt";

	/// <summary>
	/// How an attempt went: sent, retried, failed, expired, interrupted or abandoned.
	/// </summary>
	internal const string OutcomeTag = "latiprimere.outbox.outcome";

	/// <summary>
	/// A job's state, in lower case.
	/// </summary>
	internal const string StateTag = "latiprimere.outbox.state";

	/// <summary>
	/// The type of the exception an attempt failed with.
	/// </summary>
	internal const string ErrorTypeTag = "error.type";

	private static readonly string? Version = typeof(OutboxTelemetry).Assembly.GetName().Version?.ToString(); // The package's version
	private static readonly ActivitySource Source = new ActivitySource(LatiprimereTelemetry.Name, OutboxTelemetry.Version); // Spans
	private static readonly Meter Meter = new Meter(LatiprimereTelemetry.Name, OutboxTelemetry.Version);                    // Metrics

	private static readonly Counter<long> Attempts = OutboxTelemetry.Meter.CreateCounter<long>
	(
		"latiprimere.outbox.attempts",
		"{attempt}",
		"Attempts to send a job from the outbox, by outcome: sent, retried, failed, expired, interrupted or abandoned."
	);

	private static readonly Counter<long> Finished = OutboxTelemetry.Meter.CreateCounter<long>
	(
		"latiprimere.outbox.jobs.finished",
		"{job}",
		"Jobs that left the outbox, by state: sent, failed, expired or canceled."
	);

	private static readonly UpDownCounter<long> Jobs = OutboxTelemetry.Meter.CreateUpDownCounter<long>
	(
		"latiprimere.outbox.jobs",
		"{job}",
		"Jobs in the outbox not yet finished, by state: waiting, sending or unknown."
	);

	private static readonly Histogram<double> QueueDuration = OutboxTelemetry.Meter.CreateHistogram<double>
	(
		"latiprimere.outbox.job.queue_duration",
		"s",
		"How long a job took from being queued to being sent."
	);

	/// <summary>
	/// Starts the span of an attempt.
	/// </summary>
	/// <param name="sending">The job, as it is being sent.</param>
	/// <returns>The span, or <see langword="null"/> if no one listens.</returns>
	internal static Activity? StartSend(OutboxJobRecord sending)
	{
		Activity? activity = OutboxTelemetry.Source.StartActivity(OutboxTelemetry.SendSpan);
		activity?.SetTag(OutboxTelemetry.JobIdTag, sending.Id);
		activity?.SetTag(OutboxTelemetry.PrinterIdTag, sending.PrinterId);
		activity?.SetTag(OutboxTelemetry.AttemptTag, sending.Attempts);

		return activity;
	}

	/// <summary>
	/// Records how an attempt went, on its span and in the attempts' count.
	/// </summary>
	/// <param name="activity">Its span.</param>
	/// <param name="sending">The job, as it was being sent.</param>
	/// <param name="outcome">How it went.</param>
	/// <param name="exception">What it failed with, if it did.</param>
	internal static void RecordAttempt(Activity? activity, OutboxJobRecord sending, string outcome, Exception? exception)
	{
		TagList tags = new TagList
		{
			{ OutboxTelemetry.PrinterIdTag, sending.PrinterId },
			{ OutboxTelemetry.OutcomeTag, outcome }
		};

		activity?.SetTag(OutboxTelemetry.OutcomeTag, outcome);

		if (exception is not null)
		{
			string? errorType = exception.GetType().FullName;
			tags.Add(OutboxTelemetry.ErrorTypeTag, errorType);
			activity?.SetTag(OutboxTelemetry.ErrorTypeTag, errorType);
			activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
		}

		OutboxTelemetry.Attempts.Add(1, tags);
	}

	/// <summary>
	/// Records a job changing: in and out of the count of jobs in the outbox, and, as it finishes, in the count of
	/// those finished and, if it was sent, how long it waited.
	/// </summary>
	/// <param name="before">How it was, or <see langword="null"/> for a job just added.</param>
	/// <param name="after">How it is.</param>
	internal static void RecordChange(OutboxJobRecord? before, OutboxJobRecord after)
	{
		if (before is not null && before.State == after.State)
		{
			return;
		}

		if (before is not null)
		{
			OutboxTelemetry.RecordUnloaded(before);
		}

		OutboxTelemetry.RecordLoaded(after);

		if (after.IsFinished && before?.IsFinished != true)
		{
			OutboxTelemetry.Finished.Add(1, new TagList { { OutboxTelemetry.PrinterIdTag, after.PrinterId }, { OutboxTelemetry.StateTag, OutboxTelemetry.Name(after.State) } });

			if (after.State == OutboxRecordState.Sent && after.FinishedAt is DateTimeOffset sent)
			{
				OutboxTelemetry.QueueDuration.Record((sent - after.QueuedAt).TotalSeconds, new TagList { { OutboxTelemetry.PrinterIdTag, after.PrinterId } });
			}
		}
	}

	/// <summary>
	/// Counts a job into the outbox's jobs, as when the outbox starts, if it isn't finished.
	/// </summary>
	/// <param name="record">The job.</param>
	internal static void RecordLoaded(OutboxJobRecord record)
	{
		if (!record.IsFinished)
		{
			OutboxTelemetry.Jobs.Add(1, new TagList { { OutboxTelemetry.PrinterIdTag, record.PrinterId }, { OutboxTelemetry.StateTag, OutboxTelemetry.Name(record.State) } });
		}
	}

	/// <summary>
	/// Counts a job out of the outbox's jobs, as when the outbox stops, if it isn't finished.
	/// </summary>
	/// <param name="record">The job.</param>
	internal static void RecordUnloaded(OutboxJobRecord record)
	{
		if (!record.IsFinished)
		{
			OutboxTelemetry.Jobs.Add(-1, new TagList { { OutboxTelemetry.PrinterIdTag, record.PrinterId }, { OutboxTelemetry.StateTag, OutboxTelemetry.Name(record.State) } });
		}
	}

	/// <summary>
	/// Gets a state's name as tagged.
	/// </summary>
	/// <param name="state">The state.</param>
	/// <returns>Its name, in lower case.</returns>
	private static string Name(OutboxRecordState state)
	{
		return state switch
		{
			OutboxRecordState.Waiting  => "waiting",
			OutboxRecordState.Sending  => "sending",
			OutboxRecordState.Sent     => "sent",
			OutboxRecordState.Failed   => "failed",
			OutboxRecordState.Expired  => "expired",
			OutboxRecordState.Canceled => "canceled",
			_                          => "unknown"
		};
	}
}
