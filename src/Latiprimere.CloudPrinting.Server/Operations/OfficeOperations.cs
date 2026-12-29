using System.Diagnostics.CodeAnalysis;
using Latiprimere.CloudPrinting.Server.Protocol;
using Latiprimere.CloudPrinting.Server.Queue;
using Latiprimere.CloudPrinting.Server.Resources;
using Latiprimere.Ipp.Raw;
using Microsoft.Extensions.Logging;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Operations;

/// <summary>
/// What an office asks: to share a printer, to be told of its jobs, to collect them, and to say how they went (PWG
/// 5100.18).
/// </summary>
/// <remarks>
/// There are no stored subscriptions. Every printer has one, whose events come from the jobs themselves: a job's version
/// is its event's number. So nothing is lost over a restart, and an office that was away is told what it missed.
/// </remarks>
[SuppressMessage
(
	"Design",
	"CA1001:Types that own disposable fields should be disposable",
	Justification = "The semaphore's wait handle is never asked for, so it holds nothing to release."
)]
internal sealed class OfficeOperations : PrinterOperations
{
	private const int SubscriptionId = 1;      // Every printer's one subscription
	private const int MaxPrinterValues = 25_000; // The most values kept of a printer; one with a long list of paper has thousands
	private const int MaxEvents = 500;         // The most events in one answer; the office asks for the rest next
	private const int BusyInterval = 30;       // Seconds before an office with too many requests waiting asks again
	private const int MaxDeviceIdLength = 255; // Longer than any UUID in a URI
	private const int FirstError = 0x0400;     // IPP's first status that is an error
	private const int FirstServerError = 0x0500; // And the first that may pass

	private readonly ILogger logger;                                      // Where to log
	private readonly CancellationToken stopping;                          // Cancelled when the application stops
	private readonly RequestCounter waits;                          // How many requests of each office wait
	private readonly SemaphoreSlim adding = new SemaphoreSlim(1, 1);      // Held to share a printer that is new

	/// <summary>
	/// Initialises a new instance of the <see cref="OfficeOperations"/> class.
	/// </summary>
	/// <param name="queue">The printers and jobs.</param>
	/// <param name="logger">Where to log.</param>
	/// <param name="stopping">A token that is cancelled when the application stops, which ends every wait.</param>
	internal OfficeOperations(CloudPrintQueue queue, ILogger logger, CancellationToken stopping)
		: base(queue, isForOffice: true)
	{
		this.logger = logger;
		this.stopping = stopping;
		this.waits = new RequestCounter(queue.Options.MaxWaitsPerOffice);
	}

