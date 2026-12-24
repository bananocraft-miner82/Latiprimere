using System.Globalization;
using Latiprimere.Ipp.Mapping;
using Latiprimere.Ipp.Resources;
using SharpIpp.Models.Requests;
using SharpIpp.Models.Responses;
using SharpIpp.Protocol.Models;

namespace Latiprimere.Ipp;

/// <summary>
/// A job submitted to an IPP printer or CUPS queue.
/// </summary>
internal sealed class IppPrintJob : IPrintJob
{
	private readonly IppPrintContext context; // Client and settings shared with the print system
	private readonly Uri printerUri;          // URI of the printer the job was sent to
	private readonly int jobNumber;           // The IPP job-id
	private readonly string idPrefix;         // Put before the job-id in Id, to tell it from other jobs' IDs
	private readonly IReadOnlyCollection<IppOperation>? supportedOperations; // The printer's operations, if known
	private int cancelMark;                   // Non-zero once CancelAsync cancelled the job: which cancel did
	private int lastCancelMark;               // The mark the latest cancel took
	private KeptRead kept = new KeptRead(null, 0); // The status read, whose counts a forgotten job keeps if it was final (ADR 0084)

	/// <summary>
	/// Initialises a new instance of the <see cref="IppPrintJob"/> class.
	/// </summary>
	/// <param name="context">The client and settings shared with the print system.</param>
	/// <param name="printerUri">The URI of the printer the job was sent to.</param>
	/// <param name="printerId">The Latiprimere identifier of that printer.</param>
	/// <param name="jobNumber">The IPP <c>job-id</c>.</param>
	/// <param name="idPrefix">Put before the <c>job-id</c> in <see cref="Id"/>, or empty.</param>
	/// <param name="supportedOperations">The operations the printer lists, so one it lacks is refused before anything
	/// is sent; or <see langword="null"/> when not known, to send it and see.</param>
	public IppPrintJob
	(
		IppPrintContext                    context,
		Uri                                printerUri,
		string                             printerId,
		int                                jobNumber,
		string                             idPrefix = "",
		IReadOnlyCollection<IppOperation>? supportedOperations = null
	)
	{
		this.context = context;
		this.printerUri = printerUri;
		this.PrinterId = printerId;
		this.jobNumber = jobNumber;
		this.idPrefix = idPrefix;
		this.supportedOperations = supportedOperations;
	}

	/// <inheritdoc/>
	public string Id
	{
		get
		{
			return this.idPrefix + this.jobNumber.ToString(CultureInfo.InvariantCulture);
		}
	}

	/// <inheritdoc/>
	public string PrinterId { get; }

	/// <summary>
	/// Gets a value indicating whether <see cref="CancelAsync"/> cancelled the job, and no restart has printed it again
	/// since.
	/// </summary>
	private bool IsCancelRequested
	{
		get
		{
			return Volatile.Read(ref this.cancelMark) != 0;
		}
	}

	/// <inheritdoc/>
	public async Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		// Ask only for the attributes a status needs
		GetJobAttributesRequest request = new GetJobAttributesRequest
		{
			OperationAttributes = new GetJobAttributesOperationAttributes
			{
				PrinterUri          = new IppValue<Uri>(this.printerUri),
				JobId               = new IppValue<int>(this.jobNumber),
				RequestingUserName  = new StringWithLanguage(this.context.RequestingUserName),
				RequestedAttributes = new IppValue<string[]>(IppRequestedAttributes.JobStatusAttributes)
			}
		};

		GetJobAttributesResponse response;
		int run = Volatile.Read(ref this.kept).Run; // A restart while this is answered makes the answer the run before's

		try
		{
			response = await this.context.Client
				.GetJobAttributesAsync(request, cancellationToken)
				.ConfigureAwait(false);
		}
		catch (PrintException exception) when (exception.NativeErrorCode == (int)IppStatusCode.ClientErrorNotFound)
		{
			return await this.CreateNoLongerListedStatusAsync(cancellationToken).ConfigureAwait(false);
		}

