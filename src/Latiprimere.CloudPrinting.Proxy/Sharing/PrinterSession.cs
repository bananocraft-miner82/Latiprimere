using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Latiprimere.CloudPrinting.Proxy.Connections;
using Latiprimere.CloudPrinting.Proxy.Mapping;
using Latiprimere.CloudPrinting.Proxy.Resources;
using Latiprimere.CloudPrinting.Proxy.Storage;
using Latiprimere.Ipp.Raw;
using Latiprimere.Outbox;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Proxy.Sharing;

/// <summary>
/// Shares one printer with the cloud end, as a proxy does by the IPP Shared Infrastructure Extensions (PWG 5100.18):
/// describes it, collects its jobs in order, prints them through the outbox, and reports how they stand. While the
/// cloud end can't be reached, jobs collected before go on, and what became of them is told once it can.
/// </summary>
internal sealed class PrinterSession : IDisposable
{
	private const int MaxWaitingJobs = 10;                 // The most jobs to have waiting here; the rest wait in the cloud
	private const int BadSettings = 0x040B;                // IPP's client-error-attributes-or-values-not-supported
	private const int BadDocument = 0x040A;                // IPP's client-error-document-format-not-supported
	private const int MaxFetchFailures = 3;                // How often a job can fail to be collected before others go first
	private const int MaxDocumentFailures = 10;            // How often its document can, before the job is given up
	private const string RawQueue = "Local Raw Printer";   // What CUPS says of a queue without a driver, which passes on anything as it is
	private const string KeptReference = "latiprimere-reference";  // The job's reference, in the file of the job being collected

	private readonly string name;                          // The printer's name in the cloud
	private readonly string printerId;                     // Its ID here
	private readonly bool isRawTaken;                      // Whether the cloud may send it raw documents
	private readonly string deviceId;                      // Its identifier as a device
	private readonly string printerUri;                    // Its address in the cloud
	private readonly ProxyServices services;               // What it works with
	private readonly ConcurrentDictionary<int, JobFollower> followers = new ConcurrentDictionary<int, JobFollower>();  // The jobs here that the cloud end hasn't heard the end of
	private readonly ConcurrentDictionary<JobFollower, Task> following = new ConcurrentDictionary<JobFollower, Task>();  // Following each
	private readonly Signal collect = new Signal();        // Set when there may be jobs to collect, or room for them
	private readonly Signal deliver = new Signal();        // Set when a job stands otherwise
	private readonly Lock gate = new Lock();               // Held to change the job being collected
	private readonly Dictionary<string, FailedCollection> failed = new Dictionary<string, FailedCollection>(StringComparer.Ordinal);  // Jobs that couldn't be collected, by reference
	private IPrinter? printer;                             // The printer, once found
	private PrinterCapabilities? capabilities;             // What it can do, once read
	private long describedAt;                              // When that was read
	private bool isPrinterAway;                            // Whether it couldn't be read last time
	private byte[] told = [];                              // What the cloud end was last told of it
	private int collectingId;                              // The job being collected, or 0
	private CancellationTokenSource? collecting;           // Stops collecting it
	private CancellationToken running;                     // Cancelled when it is stopped
	private volatile SharedPrinter status;                 // How it stands

	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterSession"/> class.
	/// </summary>
	/// <param name="name">The printer's name in the cloud.</param>
	/// <param name="printerId">Its ID here.</param>
	/// <param name="isRawTaken">Whether the cloud may send it raw documents.</param>
	/// <param name="device">Which device this is.</param>
	/// <param name="services">What it works with.</param>
	internal PrinterSession(string name, string printerId, bool isRawTaken, Guid device, ProxyServices services)
	{
		this.name = name;
		this.printerId = printerId;
		this.isRawTaken = isRawTaken;
		this.deviceId = ProxyFolder.ToDeviceUuid(device, name);
		this.printerUri = services.Connection.GetPrinterUri(name);
		this.services = services;
		this.status = new SharedPrinter { Name = name, PrinterId = printerId, State = SharedPrinterState.Connecting };
	}

	/// <summary>
	/// Gets how the printer stands with the cloud end.
	/// </summary>
	internal SharedPrinter Status
	{
		get
		{
			return this.status with { UnfinishedJobs = this.followers.Values.Count(follower => !follower.Report.IsFinal) };
		}
	}