	/// <inheritdoc/>
	protected override async Task<CloudAnswer?> DispatchAsync(CloudRequest request, CancellationToken cancellationToken)
	{
		CloudPrinter? printer = await this.Queue.FindPrinterAsync(request.OfficeId, request.PrinterName, cancellationToken).ConfigureAwait(false);

		// What an office can ask before it has shared the printer
		switch (request.Operation)
		{
			case IppOperation.GetPrinterAttributes:
				return await this.GetPrinterAttributesAsync(printer, request, cancellationToken).ConfigureAwait(false);

			case IppOperation.CreatePrinterSubscriptions:
				return OfficeOperations.CreateSubscription(request);

			case IppOperation.RenewSubscription:
			case IppOperation.CancelSubscription:
				return new CloudAnswer(OfficeOperations.IsSubscription(request, "notify-subscription-id") ? IppStatusCode.SuccessfulOk : IppStatusCode.ClientErrorNotFound);

			case IppOperation.UpdateOutputDeviceAttributes:
				return await this.UpdateOutputDeviceAttributesAsync(request, cancellationToken).ConfigureAwait(false);

			case IppOperation.GetJobs:
				return await this.GetJobsAsync(request, cancellationToken).ConfigureAwait(false);

			case IppOperation.GetJobAttributes:
				return await this.GetJobAttributesAsync(request, cancellationToken).ConfigureAwait(false);

			default:
				break;
		}

		string? deviceId = request.OperationAttributes.GetText("output-device-uuid");

		// What only the device that prints for the printer can ask. Get-Notifications needn't say which that is
		Func<string, Task<CloudAnswer>>? operation = request.Operation switch
		{
			IppOperation.GetNotifications           => _ => this.GetNotificationsAsync(request, cancellationToken),
			IppOperation.DeregisterOutputDevice     => device => this.DeregisterAsync(request, device, cancellationToken),
			IppOperation.FetchJob                   => device => this.FetchJobAsync(request, device, cancellationToken),
			IppOperation.AcknowledgeJob             => device => this.AcknowledgeJobAsync(request, device, cancellationToken),
			IppOperation.FetchDocument              => device => this.FetchDocumentAsync(request, device, cancellationToken),
			IppOperation.AcknowledgeDocument        => device => this.AcknowledgeDocumentAsync(request, device, cancellationToken),
			IppOperation.UpdateJobStatus            => device => this.UpdateJobStatusAsync(request, device, cancellationToken),
			IppOperation.UpdateDocumentStatus       => device => this.UpdateDocumentStatusAsync(request, device, cancellationToken),
			IppOperation.UpdateActiveJobs           => device => this.UpdateActiveJobsAsync(request, device, cancellationToken),
			IppOperation.AcknowledgeIdentifyPrinter => _ => Task.FromResult(new CloudAnswer(IppStatusCode.ClientErrorNotPossible)),
			_                                       => null
		};

		if (operation is null)
		{
			return null;
		}

		if (deviceId is null && request.Operation is not (IppOperation.GetNotifications or IppOperation.AcknowledgeIdentifyPrinter))
		{
			return new CloudAnswer(IppStatusCode.ClientErrorBadRequest, "The request doesn't say which device it is from.");
		}

		if (printer is not { IsShared: true } || (deviceId is not null && deviceId != printer.DeviceId))
		{
			return new CloudAnswer(IppStatusCode.ClientErrorNotPossible, "The device doesn't share this printer.");
		}

		await this.Queue.SeeAsync(printer, cancellationToken).ConfigureAwait(false);
		CloudAnswer answer = await operation(printer.DeviceId).ConfigureAwait(false);

		// Seen at the end too, as Get-Notifications can wait longer than anything else would take
		if (request.Operation == IppOperation.GetNotifications)
		{
			await this.Queue.SeeAsync(printer, cancellationToken).ConfigureAwait(false);
		}

		return answer;
	}

	/// <summary>
	/// Answers Create-Printer-Subscriptions with the printer's one subscription.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <returns>The answer.</returns>
	private static CloudAnswer CreateSubscription(CloudRequest request)
	{
		if (request.SubscriptionAttributes.Has("notify-recipient-uri") || request.SubscriptionAttributes.GetText("notify-pull-method") is not (null or "ippget"))
		{
			return new CloudAnswer
			(
				IppStatusCode.ClientErrorAttributesOrValuesNotSupported,
				"Events can only be fetched, with Get-Notifications.",
				unsupported: request.SubscriptionAttributes.Has("notify-recipient-uri") ? "notify-recipient-uri" : "notify-pull-method"
			);
		}

		CloudAnswer answer = new CloudAnswer();
		answer.SubscriptionAttributes.Add
		(
			new IppAttributeSet()
				.Add(Tag.Integer, "notify-subscription-id", OfficeOperations.SubscriptionId)
				.Add(Tag.Integer, "notify-lease-duration", 0)
		);

		return answer;
	}

	/// <summary>
	/// Checks whether a request names the printer's subscription.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="name">The attribute that names it.</param>
	/// <returns>Whether it does.</returns>
	private static bool IsSubscription(CloudRequest request, string name)
	{
		return request.OperationAttributes.GetIntegers(name).Contains(OfficeOperations.SubscriptionId);
	}

	/// <summary>
	/// Checks whether a job is one that a device has.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="deviceId">The device.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsAssigned(CloudJob job, string deviceId)
	{
		return job.DeviceId == deviceId;
	}