		try
		{
			PrintJobStatus status = IppJobStatusMapper.ToPrintJobStatus
			(
				response.JobAttributes,
				this.Id,
				this.context.TimeProvider.GetUtcNow()
			);

			this.KeepRead(status, run);

			return status;
		}
		catch (Exception exception) when (IppResponseErrors.IsUnreadableData(exception))
		{
			throw IppResponseErrors.CreateUnreadable(this.printerUri, exception);
		}
	}

	/// <inheritdoc/>
	public async Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		CancelJobRequest request = new CancelJobRequest
		{
			OperationAttributes = new CancelJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(this.printerUri),
				JobId              = new IppValue<int>(this.jobNumber),
				RequestingUserName = new StringWithLanguage(this.context.RequestingUserName)
			}
		};

		try
		{
			await this.context.Client.CancelJobAsync(request, cancellationToken).ConfigureAwait(false);
			Interlocked.Exchange(ref this.cancelMark, Interlocked.Increment(ref this.lastCancelMark));

			return true;
		}
		catch (PrintException exception)
			when (exception.NativeErrorCode is (int)IppStatusCode.ClientErrorNotPossible or (int)IppStatusCode.ClientErrorNotFound)
		{
			// IPP reports client-error-not-possible for jobs that have already finished, and printers with little
			// job history answer not-found for jobs they have already forgotten
			return false;
		}
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Sent as Hold-Job, after reading the job's state: a job that is printing gives <see langword="false"/> without it,
	/// as CUPS would hold it and print it again from the start (ADR 0077).
	/// </remarks>
	public async Task<bool> HoldAsync(CancellationToken cancellationToken = default)
	{
		this.ThrowIfNotListed(IppOperation.HoldJob, "Hold-Job");

		// CUPS holds a job that has started printing too: it stops it, and prints it again from the start once it's
		// released, so the pages already out would come out twice. RFC 8011 printers refuse it. Either way, a job that
		// has started isn't held. One that starts between the two requests still is, on CUPS (ADR 0077).
		if (await this.IsPrintingAsync(cancellationToken).ConfigureAwait(false))
		{
			return false;
		}

		HoldJobRequest request = new HoldJobRequest
		{
			OperationAttributes = new HoldJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(this.printerUri),
				JobId              = new IppValue<int>(this.jobNumber),
				RequestingUserName = new StringWithLanguage(this.context.RequestingUserName)
			}
		};

		return await this
			.ControlAsync(IppOperation.HoldJob, "Hold-Job", token => this.context.Client.HoldJobAsync(request, token), cancellationToken)
			.ConfigureAwait(false);
	}

	/// <inheritdoc/>
	/// <remarks>Sent as Release-Job (ADR 0077).</remarks>
	public Task<bool> ReleaseAsync(CancellationToken cancellationToken = default)
	{
		ReleaseJobRequest request = new ReleaseJobRequest
		{
			OperationAttributes = new ReleaseJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(this.printerUri),
				JobId              = new IppValue<int>(this.jobNumber),
				RequestingUserName = new StringWithLanguage(this.context.RequestingUserName)
			}
		};

		return this.ControlAsync(IppOperation.ReleaseJob, "Release-Job", token => this.context.Client.ReleaseJobAsync(request, token), cancellationToken);
	}

	/// <inheritdoc/>
	/// <remarks>Sent as Restart-Job, which RFC 8011 deprecates but CUPS supports (ADR 0077).</remarks>
	public async Task<bool> RestartAsync(CancellationToken cancellationToken = default)
	{
#pragma warning disable CS0618 // Restart-Job is deprecated by RFC 8011, but CUPS supports it (ADR 0077)
		RestartJobRequest request = new RestartJobRequest
		{
			OperationAttributes = new RestartJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(this.printerUri),
				JobId              = new IppValue<int>(this.jobNumber),
				RequestingUserName = new StringWithLanguage(this.context.RequestingUserName)
			}
		};

		// The cancel seen before asking, so one made while the restart is on its way isn't forgotten
		int cancelSeen = Volatile.Read(ref this.cancelMark);

		bool isRestarted = await this
			.ControlAsync(IppOperation.RestartJob, "Restart-Job", token => this.context.Client.RestartJobAsync(request, token), cancellationToken)
			.ConfigureAwait(false);