	/// <summary>
	/// Shares the printer until it is stopped.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once stopped.</returns>
	[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Whatever fails, the printer is to be shared again, without anyone in the office.")]
	internal async Task RunAsync(CancellationToken cancellationToken)
	{
		this.running = cancellationToken;
		int failures = 0;
		bool isResumed = false;

		while (!cancellationToken.IsCancellationRequested)
		{
			bool isRefused = false;
			long started = Stopwatch.GetTimestamp();

			try
			{
				if (!isResumed)
				{
					await this.ResumeAsync(cancellationToken).ConfigureAwait(false);
					isResumed = true;
				}

				await this.ShareAsync(cancellationToken).ConfigureAwait(false);
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				break;
			}
			catch (CloudException exception)
			{
				isRefused = exception.Failure is CloudFailure.Refused or CloudFailure.Answered;
				this.SetDisconnected(isRefused ? SharedPrinterState.Refused : SharedPrinterState.Unreachable, exception);
			}
			catch (Exception exception)
			{
				CloudPrintProxyLog.SharingFailed(this.services.Logger, this.name, exception);
				this.status = this.status with { State = SharedPrinterState.Unreachable, Message = ExceptionMessages.SharingFailed };
			}

			// A connection that lasted starts from the shortest wait again
			failures = Stopwatch.GetElapsedTime(started) > this.services.Timings.ReconnectAtMost ? 1 : failures + 1;

			try
			{
				await Task.Delay(PrinterSession.GetDelay(this.services.Timings, failures, isRefused), cancellationToken).ConfigureAwait(false);
			}
			catch (OperationCanceledException)
			{
				break;
			}
		}

		await Task.WhenAll(this.following.Values).ConfigureAwait(false);
		this.status = this.status with { State = SharedPrinterState.Stopped, Message = null };
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.collect.Dispose();
		this.deliver.Dispose();
		this.collecting?.Dispose();

		foreach (JobFollower follower in this.followers.Values)
		{
			follower.Dispose();
		}
	}

	/// <summary>
	/// Gets how long to wait before connecting again: longer after each failure, and never quite the same, so every
	/// office doesn't come back to a restarted server at once.
	/// </summary>
	/// <param name="timings">The shortest and longest.</param>
	/// <param name="failures">The failures in a row.</param>
	/// <param name="isRefused">Whether the cloud end refuses the office, which someone has to put right.</param>
	/// <returns>The time.</returns>
	[SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "It only spreads the offices out.")]
	private static TimeSpan GetDelay(ProxyTimings timings, int failures, bool isRefused)
	{
		double wait = isRefused
			? timings.ReconnectAtMost.TotalMilliseconds
			: Math.Min(timings.ReconnectAtMost.TotalMilliseconds, timings.ReconnectAfter.TotalMilliseconds * Math.Pow(2, Math.Min(failures - 1, 20)));

		return TimeSpan.FromMilliseconds(wait * (0.5 + (Random.Shared.NextDouble() / 2)));
	}

	/// <summary>
	/// Connects, and shares the printer until the connection fails.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that ends only by failing, or by being stopped.</returns>
	private async Task ShareAsync(CancellationToken cancellationToken)
	{
		// Subscribed first, so nothing that happens while the rest is said is missed
		int subscription = await this.SubscribeAsync(cancellationToken).ConfigureAwait(false);
		this.told = [];
		await this.DescribeAsync(cancellationToken).ConfigureAwait(false);
		await this.ReconcileAsync(cancellationToken).ConfigureAwait(false);

		this.status = this.status with { State = SharedPrinterState.Connected, Message = null };
		string host = this.services.Connection.GetAddress(this.name).Host;
		CloudPrintProxyLog.Connected(this.services.Logger, this.name, host);

		using CancellationTokenSource ended = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		Task[] all =
		[
			this.ListenAsync(subscription, ended.Token),
			this.CollectAsync(ended.Token),
			this.DeliverAsync(ended.Token),
			this.KeepDescribedAsync(ended.Token)
		];

		// None ends by itself, so the first to end says why
		Task first = await Task.WhenAny(all).ConfigureAwait(false);
		await ended.CancelAsync().ConfigureAwait(false);
		await ((Task)Task.WhenAll(all)).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

		if (cancellationToken.IsCancellationRequested)
		{
			await this.UnsubscribeAsync(subscription).ConfigureAwait(false);
		}

		await first.ConfigureAwait(false);
	}

	/// <summary>
	/// Sends a request.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The answer, to dispose.</returns>
	/// <exception cref="CloudException">There is no answer, or it is an error.</exception>
	private Task<CloudReply> SendAsync(CloudRequest request, CancellationToken cancellationToken)
	{
		return this.services.Connection.SendAsync(this.name, this.deviceId, request, cancellationToken);
	}

	/// <summary>
	/// Sends a request that the cloud end may refuse, as when the job has ended there.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>Whether it was taken.</returns>
	/// <exception cref="CloudException">There is no answer.</exception>
	private async Task<bool> TrySendAsync(CloudRequest request, CancellationToken cancellationToken)
	{
		try
		{
			using CloudReply reply = await this.SendAsync(request, cancellationToken).ConfigureAwait(false);

			return true;
		}
		catch (CloudException exception) when (exception.Failure == CloudFailure.Answered)
		{
			CloudPrintProxyLog.RequestRefused(this.services.Logger, this.name, exception.Message);

			return false;
		}
	}

	/// <summary>
	/// Asks to be told of jobs.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The subscription.</returns>
	private async Task<int> SubscribeAsync(CancellationToken cancellationToken)
	{
		CloudRequest request = new CloudRequest(IppOperation.CreatePrinterSubscriptions);
		request.SubscriptionAttributes
			.Add(Tag.Keyword, "notify-pull-method", "ippget")
			.Add(Tag.Keyword, "notify-events", "job-fetchable")
			.Add(Tag.Keyword, "notify-events", "job-state-changed")
			.Add(Tag.Keyword, "notify-events", "job-completed")  // All that some give for a cancelled job
			.Add(Tag.Integer, "notify-lease-duration", 0);

		using CloudReply reply = await this.SendAsync(request, cancellationToken).ConfigureAwait(false);

		return reply.SubscriptionAttributes.Select(set => set.GetInteger("notify-subscription-id")).FirstOrDefault(id => id is not null)
			?? throw new CloudException(CloudFailure.Unreachable, ExceptionMessages.FormatServerUnreadable(this.services.Connection.GetAddress(this.name).Host));
	}