	/// <summary>
	/// Answers that a device doesn't have a job.
	/// </summary>
	/// <returns>The answer.</returns>
	private static CloudAnswer NotAssigned()
	{
		return new CloudAnswer(IppStatusCode.ClientErrorNotPossible, "The device doesn't have this job.");
	}

	/// <summary>
	/// Maps what an office gives as a job's state.
	/// </summary>
	/// <param name="value">IPP's value.</param>
	/// <returns>The state, or <see langword="null"/> if it isn't one.</returns>
	private static CloudJobState? ToState(int value)
	{
		return value switch
		{
			// Waiting in the office is as good as being printed: it is no longer waiting here
			3 or 4 or 5 => CloudJobState.Processing,
			6           => CloudJobState.Stopped,
			7           => CloudJobState.Canceled,
			8           => CloudJobState.Aborted,
			9           => CloudJobState.Completed,
			_           => null
		};
	}

	/// <summary>
	/// Answers Get-Printer-Attributes.
	/// </summary>
	/// <param name="printer">The printer, or <see langword="null"/> if the office hasn't shared it.</param>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> GetPrinterAttributesAsync(CloudPrinter? printer, CloudRequest request, CancellationToken cancellationToken)
	{
		int queued = await this.Queue.CountUnfinishedJobsAsync(request.OfficeId, request.PrinterName, cancellationToken).ConfigureAwait(false);
		IppAttributeSet all = PrinterDescription.DescribeToOffice(request.PrinterName, printer, queued, request.PrinterUri, this.Queue.Now);

		CloudAnswer answer = new CloudAnswer();
		answer.PrinterAttributes.Add(RequestedAttributes.Select(all, request, PrinterDescription.IsTemplate));

		return answer;
	}

	/// <summary>
	/// Answers Update-Output-Device-Attributes, which shares the printer the first time.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> UpdateOutputDeviceAttributesAsync(CloudRequest request, CancellationToken cancellationToken)
	{
		string? deviceId = request.OperationAttributes.GetText("output-device-uuid");

		if (deviceId is null or { Length: 0 or > OfficeOperations.MaxDeviceIdLength })
		{
			return new CloudAnswer(IppStatusCode.ClientErrorBadRequest, "The request doesn't say which device it is from.");
		}

		if (await this.Queue.FindPrinterAsync(request.OfficeId, request.PrinterName, cancellationToken).ConfigureAwait(false) is not null)
		{
			return await this.ShareAsync(request, deviceId, cancellationToken).ConfigureAwait(false);
		}

		// One at a time, or many at once would each find room for one more
		await this.adding.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			return await this.ShareNewAsync(request, deviceId, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			this.adding.Release();
		}
	}