#pragma warning restore CS0618

		// Printing again, so a job that is then forgotten wasn't cancelled by the cancel before it, and the counts of
		// the run before aren't this run's
		if (isRestarted)
		{
			Interlocked.CompareExchange(ref this.cancelMark, 0, cancelSeen);
			this.StartNewRun();
		}

		return isRestarted;
	}

	/// <inheritdoc/>
	/// <remarks>Sent as Set-Job-Attributes with <c>job-priority</c> (RFC 3380, ADR 0077).</remarks>
	public async Task<bool> SetPriorityAsync(int priority, CancellationToken cancellationToken = default)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(priority, PrintOptions.MinimumPriority);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(priority, PrintOptions.MaximumPriority);

		SetJobAttributesRequest request = new SetJobAttributesRequest
		{
			OperationAttributes = new SetJobAttributesOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(this.printerUri),
				JobId              = new IppValue<int>(this.jobNumber),
				RequestingUserName = new StringWithLanguage(this.context.RequestingUserName)
			},
			JobTemplateAttributes = new JobTemplateAttributes
			{
				JobPriority = new IppValue<int>(priority)
			}
		};

		try
		{
			return await this
				.ControlAsync(IppOperation.SetJobAttributes, "Set-Job-Attributes", token => this.context.Client.SetJobAttributesAsync(request, token), cancellationToken)
				.ConfigureAwait(false);
		}
		catch (PrintException exception)
			when (exception.NativeErrorCode is (int)IppStatusCode.ClientErrorAttributesNotSettable or (int)IppStatusCode.ClientErrorAttributesOrValuesNotSupported)
		{
			// The printer has Set-Job-Attributes, but not for job-priority
			throw new NotSupportedException(ExceptionMessages.FormatJobPriorityNotSettable(IppPrinter.WithoutCredentials(this.printerUri)), exception);
		}
	}

	/// <summary>
	/// Sends an operation on the job: refused before it is sent if the printer doesn't list it, and
	/// <see langword="false"/> when the job's state doesn't allow it, as for Cancel-Job.
	/// </summary>
	/// <param name="operation">The operation.</param>
	/// <param name="operationName">Its name, for the message when it isn't supported.</param>
	/// <param name="send">Sends it.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>Whether the printer did it.</returns>
	/// <exception cref="NotSupportedException">The printer doesn't support the operation.</exception>
	/// <exception cref="PrintException">The printer refused or failed it otherwise.</exception>
	private async Task<bool> ControlAsync(IppOperation operation, string operationName, Func<CancellationToken, Task> send, CancellationToken cancellationToken)
	{
		this.ThrowIfNotListed(operation, operationName);

		try
		{
			await send(cancellationToken).ConfigureAwait(false);

			return true;
		}
		catch (PrintException exception)
			when (exception.NativeErrorCode is (int)IppStatusCode.ClientErrorNotPossible or (int)IppStatusCode.ClientErrorNotFound)
		{
			// Not possible in the job's state, such as holding a job that has started or releasing one that isn't
			// held; or a job the printer has already forgotten
			return false;
		}
		catch (PrintException exception) when (exception.NativeErrorCode == (int)IppStatusCode.ServerErrorOperationNotSupported)
		{
			string message = ExceptionMessages.FormatJobOperationNotSupported(IppPrinter.WithoutCredentials(this.printerUri), operationName);

			throw new NotSupportedException(message, exception);
		}
	}

	/// <summary>
	/// Refuses an operation the printer doesn't list among its operations, when they're known, before anything is sent.
	/// </summary>
	/// <param name="operation">The operation.</param>
	/// <param name="operationName">Its name, for the message.</param>
	/// <exception cref="NotSupportedException">The printer doesn't list it.</exception>
	private void ThrowIfNotListed(IppOperation operation, string operationName)
	{
		if (this.supportedOperations is not null && !this.supportedOperations.Contains(operation))
		{
			throw new NotSupportedException(ExceptionMessages.FormatJobOperationNotSupported(IppPrinter.WithoutCredentials(this.printerUri), operationName));
		}
	}

	/// <summary>
	/// Reads whether the job is printing: processing, or stopped part way through as its printer stopped.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>Whether it is; <see langword="false"/> for a job the printer has forgotten, which the request after
	/// it then reports.</returns>
	/// <exception cref="PrintException">The printer couldn't be asked.</exception>
	private async Task<bool> IsPrintingAsync(CancellationToken cancellationToken)
	{
		GetJobAttributesRequest request = new GetJobAttributesRequest
		{
			OperationAttributes = new GetJobAttributesOperationAttributes
			{
				PrinterUri          = new IppValue<Uri>(this.printerUri),
				JobId               = new IppValue<int>(this.jobNumber),
				RequestingUserName  = new StringWithLanguage(this.context.RequestingUserName),
				RequestedAttributes = new IppValue<string[]>([IppRequestedAttributes.JobState])
			}
		};

		try
		{
			GetJobAttributesResponse response = await this.context.Client
				.GetJobAttributesAsync(request, cancellationToken)
				.ConfigureAwait(false);

			return IppValueReader.ReadValue(response.JobAttributes?.JobState) is JobState.Processing or JobState.ProcessingStopped;
		}
		catch (PrintException exception) when (exception.NativeErrorCode == (int)IppStatusCode.ClientErrorNotFound)
		{
			return false;
		}
	}


	/// <summary>
	/// Keeps a read of the job's status for its counts, unless the job has been restarted since it was asked, or it
	/// would replace one read once the job had finished with one read while it ran: two reads at once may be answered
	/// out of order, and a job doesn't go back from finished except by a restart (S-02 of the ADR 0084 audit).
	/// </summary>
	/// <param name="status">The status read.</param>
	/// <param name="run">The run the read was asked in, from <see cref="KeptRead.Run"/> before it was asked.</param>
	private void KeepRead(PrintJobStatus status, int run)
	{
		KeptRead kept = Volatile.Read(ref this.kept);

		while (kept.Run == run && (status.IsTerminal || kept.Status is not { IsTerminal: true }))
		{
			KeptRead found = Interlocked.CompareExchange(ref this.kept, new KeptRead(status, run), kept);

			if (ReferenceEquals(found, kept))
			{
				return;
			}

			kept = found;
		}
	}

	/// <summary>
	/// Starts a new run once the job is restarted, keeping no read, so neither the run before's counts nor a read asked
	/// in it are this run's.
	/// </summary>
	private void StartNewRun()
	{
		KeptRead kept = Volatile.Read(ref this.kept);

		while (Interlocked.CompareExchange(ref this.kept, new KeptRead(null, kept.Run + 1), kept) is var found && !ReferenceEquals(found, kept))
		{
			kept = found;
		}
	}

	/// <summary>
	/// A read of the job's status kept for its counts, with the run it was asked in.
	/// </summary>
	/// <param name="Status">The status, or <see langword="null"/> where none is kept.</param>
	/// <param name="Run">How many times the job had been restarted when it was asked.</param>
	private sealed record KeptRead(PrintJobStatus? Status, int Run);

	/// <summary>
	/// Creates the status of a job the printer answers not-found for: forgotten, if the printer or queue still
	/// answers, or gone with it, if not.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the check.</param>
	/// <returns>The job status.</returns>
	/// <exception cref="PrintException">The printer or queue couldn't be asked.</exception>
	/// <remarks>
	/// Printers with little job history forget a job soon after it finishes, but CUPS also answers not-found
	/// when the queue itself has been deleted, which cancels its jobs. Asking for the printer tells the two apart.
	/// </remarks>
	private async Task<PrintJobStatus> CreateNoLongerListedStatusAsync(CancellationToken cancellationToken)
	{
		PrinterDescriptionAttributes? printer = await IppPrinterQueries
			.GetAttributesAsync
			(
				this.context,
				this.printerUri,
				[IppRequestedAttributes.PrinterState],
				cancellationToken
			)
			.ConfigureAwait(false);

		DateTimeOffset now = this.context.TimeProvider.GetUtcNow();

		// What it used isn't lost when the printer forgets it: the counts read once it had finished stay (ADR 0084)
		PrintJobStatus status = printer is null
			? IppJobStatusMapper.ToPrinterGoneStatus(this.Id, this.IsCancelRequested, now)
			: IppJobStatusMapper.ToNoLongerListedStatus(this.Id, this.IsCancelRequested, now);

		return IppJobStatusMapper.WithCounts(status, Volatile.Read(ref this.kept).Status);
	}
}