	/// <summary>
	/// Asks not to be told of jobs any more, as it stops. Without an answer soon, the cloud end finds out by itself.
	/// </summary>
	/// <param name="subscription">The subscription.</param>
	/// <returns>A task that completes once asked.</returns>
	private async Task UnsubscribeAsync(int subscription)
	{
		CloudRequest request = new CloudRequest(IppOperation.CancelSubscription) { AnswerWithin = this.services.Timings.Leave };
		request.OperationAttributes.Add(Tag.Integer, "notify-subscription-id", subscription);

		try
		{
			using CloudReply reply = await this.SendAsync(request, CancellationToken.None).ConfigureAwait(false);
		}
		catch (CloudException exception)
		{
			CloudPrintProxyLog.RequestRefused(this.services.Logger, this.name, exception.Message);
		}
	}

	/// <summary>
	/// Reads the printer and tells the cloud end of it, if anything has changed.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once told.</returns>
	private async Task DescribeAsync(CancellationToken cancellationToken)
	{
		PrinterStatus? current = await this.ReadPrinterAsync(cancellationToken).ConfigureAwait(false);
		IppAttributeSet state = PrinterAttributeWriter.DescribeStatus(current, ExceptionMessages.PrinterNotReachable);
		IppAttributeSet set = this.printer is { } found && this.capabilities is { } known
			? PrinterAttributeWriter.Describe(found, known, this.name, this.deviceId)
			: new IppAttributeSet().Add(Tag.Uri, "printer-uuid", this.deviceId);

		foreach (string attribute in state.Names)
		{
			set.Copy(state, attribute);
		}

		byte[] bytes = await IppRawProtocol.ToBytesAsync(set).ConfigureAwait(false);

		if (bytes.AsSpan().SequenceEqual(this.told))
		{
			return;
		}

		// What it doesn't have any more is removed, but only once it is known what it has
		IReadOnlyList<string> before = await this.services.Folder.ReadToldAsync(this.name, cancellationToken).ConfigureAwait(false);
		string[] removed = this.capabilities is null ? [] : before.Where(attribute => attribute.Length > 0 && !set.Has(attribute)).ToArray();
		string[] everything = before.Union(set.Names, StringComparer.Ordinal).ToArray();

		// Kept before it is said, so one is never there unknown
		if (everything.Length > before.Count)
		{
			await this.services.Folder.WriteToldAsync(this.name, everything, cancellationToken).ConfigureAwait(false);
		}

		CloudRequest request = new CloudRequest(IppOperation.UpdateOutputDeviceAttributes) { PrinterAttributes = set, RemovedPrinterAttributes = removed };

		using (await this.SendAsync(request, cancellationToken).ConfigureAwait(false))
		{
			this.told = bytes;
		}

		if (removed.Length > 0)
		{
			await this.services.Folder.WriteToldAsync(this.name, set.Names, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Reads how the printer is, and what it can do if that isn't known or was read long ago.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>Its status, or <see langword="null"/> if it can't be read.</returns>
	[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A print system of the application's own can throw anything, and the printer is then shared as offline.")]
	private async Task<PrinterStatus?> ReadPrinterAsync(CancellationToken cancellationToken)
	{
		try
		{
			// Looked up again after it couldn't be read, as one known by its name may have another address by now
			if (this.printer is null || this.isPrinterAway)
			{
				this.printer = await this.services.Catalog.GetPrinterAsync(this.printerId, cancellationToken).ConfigureAwait(false);
			}

			PrinterStatus current = await this.printer.GetStatusAsync(cancellationToken).ConfigureAwait(false);

			if (this.capabilities is null || Stopwatch.GetElapsedTime(this.describedAt) > this.services.Timings.DescribeInterval)
			{
				this.capabilities = this.LeaveOutRaw(await this.printer.GetCapabilitiesAsync(cancellationToken).ConfigureAwait(false));
				this.describedAt = Stopwatch.GetTimestamp();

				// Jobs aren't collected before it is known what they can ask
				this.collect.Set();
			}

			if (this.isPrinterAway)
			{
				// It is back, so jobs needn't wait for their next attempt
				this.isPrinterAway = false;
				CloudPrintProxyLog.PrinterBack(this.services.Logger, this.name);
				await this.services.Outbox.RetryNowAsync(this.printerId, cancellationToken).ConfigureAwait(false);
			}

			// One that only takes raw documents can't print any for the cloud, and whoever tries should see why
			return this.capabilities.DocumentFormats.Count > 0 || this.isRawTaken
				? current
				: current with { State = PrinterState.Stopped, StateMessage = ExceptionMessages.RawNotTaken };
		}
		catch (Exception exception) when (this.isPrinterAway && !cancellationToken.IsCancellationRequested)
		{
			// Said once already, and it is asked again every half minute
			CloudPrintProxyLog.PrinterNotAnswering(this.services.Logger, this.name, exception.Message);
		}
		catch (PrintException exception)
		{
			CloudPrintProxyLog.PrinterAway(this.services.Logger, this.name, exception.Message);
		}
		catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
		{
			CloudPrintProxyLog.PrinterNotReadable(this.services.Logger, this.name, exception);
		}

		this.isPrinterAway = true;

		return null;
	}

	/// <summary>
	/// Leaves raw documents out of what the printer takes, unless the office lets the cloud send them.
	/// </summary>
	/// <param name="found">What the printer can do.</param>
	/// <returns>What it can do for the cloud.</returns>
	private PrinterCapabilities LeaveOutRaw(PrinterCapabilities found)
	{
		bool isRawQueue = this.printer?.Info.MakeAndModel == PrinterSession.RawQueue;

		if (this.isRawTaken || (!isRawQueue && !found.DocumentFormats.Contains(DocumentFormat.Raw)))
		{
			return found;
		}

		if (isRawQueue || found.DocumentFormats.All(format => format == DocumentFormat.Raw))
		{
			CloudPrintProxyLog.OnlyRaw(this.services.Logger, this.name);
		}

		// Whatever it is called, the printer gets it unread, so commands could be sent as text
		if (isRawQueue)
		{
			return found with { DocumentFormats = [] };
		}

		return found with { DocumentFormats = found.DocumentFormats.Where(format => format != DocumentFormat.Raw).ToList() };
	}

	/// <summary>
	/// Keeps what the cloud end knows of the printer up to date.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that ends only by failing, or by being stopped.</returns>
	private async Task KeepDescribedAsync(CancellationToken cancellationToken)
	{
		while (true)
		{
			await Task.Delay(this.services.Timings.PrinterInterval, cancellationToken).ConfigureAwait(false);
			await this.DescribeAsync(cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Goes on with the jobs collected before the proxy was last stopped.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once they are followed.</returns>
	private async Task ResumeAsync(CancellationToken cancellationToken)
	{
		foreach (OutboxJob job in await this.services.Outbox.GetJobsAsync(cancellationToken).ConfigureAwait(false))
		{
			OutboxJobStatus current = await job.GetStatusAsync(cancellationToken).ConfigureAwait(false);

			// Whether the cloud end knows how a finished one ended is asked when connecting
			if (!current.IsFinished && JobReference.ReadId(this.printerUri, job.Reference) is int id)
			{
				this.Follow(id, job);
			}
		}
	}

	/// <summary>
	/// Agrees with the cloud end which jobs are here. It gives up on those it thinks are here that aren't, and those
	/// here that it has cancelled or doesn't know are cancelled.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once agreed.</returns>
	private async Task ReconcileAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<IppAttributeSet> listed = await this.GetJobsAsync("not-completed", cancellationToken).ConfigureAwait(false);
		IReadOnlyList<OutboxJob> kept = await this.services.Outbox.GetJobsAsync(cancellationToken).ConfigureAwait(false);

		foreach (IppAttributeSet job in listed.Where(job => job.GetText("output-device-uuid-assigned") == this.deviceId))
		{
			string reference = JobReference.Create(this.printerUri, job);

			if (job.GetInteger("job-id") is int id && !this.followers.ContainsKey(id) && kept.FirstOrDefault(candidate => candidate.Reference == reference) is { } finished)
			{
				this.Follow(id, finished);
			}
		}

		// How jobs ended comes first, as the list of those here has no word for an end that isn't known
		await this.DeliverReportsAsync(isEverything: true, cancellationToken).ConfigureAwait(false);

		CloudRequest request = new CloudRequest(IppOperation.UpdateActiveJobs);
		List<int> ids = [];

		foreach (JobFollower follower in this.followers.Values.OrderBy(follower => follower.Id))
		{
			ids.Add(follower.Id);
			request.OperationAttributes.Add(Tag.Integer, "job-ids", follower.Id).Add(Tag.Enum, "output-device-job-states", follower.Report.IppState);
		}

		CollectedJob? half = await this.ReadCollectingAsync(cancellationToken).ConfigureAwait(false);

		if (half is not null && !ids.Contains(half.Id))
		{
			request.OperationAttributes.Add(Tag.Integer, "job-ids", half.Id).Add(Tag.Enum, "output-device-job-states", 5);
		}

		try
		{
			using CloudReply reply = await this.SendAsync(request, cancellationToken).ConfigureAwait(false);

			IEnumerable<int> ended = reply.OperationAttributes.GetIntegers("job-ids")
				.Zip(reply.OperationAttributes.GetIntegers("output-device-job-states"))
				.Where(pair => pair.Second >= 7)
				.Select(pair => pair.First);

			foreach (int id in ended.Concat(reply.UnsupportedAttributes.SelectMany(set => set.GetIntegers("job-ids"))).ToList())
			{
				if (half?.Id == id)
				{
					this.services.Folder.DeleteCollecting(this.name);
				}

				await this.CancelJobAsync(id, cancellationToken).ConfigureAwait(false);
			}
		}
		catch (CloudException exception) when (exception.Failure == CloudFailure.Answered)
		{
			// Some don't take an empty list
			CloudPrintProxyLog.RequestRefused(this.services.Logger, this.name, exception.Message);
		}

		this.collect.Set();
	}

	/// <summary>
	/// Gets the cloud end's jobs for the printer.
	/// </summary>
	/// <param name="which">Which, as IPP's <c>which-jobs</c>.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>Each job's number, times, state and device, the oldest first.</returns>
	private async Task<IReadOnlyList<IppAttributeSet>> GetJobsAsync(string which, CancellationToken cancellationToken)
	{
		CloudRequest request = new CloudRequest(IppOperation.GetJobs);
		request.OperationAttributes.Add(Tag.Keyword, "which-jobs", which);

		foreach (string attribute in JobReference.Attributes.Append("job-state").Append("output-device-uuid-assigned"))
		{
			request.OperationAttributes.Add(Tag.Keyword, "requested-attributes", attribute);
		}

		try
		{
			using CloudReply reply = await this.SendAsync(request, cancellationToken).ConfigureAwait(false);

			return reply.JobAttributes.Where(job => job.GetInteger("job-id") is > 0).OrderBy(job => job.GetInteger("job-id")).ToList();
		}
		catch (CloudException exception) when (exception.Status == IppStatusCode.ClientErrorNotFound)
		{
			// How some say that there are none
			return [];
		}
	}

	/// <summary>
	/// Waits for the cloud end to say that there are jobs, or that one is cancelled.
	/// </summary>
	/// <param name="subscription">The subscription.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that ends only by failing, or by being stopped.</returns>
	private async Task ListenAsync(int subscription, CancellationToken cancellationToken)
	{
		int next = 1;  // The first event not yet seen

		while (true)
		{
			CloudRequest request = new CloudRequest(IppOperation.GetNotifications) { AnswerWithin = this.services.Timings.WaitForEvents };
			request.OperationAttributes
				.Add(Tag.Integer, "notify-subscription-ids", subscription)
				.Add(Tag.Integer, "notify-sequence-numbers", next)
				.Add("notify-wait", true);

			long asked = Stopwatch.GetTimestamp();
			bool isAnyNew = false;
			using CloudReply? reply = await this.WaitForEventsAsync(request, cancellationToken).ConfigureAwait(false);

			foreach (IppAttributeSet happened in reply?.EventAttributes ?? [])
			{
				if (happened.GetInteger("notify-sequence-number") is int number && number >= next && number < int.MaxValue)
				{
					next = number + 1;
					isAnyNew = true;
				}

				if (happened.GetText("notify-subscribed-event") == "job-fetchable")
				{
					this.collect.Set();
				}
				else if (happened.GetInteger("job-state") >= 7 && (happened.GetInteger("notify-job-id") ?? happened.GetInteger("job-id")) is int id)
				{
					await this.CancelJobAsync(id, cancellationToken).ConfigureAwait(false);
				}
			}

			// Also after events told before, or a cloud end that repeats itself would be asked without end
			if (!isAnyNew)
			{
				// It says how long to wait before asking again, less the time it waited itself; never at once, whatever it says
				TimeSpan pause = TimeSpan.FromSeconds(Math.Clamp(reply?.OperationAttributes.GetInteger("notify-get-interval") ?? 0, 0, 300)) - Stopwatch.GetElapsedTime(asked);
				TimeSpan least = Stopwatch.GetElapsedTime(asked) < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : TimeSpan.Zero;
				await Task.Delay(pause > least ? pause : least, cancellationToken).ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// Asks for events, which the cloud end answers once there are some or it has waited long enough.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The answer, or <see langword="null"/> if a reverse proxy, or this end, gave up waiting for it.</returns>
	private async Task<CloudReply?> WaitForEventsAsync(CloudRequest request, CancellationToken cancellationToken)
	{
		try
		{
			return await this.SendAsync(request, cancellationToken).ConfigureAwait(false);
		}
		catch (CloudException exception) when (exception.Failure == CloudFailure.Late)
		{
			return null;
		}
	}

	/// <summary>
	/// Cancels a job here, if it is here.
	/// </summary>
	/// <param name="id">The job.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is asked for.</returns>
	private async Task CancelJobAsync(int id, CancellationToken cancellationToken)
	{
		CancellationTokenSource? stopped = null;

		lock (this.gate)
		{
			if (this.collectingId == id)
			{
				stopped = this.collecting;
			}
		}

		if (stopped is not null)
		{
			try
			{
				await stopped.CancelAsync().ConfigureAwait(false);
			}
			catch (ObjectDisposedException)
			{
				// It was collected in the meantime
			}
		}

		if (this.followers.TryGetValue(id, out JobFollower? follower))
		{
			await follower.CancelAsync(cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Collects jobs as they come, one at a time and in order, while there is room for them.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that ends only by failing, or by being stopped.</returns>
	private async Task CollectAsync(CancellationToken cancellationToken)
	{
		while (true)
		{
			bool isAnyCollected = false;

			if (this.CanCollect())
			{
				// One left halfway goes first, as it came first
				if (await this.ReadCollectingAsync(cancellationToken).ConfigureAwait(false) is { } half)
				{
					await this.CollectDocumentAsync(half, cancellationToken).ConfigureAwait(false);
				}

				List<(int Id, string Reference)> waiting = (await this.GetJobsAsync("fetchable", cancellationToken).ConfigureAwait(false))
					.Select(job => (job.GetInteger("job-id") ?? 0, JobReference.Create(this.printerUri, job)))
					.ToList();

				foreach (string gone in this.failed.Keys.Except(waiting.Select(job => job.Reference), StringComparer.Ordinal).ToList())
				{
					this.failed.Remove(gone);
				}

				foreach ((int id, string reference) in waiting.Where(job => !this.IsSetAside(job.Reference)))
				{
					if (!this.CanCollect())
					{
						break;
					}

					if (await this.TakeJobAsync(id, reference, cancellationToken).ConfigureAwait(false) is { } taken)
					{
						await this.CollectDocumentAsync(taken, cancellationToken).ConfigureAwait(false);
						isAnyCollected = true;
					}
				}
			}

			if (!isAnyCollected || !this.CanCollect())
			{
				await this.collect.WaitAsync(this.services.Timings.CollectAnyway, cancellationToken).ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// Tells whether another job can be collected: it is known what the printer can do, and not too many wait for it.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanCollect()
	{
		return this.capabilities is not null && this.followers.Values.Count(follower => follower.IsWaiting) < PrinterSession.MaxWaitingJobs;
	}

	/// <summary>
	/// Tells whether a job has failed to be collected so often that others go first for now.
	/// </summary>
	/// <param name="reference">What it is known by in the outbox.</param>
	/// <returns>Whether it has.</returns>
	private bool IsSetAside(string reference)
	{
		return this.failed.TryGetValue(reference, out FailedCollection known)
			&& known.Failures >= PrinterSession.MaxFetchFailures
			&& Stopwatch.GetElapsedTime(known.At) < this.services.Timings.SetAsideFor;
	}

	/// <summary>
	/// Notes that a job, or its document, couldn't be collected.
	/// </summary>
	/// <param name="reference">What it is known by in the outbox.</param>
	/// <returns>How often that has been.</returns>
	private int CountFailure(string reference)
	{
		int failures = this.failed.GetValueOrDefault(reference).Failures + 1;
		this.failed[reference] = new FailedCollection(failures, Stopwatch.GetTimestamp());

		return failures;
	}

	/// <summary>
	/// Collects a job, but not yet its document. If the cloud end fails, the connection is made again, as that is mostly
	/// why; a job for which it fails each time is then set aside, or no job after it would ever print.
	/// </summary>
	/// <param name="id">The job.</param>
	/// <param name="reference">What it is known by in the outbox.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The job, or <see langword="null"/> if it was refused or is gone.</returns>
	/// <exception cref="CloudException">The cloud end failed.</exception>
	private async Task<CollectedJob?> TakeJobAsync(int id, string reference, CancellationToken cancellationToken)
	{
		try
		{
			CollectedJob? taken = await this.FetchJobAsync(id, reference, cancellationToken).ConfigureAwait(false);
			this.failed.Remove(reference);

			return taken;
		}
		catch (CloudException exception) when (exception.Failure is CloudFailure.Unreachable or CloudFailure.Late)
		{
			int failures = this.CountFailure(reference);

			if (failures == PrinterSession.MaxFetchFailures)
			{
				CloudPrintProxyLog.JobSetAside(this.services.Logger, id, this.name, failures, exception.Message);
			}

			throw;
		}
	}

	/// <summary>
	/// Fetches a job, and takes it on if it can be printed.
	/// </summary>
	/// <param name="id">The job.</param>
	/// <param name="reference">What it is known by in the outbox.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The job, or <see langword="null"/> if it was refused or is gone.</returns>
	private async Task<CollectedJob?> FetchJobAsync(int id, string reference, CancellationToken cancellationToken)
	{
		IppAttributeSet attributes;

		try
		{
			using CloudReply reply = await this.SendAsync(PrinterSession.About(IppOperation.FetchJob, id), cancellationToken).ConfigureAwait(false);
			attributes = reply.JobAttributes.Count > 0 ? reply.JobAttributes[0] : new IppAttributeSet();
		}
		catch (CloudException exception) when (exception.Failure == CloudFailure.Answered)
		{
			// Cancelled in the meantime
			CloudPrintProxyLog.RequestRefused(this.services.Logger, this.name, exception.Message);

			return null;
		}

		CollectedJob job = new CollectedJob(id, reference, attributes);
		string? refusal = null;

		try
		{
			JobTicketReader.Read(attributes, this.capabilities);

			// A cloud end put back from a backup can offer a job that was printed since
			if (await this.FindKeptAsync(reference, cancellationToken).ConfigureAwait(false) is not null)
			{
				refusal = ExceptionMessages.JobCollectedBefore;
			}
		}
		catch (DocumentRefusedException exception)
		{
			refusal = exception.Message;
		}

		CloudRequest acknowledgement = PrinterSession.About(IppOperation.AcknowledgeJob, id);

		if (refusal is not null)
		{
			CloudPrintProxyLog.JobRefused(this.services.Logger, id, this.name, refusal);
			acknowledgement.OperationAttributes.Add(Tag.Enum, "fetch-status-code", PrinterSession.BadSettings).Add(Tag.TextWithoutLanguage, "fetch-status-message", refusal);

			await this.TrySendAsync(acknowledgement, cancellationToken).ConfigureAwait(false);

			return null;
		}

		if (!await this.TrySendAsync(acknowledgement, cancellationToken).ConfigureAwait(false))
		{
			return null;
		}

		IppAttributeSet collected = attributes.Where(name => name != PrinterSession.KeptReference).Add(Tag.TextWithoutLanguage, PrinterSession.KeptReference, reference);
		await this.KeepTryingDiskAsync(id, () => this.services.Folder.WriteCollectingAsync(this.name, collected, cancellationToken), cancellationToken).ConfigureAwait(false);

		return job;
	}

	/// <summary>
	/// Collects a job's document into the outbox. The file that says it is being collected stays until it is there, or
	/// the job has ended.
	/// </summary>
	/// <param name="job">The job, which this device has.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is collected, refused or cancelled.</returns>
	private async Task CollectDocumentAsync(CollectedJob job, CancellationToken cancellationToken)
	{
		using CancellationTokenSource stopped = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

		lock (this.gate)
		{
			this.collectingId = job.Id;
			this.collecting = stopped;
		}

		OutboxJob? kept = null;
		JobReport? ended = null;

		try
		{
			// There already, if it was stopped just after
			kept = await this.FindKeptAsync(job.Reference, cancellationToken).ConfigureAwait(false);

			await this.KeepTryingDiskAsync(job.Id, async () => kept ??= await this.StoreDocumentAsync(job, stopped.Token).ConfigureAwait(false), stopped.Token).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			ended = new JobReport { State = PrintJobState.Canceled, IsFinal = true };
		}
		catch (CloudException exception) when (exception.Failure == CloudFailure.Answered)
		{
			// Cancelled in the meantime, or gone
			CloudPrintProxyLog.RequestRefused(this.services.Logger, this.name, exception.Message);
			ended = new JobReport { State = PrintJobState.Canceled, IsFinal = true };
		}
		catch (CloudException exception) when (exception.Failure is CloudFailure.Unreachable or CloudFailure.Late)
		{
			int failures = this.CountFailure(job.Reference);

			// Begun again once connected again, but not without end: no other job is collected until it is here
			if (failures < PrinterSession.MaxDocumentFailures)
			{
				throw;
			}

			CloudPrintProxyLog.DocumentGivenUp(this.services.Logger, job.Id, this.name, failures, exception.Message);
			ended = new JobReport { State = PrintJobState.Aborted, IsFinal = true, Message = ExceptionMessages.DocumentNotCollected };
		}
		catch (DocumentRefusedException exception)
		{
			CloudPrintProxyLog.JobRefused(this.services.Logger, job.Id, this.name, exception.Message);
			CloudRequest refusal = PrinterSession.About(IppOperation.AcknowledgeDocument, job.Id);

			refusal.OperationAttributes
				.Add(Tag.Integer, "document-number", 1)
				.Add(Tag.Enum, "fetch-status-code", PrinterSession.BadDocument)
				.Add(Tag.TextWithoutLanguage, "fetch-status-message", exception.Message);

			await this.TrySendAsync(refusal, cancellationToken).ConfigureAwait(false);
			ended = new JobReport { State = PrintJobState.Aborted, IsFinal = true, Message = exception.Message };
		}
		finally
		{
			lock (this.gate)
			{
				this.collectingId = 0;
				this.collecting = null;
			}
		}

		if (ended is not null)
		{
			await this.TellAsync(job.Id, ended, cancellationToken).ConfigureAwait(false);
			this.services.Folder.DeleteCollecting(this.name);

			return;
		}

		if (kept is not null)
		{
			this.Follow(job.Id, kept);
		}

		this.services.Folder.DeleteCollecting(this.name);

		// Cancelled as the last of it came in
		if (stopped.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
		{
			await this.CancelJobAsync(job.Id, cancellationToken).ConfigureAwait(false);
		}

		CloudRequest acknowledgement = PrinterSession.About(IppOperation.AcknowledgeDocument, job.Id);
		acknowledgement.OperationAttributes.Add(Tag.Integer, "document-number", 1);
		await this.TrySendAsync(acknowledgement, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Fetches a job's document into the outbox.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The job in the outbox, on disk.</returns>
	/// <exception cref="DocumentRefusedException">It can't be printed.</exception>
	/// <exception cref="CloudException">It couldn't be fetched.</exception>
	private async Task<OutboxJob> StoreDocumentAsync(CollectedJob job, CancellationToken cancellationToken)
	{
		PrintOptions options = JobTicketReader.Read(job.Attributes, this.capabilities);
		CloudRequest request = PrinterSession.About(IppOperation.FetchDocument, job.Id);
		request.OperationAttributes.Add(Tag.Integer, "document-number", 1).Add(Tag.Keyword, "compression-accepted", "none");

		foreach (DocumentFormat format in this.capabilities?.DocumentFormats ?? [])
		{
			if (DocumentFormats.ToMimeType(format) is { } type)
			{
				request.OperationAttributes.Add(Tag.MimeMediaType, "document-format-accepted", type);
			}
		}

		CloudReply reply;

		try
		{
			reply = await this.SendAsync(request, cancellationToken).ConfigureAwait(false);
		}
		catch (CloudException exception) when (exception.Status is IppStatusCode.ClientErrorDocumentFormatNotSupported or IppStatusCode.ClientErrorNotFetchable)
		{
			throw new DocumentRefusedException(ExceptionMessages.DocumentFormatNotTaken, exception);
		}

		using (reply)
		{
			IppAttributeSet document = reply.DocumentAttributes.Count > 0 ? reply.DocumentAttributes[0] : new IppAttributeSet();
			string? type = document.GetText("document-format") ?? reply.OperationAttributes.GetText("document-format") ?? job.Attributes.GetText("document-format");

			if ((reply.OperationAttributes.GetText("compression") ?? document.GetText("compression")) is not (null or "none")
				|| DocumentFormats.FromMimeType(type) is not { } format)
			{
				throw new DocumentRefusedException(ExceptionMessages.DocumentFormatNotTaken);
			}

			// Asked for above, but a cloud end that was taken over can send anything
			if (this.capabilities?.DocumentFormats.Contains(format) != true)
			{
				throw new DocumentRefusedException(!this.isRawTaken && (format == DocumentFormat.Raw || this.capabilities is { DocumentFormats.Count: 0 }) ? ExceptionMessages.RawNotTaken : ExceptionMessages.DocumentFormatNotTaken);
			}

			using CheckedDocumentStream? checkedDocument = this.isRawTaken ? null : new CheckedDocumentStream(reply.Document, format);
			PrintContent content = DocumentFormats.ToContent(format, checkedDocument ?? reply.Document);

			try
			{
				OutboxJob kept = await this.services.Outbox.EnqueueAsync(this.printerId, content, options, job.Reference, cancellationToken).ConfigureAwait(false);
				CloudPrintProxyLog.JobCollected(this.services.Logger, job.Id, this.name, ((DocumentStream)reply.Document).Taken);

				return kept;
			}
			catch (Exception exception) when (exception is NotSupportedException or ArgumentException)
			{
				// A document or setting the outbox doesn't keep
				throw new DocumentRefusedException(exception.Message, exception);
			}
		}
	}

	/// <summary>
	/// Does something with the disk, again and again while the disk fails, as when it is full.
	/// </summary>
	/// <param name="id">The job it is for.</param>
	/// <param name="action">What to do.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is done.</returns>
	private async Task KeepTryingDiskAsync(int id, Func<Task> action, CancellationToken cancellationToken)
	{
		while (true)
		{
			try
			{
				await action().ConfigureAwait(false);

				return;
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				CloudPrintProxyLog.JobNotStored(this.services.Logger, id, this.name, exception);
			}

			await Task.Delay(this.services.Timings.DiskRetry, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Finds a job in the outbox by what it is known by.
	/// </summary>
	/// <param name="reference">What it is known by.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The job, or <see langword="null"/>.</returns>
	private async Task<OutboxJob?> FindKeptAsync(string reference, CancellationToken cancellationToken)
	{
		return (await this.services.Outbox.GetJobsAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(job => job.Reference == reference);
	}

	/// <summary>
	/// Gets the job that was being collected when the connection was lost or the proxy stopped.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The job, or <see langword="null"/>.</returns>
	private async Task<CollectedJob?> ReadCollectingAsync(CancellationToken cancellationToken)
	{
		if (await this.services.Folder.ReadCollectingAsync(this.name, cancellationToken).ConfigureAwait(false) is not { } kept)
		{
			return null;
		}

		string? reference = kept.GetText(PrinterSession.KeptReference);

		// Of another cloud end, which this folder was used with before
		if (JobReference.ReadId(this.printerUri, reference) is not int id)
		{
			this.services.Folder.DeleteCollecting(this.name);

			return null;
		}

		return new CollectedJob(id, reference!, kept.Where(name => name != PrinterSession.KeptReference));
	}

	/// <summary>
	/// Follows a job in the outbox.
	/// </summary>
	/// <param name="id">The job's number in the cloud.</param>
	/// <param name="job">The job.</param>
	private void Follow(int id, OutboxJob job)
	{
		// Of a cloud end that has begun again, and has forgotten the one it gave the number before
		if (this.followers.TryGetValue(id, out JobFollower? earlier) && earlier.Reference != job.Reference)
		{
			this.followers.TryRemove(id, out _);
		}

		JobFollower follower = new JobFollower(id, this.name, job, this.services, this.OnJobChanged);

		if (this.followers.TryAdd(id, follower))
		{
			this.following[follower] = follower.RunAsync(this.running);
		}
	}

	/// <summary>
	/// Has the change told, and jobs collected if there is room for more.
	/// </summary>
	private void OnJobChanged()
	{
		this.deliver.Set();
		this.collect.Set();
	}

	/// <summary>
	/// Tells the cloud end how jobs stand as that changes.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that ends only by failing, or by being stopped.</returns>
	private async Task DeliverAsync(CancellationToken cancellationToken)
	{
		while (true)
		{
			await this.DeliverReportsAsync(isEverything: false, cancellationToken).ConfigureAwait(false);
			await this.deliver.WaitAsync(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Tells the cloud end how jobs stand, and lets go of those that have ended.
	/// </summary>
	/// <param name="isEverything">Whether to tell again what was told before.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once told.</returns>
	private async Task DeliverReportsAsync(bool isEverything, CancellationToken cancellationToken)
	{
		foreach (JobFollower follower in this.followers.Values.OrderBy(follower => follower.Id))
		{
			JobReport report = follower.Report;

			if (!isEverything && ReferenceEquals(report, follower.Told))
			{
				continue;
			}

			// One it refuses is of a job that it has ended itself
			await this.TellAsync(follower.Id, report, cancellationToken).ConfigureAwait(false);
			follower.Told = report;

			if (report.IsFinal)
			{
				CloudPrintProxyLog.JobEnded(this.services.Logger, follower.Id, this.name, report.State);
				await follower.ForgetAsync(cancellationToken).ConfigureAwait(false);
				this.followers.TryRemove(follower.Id, out _);

				if (this.following.TryRemove(follower, out Task? ended))
				{
					await ended.ConfigureAwait(false);
				}

				follower.Dispose();
			}
		}
	}

	/// <summary>
	/// Tells the cloud end how a job stands.
	/// </summary>
	/// <param name="id">The job.</param>
	/// <param name="report">How it stands.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once told, or refused.</returns>
	private async Task TellAsync(int id, JobReport report, CancellationToken cancellationToken)
	{
		CloudRequest request = PrinterSession.About(IppOperation.UpdateJobStatus, id);
		report.AddTo(request.JobAttributes);
		await this.TrySendAsync(request, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Makes a request about a job.
	/// </summary>
	/// <param name="operation">The operation.</param>
	/// <param name="id">The job.</param>
	/// <returns>The request.</returns>
	private static CloudRequest About(IppOperation operation, int id)
	{
		CloudRequest request = new CloudRequest(operation);
		request.OperationAttributes.Add(Tag.Integer, "job-id", id);

		return request;
	}

	/// <summary>
	/// Says that the printer isn't connected, once for each reason.
	/// </summary>
	/// <param name="state">How it stands.</param>
	/// <param name="exception">Why.</param>
	private void SetDisconnected(SharedPrinterState state, CloudException exception)
	{
		if (this.status.State != state || this.status.Message != exception.Message)
		{
			CloudPrintProxyLog.NotConnected(this.services.Logger, this.name, exception.Message, exception.InnerException);
		}

		this.status = this.status with { State = state, Message = exception.Message };
	}

	/// <summary>
	/// How a job failed to be collected.
	/// </summary>
	/// <param name="Failures">How often.</param>
	/// <param name="At">When it last did.</param>
	private readonly record struct FailedCollection(int Failures, long At);
}