	/// <summary>
	/// Shares a printer that isn't there yet, if the office can have another.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="deviceId">The device that shares it.</param>
	/// <param name="cancellationToken">Cancels it.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> ShareNewAsync(CloudRequest request, string deviceId, CancellationToken cancellationToken)
	{
		if (await this.Queue.CountPrintersAsync(request.OfficeId, cancellationToken).ConfigureAwait(false) >= this.Queue.Options.MaxPrintersPerOffice)
		{
			CloudPrintLog.TooManyPrinters(this.logger, request.OfficeId, this.Queue.Options.MaxPrintersPerOffice);

			return new CloudAnswer(IppStatusCode.ClientErrorNotPossible, "The office shares as many printers as it can.");
		}

		return await this.ShareAsync(request, deviceId, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Shares a printer, or changes what is known of one.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="deviceId">The device that shares it.</param>
	/// <param name="cancellationToken">Cancels it.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> ShareAsync(CloudRequest request, string deviceId, CancellationToken cancellationToken)
	{
		CloudPrinter? before = null;
		CloudPrinter? after;

		try
		{
			after = await this.Queue
				.ChangePrinterAsync
				(
					request.OfficeId,
					request.PrinterName,
					current =>
					{
						before = current;
						bool isSame = current?.DeviceId == deviceId;

						// Another device can take over only once the one there is gone
						if (current is not null && !isSame && this.Queue.IsConnected(current))
						{
							return null;
						}

						IppAttributeSet known = current is { IsShared: true } && isSame ? current.Attributes : new IppAttributeSet();
						IppAttributeSet updated = known.Apply(request.PrinterAttributes);

						// One office's printers are read whenever the application lists them all
						if (updated.Count > OfficeOperations.MaxPrinterValues)
						{
							throw new FormatException("The printer says too much of itself.");
						}

						return new CloudPrinter
						{
							OfficeId   = request.OfficeId,
							Name       = request.PrinterName,
							DeviceId   = deviceId,
							IsShared   = true,
							LastSeenAt = this.Queue.Now,
							Attributes = updated
						};
					},
					cancellationToken
				)
				.ConfigureAwait(false);
		}
		catch (FormatException exception)
		{
			return new CloudAnswer(IppStatusCode.ClientErrorBadRequest, exception.Message);
		}

		if (after is null)
		{
			CloudPrintLog.PrinterTaken(this.logger, request.OfficeId, request.PrinterName);

			return new CloudAnswer(IppStatusCode.ClientErrorNotPossible, "Another device shares this printer.");
		}

		if (before is not { IsShared: true } || before.DeviceId != deviceId)
		{
			CloudPrintLog.PrinterShared(this.logger, request.OfficeId, request.PrinterName);
		}

		if (before is not null && before.DeviceId != deviceId)
		{
			await this.LoseJobsAsync(request, job => job.DeviceId != deviceId, cancellationToken).ConfigureAwait(false);
		}

		return new CloudAnswer();
	}

	/// <summary>
	/// Answers Deregister-Output-Device. The printer and its jobs stay, as an office's software does this whenever it
	/// stops, and the jobs are still wanted when it starts again.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="deviceId">The device.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> DeregisterAsync(CloudRequest request, string deviceId, CancellationToken cancellationToken)
	{
		await this.Queue
			.ChangePrinterAsync
			(
				request.OfficeId,
				request.PrinterName,
				current => current is { IsShared: true } && current.DeviceId == deviceId ? current with { IsShared = false } : null,
				cancellationToken
			)
			.ConfigureAwait(false);

		CloudPrintLog.PrinterUnshared(this.logger, request.OfficeId, request.PrinterName);

		return new CloudAnswer();
	}

	/// <summary>
	/// Answers Get-Notifications, waiting for an event if there is none yet and the request says it can.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token that is cancelled when the office stops waiting.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> GetNotificationsAsync(CloudRequest request, CancellationToken cancellationToken)
	{
		if (!OfficeOperations.IsSubscription(request, "notify-subscription-ids"))
		{
			return new CloudAnswer(IppStatusCode.ClientErrorNotFound, "There is no such subscription.");
		}

		int from = request.OperationAttributes.GetInteger("notify-sequence-numbers") ?? 1;
		bool canWait = request.OperationAttributes.IsTrue("notify-wait");
		int interval = 0;

		// The number before the jobs, so a change between the two is seen as one to come
		int known = await this.Queue.WaitForChangeAsync(request.OfficeId, request.PrinterName, after: -1, cancellationToken).ConfigureAwait(false);
		IReadOnlyList<CloudJob> changed = await this.GetChangedJobsAsync(request, from, cancellationToken).ConfigureAwait(false);

		if (changed.Count == 0)
		{
			if (!canWait)
			{
				interval = OfficeOperations.BusyInterval;
			}
			else if (!this.waits.TryEnter(request.OfficeId))
			{
				interval = OfficeOperations.BusyInterval;
			}
			else
			{
				try
				{
					changed = await this.WaitForJobsAsync(request, from, known, cancellationToken).ConfigureAwait(false);
				}
				finally
				{
					this.waits.Leave(request.OfficeId);
				}
			}
		}

		CloudAnswer answer = new CloudAnswer();

		answer.OperationAttributes
			.Add(Tag.Integer, "notify-get-interval", interval)
			.Add(Tag.Integer, "printer-up-time", IppTime.ToSeconds(this.Queue.Now));

		answer.EventAttributes.AddRange(changed.OrderBy(job => job.Stored.Version).Take(OfficeOperations.MaxEvents).Select(job => this.CreateEvent(job, request)));

		return answer;
	}

	/// <summary>
	/// Reads the jobs that have changed since the last event an office had. One that starts afresh isn't told of jobs
	/// that finished before.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="from">The first event's number.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The jobs.</returns>
	private Task<IReadOnlyList<CloudJob>> GetChangedJobsAsync(CloudRequest request, int from, CancellationToken cancellationToken)
	{
		return this.Queue.GetJobsAsync(request.OfficeId, request.PrinterName, includeFinished: from > 1, cancellationToken, changedFrom: from);
	}

	/// <summary>
	/// Waits for a job to change, until the office gives up, the application stops or the longest wait has passed.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="from">The first event's number.</param>
	/// <param name="known">The latest number known.</param>
	/// <param name="cancellationToken">A token that is cancelled when the office stops waiting.</param>
	/// <returns>The jobs that changed; none if the wait ended first.</returns>
	private async Task<IReadOnlyList<CloudJob>> WaitForJobsAsync(CloudRequest request, int from, int known, CancellationToken cancellationToken)
	{
		using CancellationTokenSource longest = new CancellationTokenSource(this.Queue.Options.NotificationWait, this.Queue.TimeProvider);
		using CancellationTokenSource end = CancellationTokenSource.CreateLinkedTokenSource(longest.Token, this.stopping, cancellationToken);

		try
		{
			while (true)
			{
				known = await this.Queue.WaitForChangeAsync(request.OfficeId, request.PrinterName, known, end.Token).ConfigureAwait(false);
				IReadOnlyList<CloudJob> changed = await this.GetChangedJobsAsync(request, from, end.Token).ConfigureAwait(false);

				if (changed.Count > 0)
				{
					return changed;
				}
			}
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			return [];
		}
	}

	/// <summary>
	/// Describes the event of a job's last change.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="request">The request.</param>
	/// <returns>The attributes.</returns>
	private IppAttributeSet CreateEvent(CloudJob job, CloudRequest request)
	{
		IppAttributeSet set = new IppAttributeSet()
			.Add(Tag.Charset, "notify-charset", "utf-8")
			.Add(Tag.NaturalLanguage, "notify-natural-language", "en")
			.Add(Tag.Uri, "notify-printer-uri", request.PrinterUri)
			.Add(Tag.Integer, "notify-subscription-id", OfficeOperations.SubscriptionId)
			.Add(Tag.Integer, "notify-sequence-number", job.Stored.Version)
			.Add(Tag.Keyword, "notify-subscribed-event", job.IsFetchable ? "job-fetchable" : "job-state-changed")
			.Add(Tag.TextWithoutLanguage, "notify-text", job.IsFetchable ? "A job can be fetched." : "A job has changed.")
			.Add(Tag.Integer, "notify-job-id", job.Id)
			.Add(Tag.Integer, "printer-up-time", IppTime.ToSeconds(this.Queue.Now));

		return JobDescription.AddState(set, job, isForOffice: true);
	}

	/// <summary>
	/// Answers Fetch-Job.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="deviceId">The device.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> FetchJobAsync(CloudRequest request, string deviceId, CancellationToken cancellationToken)
	{
		CloudJob? job = await this.FindJobAsync(request, cancellationToken).ConfigureAwait(false);

		if (job is null)
		{
			return PrinterOperations.JobNotFound();
		}

		if (!job.IsFetchable)
		{
			return job.DeviceId is not null && !OfficeOperations.IsAssigned(job, deviceId)
				? OfficeOperations.NotAssigned()
				: new CloudAnswer(IppStatusCode.ClientErrorNotFetchable);
		}

		CloudAnswer answer = new CloudAnswer();
		answer.JobAttributes.Add(await this.DescribeAsync(job, request).ConfigureAwait(false));

		return answer;
	}

	/// <summary>
	/// Answers Acknowledge-Job, which gives the job to the device, or ends it if the device can't print it.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="deviceId">The device.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> AcknowledgeJobAsync(CloudRequest request, string deviceId, CancellationToken cancellationToken)
	{
		CloudJob? job = await this.FindJobAsync(request, cancellationToken).ConfigureAwait(false);

		if (job is null)
		{
			return PrinterOperations.JobNotFound();
		}

		if (request.OperationAttributes.GetInteger("fetch-status-code") is int status)
		{
			return await this.RefuseAsync(request, status, current => current.IsFetchable, "job-data-insufficient", cancellationToken).ConfigureAwait(false);
		}

		CloudJob? taken = await this
			.ChangeJobAsync(request, current => OfficeOperations.IsAssigned(current, deviceId) ? current : JobRules.Take(current, deviceId, this.Queue.Now), cancellationToken)
			.ConfigureAwait(false);

		// Said again by the device that has it, if the answer to the first didn't arrive
		return taken is null ? OfficeOperations.NotAssigned() : new CloudAnswer();
	}

	/// <summary>
	/// Deals with a job or document that the device says it can't take. One it can't take now is left to be fetched
	/// again.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="status">What the device gives as the reason: IPP's status.</param>
	/// <param name="isRefusable">Whether the job is one the device can say this of.</param>
	/// <param name="reason">IPP's keyword for the job's end.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> RefuseAsync(CloudRequest request, int status, Func<CloudJob, bool> isRefusable, string reason, CancellationToken cancellationToken)
	{
		if (status < OfficeOperations.FirstError)
		{
			return new CloudAnswer(IppStatusCode.ClientErrorBadRequest, "The status given isn't an error.");
		}

		string message = request.OperationAttributes.GetText("fetch-status-message") ?? ExceptionMessages.FormatOfficeRefused((IppStatusCode)status);

		CloudJob? refused = await this
			.ChangeJobAsync
			(
				request,
				job => !isRefusable(job) ? null : status >= OfficeOperations.FirstServerError ? job : JobRules.Refuse(job, reason, message, this.Queue.Now),
				cancellationToken
			)
			.ConfigureAwait(false);

		return refused is null ? OfficeOperations.NotAssigned() : new CloudAnswer();
	}

	/// <summary>
	/// Answers Fetch-Document. From then on the job may have printed.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="deviceId">The device.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer, with the document.</returns>
	private async Task<CloudAnswer> FetchDocumentAsync(CloudRequest request, string deviceId, CancellationToken cancellationToken)
	{
		CloudJob? job = await this.FindJobAsync(request, cancellationToken).ConfigureAwait(false);

		if (job is null || request.OperationAttributes.GetInteger("document-number") is not (null or 1))
		{
			return PrinterOperations.JobNotFound();
		}

		if (!OfficeOperations.CanFetchDocument(job, deviceId))
		{
			return OfficeOperations.NotAssigned();
		}

		IReadOnlyList<string> accepted = request.OperationAttributes.GetTexts("document-format-accepted");

		if (accepted.Count > 0 && !accepted.Contains(job.Format, StringComparer.OrdinalIgnoreCase))
		{
			return new CloudAnswer(IppStatusCode.ClientErrorDocumentFormatNotSupported, "The document is in another format, and isn't converted.");
		}

		Stream? document = await this.Queue.OpenDocumentAsync(job, cancellationToken).ConfigureAwait(false);

		if (document is null)
		{
			await this.ChangeJobAsync(request, current => JobRules.Refuse(current, "document-access-error", ExceptionMessages.DocumentMissing, this.Queue.Now), cancellationToken).ConfigureAwait(false);

			return new CloudAnswer(IppStatusCode.ClientErrorNotFound, "The document is gone.");
		}

		try
		{
			// Before any of it is sent, so a crash on the way doesn't leave the job to be printed again
			CloudJob? marked = await this
				.ChangeJobAsync(request, current => OfficeOperations.CanFetchDocument(current, deviceId) ? current with { IsDocumentFetched = true } : null, cancellationToken)
				.ConfigureAwait(false);

			if (marked is null)
			{
				await document.DisposeAsync().ConfigureAwait(false);

				return OfficeOperations.NotAssigned();
			}
		}
		catch
		{
			await document.DisposeAsync().ConfigureAwait(false);

			throw;
		}

		CloudAnswer answer = new CloudAnswer { Document = document };
		answer.OperationAttributes.Add(Tag.Keyword, "compression", "none");

		answer.DocumentAttributes.Add
		(
			new IppAttributeSet()
				.Add(Tag.Integer, "document-number", 1)
				.Add(Tag.MimeMediaType, "document-format", job.Format)
		);

		return answer;
	}

	/// <summary>
	/// Checks whether a device can collect a job's document. It can again, if the first time failed, until it says that
	/// it has it.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="deviceId">The device.</param>
	/// <returns>Whether it can.</returns>
	private static bool CanFetchDocument(CloudJob job, string deviceId)
	{
		return OfficeOperations.IsAssigned(job, deviceId) && !job.IsFinished && !job.IsCancelRequested && !job.IsDocumentAcknowledged;
	}

	/// <summary>
	/// Answers Acknowledge-Document.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="deviceId">The device.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> AcknowledgeDocumentAsync(CloudRequest request, string deviceId, CancellationToken cancellationToken)
	{
		CloudJob? job = await this.FindJobAsync(request, cancellationToken).ConfigureAwait(false);

		if (job is null)
		{
			return PrinterOperations.JobNotFound();
		}

		if (request.OperationAttributes.GetInteger("fetch-status-code") is int status)
		{
			return await this
				.RefuseAsync(request, status, current => OfficeOperations.IsAssigned(current, deviceId) && !current.IsFinished, "document-format-error", cancellationToken)
				.ConfigureAwait(false);
		}

		CloudJob? acknowledged = await this
			.ChangeJobAsync
			(
				request,
				current => !OfficeOperations.IsAssigned(current, deviceId) ? null : current.IsFinished ? current : current with { IsDocumentAcknowledged = true },
				cancellationToken
			)
			.ConfigureAwait(false);

		return acknowledged is null ? OfficeOperations.NotAssigned() : new CloudAnswer();
	}

	/// <summary>
	/// Answers Update-Document-Status. A job has one document, so its own state says it all.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="deviceId">The device.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> UpdateDocumentStatusAsync(CloudRequest request, string deviceId, CancellationToken cancellationToken)
	{
		CloudJob? job = await this.FindJobAsync(request, cancellationToken).ConfigureAwait(false);

		return job is null ? PrinterOperations.JobNotFound()
			: OfficeOperations.IsAssigned(job, deviceId) ? new CloudAnswer()
			: OfficeOperations.NotAssigned();
	}

	/// <summary>
	/// Answers Update-Job-Status.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="deviceId">The device.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> UpdateJobStatusAsync(CloudRequest request, string deviceId, CancellationToken cancellationToken)
	{
		if (await this.FindJobAsync(request, cancellationToken).ConfigureAwait(false) is null)
		{
			return PrinterOperations.JobNotFound();
		}

		IppAttributeSet given = request.JobAttributes;
		int? value = given.GetInteger("output-device-job-state");
		CloudJobState? state = given.HasTag("output-device-job-state", Tag.Unknown) ? CloudJobState.Unknown : value is int number ? OfficeOperations.ToState(number) : null;

		if (value is not null && state is null)
		{
			return new CloudAnswer(IppStatusCode.ClientErrorAttributesOrValuesNotSupported, "The state isn't one a job can have.", unsupported: "output-device-job-state");
		}

		OfficeJobReport report = new OfficeJobReport
		{
			State       = state,
			Reasons     = given.GetTexts("output-device-job-state-reasons"),
			Message     = given.GetText("output-device-job-state-message"),
			Impressions = given.GetInteger("job-impressions-completed") is int impressions and >= 0 ? impressions : null,
			Sheets      = given.GetInteger("job-media-sheets-completed") is int sheets and >= 0 ? sheets : null
		};

		CloudJob? updated = await this
			.ChangeJobAsync(request, job => OfficeOperations.IsAssigned(job, deviceId) ? JobRules.Report(job, report, this.Queue.Now) : null, cancellationToken)
			.ConfigureAwait(false);

		return updated is null ? OfficeOperations.NotAssigned() : new CloudAnswer();
	}

	/// <summary>
	/// Answers Update-Active-Jobs, with which a device that was away says which jobs it still has. One it no longer knows
	/// of is offered again only if nothing of its document was sent.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="deviceId">The device.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> UpdateActiveJobsAsync(CloudRequest request, string deviceId, CancellationToken cancellationToken)
	{
		IReadOnlyList<int> ids = request.OperationAttributes.GetIntegers("job-ids");
		IReadOnlyList<int> states = request.OperationAttributes.GetIntegers("output-device-job-states");

		if (ids.Count != states.Count)
		{
			return new CloudAnswer(IppStatusCode.ClientErrorBadRequest, "The jobs and their states don't match.");
		}

		IppAttributeSet unknown = new IppAttributeSet();
		IppAttributeSet different = new IppAttributeSet();

		foreach ((int id, int state) in ids.Zip(states).DistinctBy(pair => pair.First))
		{
			OfficeJobReport report = new OfficeJobReport { State = OfficeOperations.ToState(state), IsStateOnly = true };

			CloudJob? job = await this.Queue
				.ChangeJobAsync
				(
					request.OfficeId,
					request.PrinterName,
					id,
					current => OfficeOperations.IsAssigned(current, deviceId) ? JobRules.Report(current, report, this.Queue.Now) : null,
					cancellationToken
				)
				.ConfigureAwait(false);

			if (job is null)
			{
				unknown.Add(Tag.Integer, "job-ids", id);

				continue;
			}

			int told = job.IsCancelRequested && !job.IsFinished ? (int)CloudJobState.Canceled : (int)job.State;

			// One that ended here as unknown has no value to tell, and ends for the device too
			if (told != state && (job.IsFinished || job.IsCancelRequested))
			{
				different
					.Add(Tag.Integer, "job-ids", id)
					.Add(Tag.Enum, "output-device-job-states", told == (int)CloudJobState.Unknown ? (int)CloudJobState.Aborted : told);
			}
		}

		await this.LoseJobsAsync(request, job => OfficeOperations.IsAssigned(job, deviceId) && !ids.Contains(job.Id), cancellationToken).ConfigureAwait(false);

		CloudAnswer answer = new CloudAnswer(unknown.Names.Count > 0 ? IppStatusCode.SuccessfulOkIgnoredOrSubstitutedAttributes : IppStatusCode.SuccessfulOk);
		answer.UnsupportedAttributes.Add(unknown);

		foreach (string name in different.Names)
		{
			answer.OperationAttributes.Copy(different, name);
		}

		return answer;
	}

	/// <summary>
	/// Deals with a printer's jobs whose device no longer has them.
	/// </summary>
	/// <param name="request">The request, for the printer.</param>
	/// <param name="isLost">Which they are, of those a device had.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>A task that completes once it is done.</returns>
	private async Task LoseJobsAsync(CloudRequest request, Func<CloudJob, bool> isLost, CancellationToken cancellationToken)
	{
		foreach (CloudJob job in await this.Queue.GetJobsAsync(request.OfficeId, request.PrinterName, includeFinished: false, cancellationToken).ConfigureAwait(false))
		{
			if (job.DeviceId is null || !isLost(job))
			{
				continue;
			}

			CloudJob? lost = await this.Queue
				.ChangeJobAsync(request.OfficeId, request.PrinterName, job.Id, current => isLost(current) ? JobRules.Lose(current, this.Queue.Now) : null, cancellationToken)
				.ConfigureAwait(false);

			if (lost is { State: CloudJobState.Unknown })
			{
				CloudPrintLog.JobLost(this.logger, request.OfficeId, request.PrinterName, job.Id);
			}
		}
	}
}
