using SharpIpp.Models.Requests;
using SharpIpp.Models.Responses;
using Latiprimere.Ipp.Mapping;
using SharpIpp.Protocol.Models;
using IppPrinterState = SharpIpp.Protocol.Models.PrinterState;

namespace Latiprimere.Ipp.Testing.Fakes;

/// <summary>
/// An in-memory IPP client that returns configured responses and records the requests it receives.
/// </summary>
internal sealed class FakeIppClient : IIppClient, IDisposable
{
	private readonly List<ValidateJobRequest> validateJobRequests = []; // Validate-Job requests received
	private int attributeListRequestCount; // Raw Get-Printer-Attributes requests made
	private readonly Dictionary<string, IReadOnlyList<IppAttribute>> attributeListsByUri =
		new Dictionary<string, IReadOnlyList<IppAttribute>>(StringComparer.Ordinal); // Raw attributes, by URI
	private readonly Dictionary<string, PrinterDescriptionAttributes> printersByUri =
		new Dictionary<string, PrinterDescriptionAttributes>(); // Printer attributes, by printer URI
	private readonly List<CUPSGetPrintersRequest> cupsGetPrintersRequests =
		new List<CUPSGetPrintersRequest>(); // CUPS-Get-Printers requests received
	private readonly List<GetPrinterAttributesRequest> getPrinterAttributesRequests =
		new List<GetPrinterAttributesRequest>(); // Get-Printer-Attributes requests received
	private readonly HashSet<string> unreachableUris = new HashSet<string>(); // URIs that fail to connect
	private readonly HashSet<string> unresponsiveUris = new HashSet<string>(); // URIs that never answer
	private readonly HashSet<string> untrustedUris = new HashSet<string>();    // URIs whose TLS handshake fails
	private readonly List<byte[]> receivedDocuments = new List<byte[]>(); // Document bytes of each Print-Job, in order
	private int acceptedSendDocumentCount; // Send-Document requests accepted

	/// <summary>Gets or sets the printers returned by CUPS-Get-Printers.</summary>
	public PrinterDescriptionAttributes[] CupsPrinters { get; set; } = [];

	/// <summary>Gets or sets the queue name returned by CUPS-Get-Default, or <see langword="null"/> for none.</summary>
	public string? DefaultPrinterName { get; set; }

	/// <summary>Gets the number of CUPS-Get-Default requests sent.</summary>
	public int CupsGetDefaultRequestCount { get; private set; }

	/// <summary>Gets or sets a task CUPS-Get-Default waits for before it answers, or <see langword="null"/> to answer
	/// at once, so a test can see what is sent while it is outstanding.</summary>
	public Task? CupsGetDefaultAnswerGate { get; set; }

	/// <summary>Gets or sets the job ID returned by Print-Job. Zero simulates a response without one.</summary>
	public int PrintJobId { get; set; } = 1;

	/// <summary>Gets or sets the job attributes returned by Get-Job-Attributes.</summary>
	public JobDescriptionAttributes? JobAttributes { get; set; }

	/// <summary>Gets or sets what answers Get-Job-Attributes in place of <see cref="JobAttributes"/>, as for an answer
	/// held back while another read is answered; or <see langword="null"/>.</summary>
	public Func<Task<GetJobAttributesResponse>>? JobAttributesAnswer { get; set; }

	/// <summary>Gets or sets an exception to throw from every operation, simulating a failure.</summary>
	public PrintException? FailureToThrow { get; set; }

	/// <summary>
	/// Gets or sets an exception to throw from Get-Job-Attributes and Cancel-Job only, such as not-found for a job
	/// the printer has forgotten while the printer itself still answers.
	/// </summary>
	public PrintException? JobFailureToThrow { get; set; }

	/// <summary>
	/// Gets or sets how many Print-Job requests to turn away with <c>server-error-busy</c> before accepting one.
	/// </summary>
	public int BusyPrintJobCount { get; set; }

	/// <summary>Gets the document bytes each Print-Job request carried, busy ones included, in order.</summary>
	public IReadOnlyList<byte[]> ReceivedDocuments
	{
		get
		{
			return this.receivedDocuments;
		}
	}

	/// <summary>Gets the CUPS-Get-Printers requests received.</summary>
	public IReadOnlyList<CUPSGetPrintersRequest> CupsGetPrintersRequests
	{
		get
		{
			return this.cupsGetPrintersRequests;
		}
	}

	/// <summary>Gets the Get-Printer-Attributes requests received.</summary>
	public IReadOnlyList<GetPrinterAttributesRequest> GetPrinterAttributesRequests
	{
		get
		{
			return this.getPrinterAttributesRequests;
		}
	}

	/// <summary>Gets the last Print-Job request received.</summary>
	public PrintJobRequest? LastPrintJobRequest { get; private set; }

	/// <summary>Gets or sets a failure Print-Job throws after reading the document, or <see langword="null"/>.</summary>
	public PrintException? PrintJobFailureToThrow { get; set; }

	/// <summary>Gets the vendor attributes sent with the last Print-Job request, or <see langword="null"/> before the first.</summary>
	public IppVendorAttributes? LastVendorAttributes { get; private set; }

	/// <summary>Gets the last Create-Job request received.</summary>
	public CreateJobRequest? LastCreateJobRequest { get; private set; }

	/// <summary>Gets the vendor attributes sent with the last Create-Job request, or <see langword="null"/> before the first.</summary>
	public IppVendorAttributes? LastCreateJobVendorAttributes { get; private set; }

	/// <summary>Gets how many Create-Job requests were received, busy ones included.</summary>
	public int CreateJobCount { get; private set; }

	/// <summary>Gets or sets how many Create-Job requests to turn away with <c>server-error-busy</c> before accepting one.</summary>
	public int BusyCreateJobCount { get; set; }

	/// <summary>Gets or sets a failure Create-Job throws, or <see langword="null"/>.</summary>
	public PrintException? CreateJobFailureToThrow { get; set; }

	/// <summary>Gets the Send-Document requests received, busy ones included, in order.</summary>
	public List<SendDocumentRequest> SendDocumentRequests { get; } = [];

	/// <summary>Gets the document bytes each Send-Document request carried, busy ones included, in order.</summary>
	public List<byte[]> SentDocuments { get; } = [];

	/// <summary>Gets or sets how many Send-Document requests to turn away with <c>server-error-busy</c> before accepting
	/// one.</summary>
	public int BusySendDocumentCount { get; set; }

	/// <summary>Gets or sets which Send-Document, counted from 0 among those accepted, throws
	/// <see cref="SendDocumentFailureToThrow"/>; or <see langword="null"/> for none.</summary>
	public int? SendDocumentFailureAt { get; set; }

	/// <summary>Gets or sets the failure the Send-Document at <see cref="SendDocumentFailureAt"/> throws, after reading its
	/// document.</summary>
	public Exception SendDocumentFailureToThrow { get; set; } = new PrintException("Refused.") { NativeErrorCode = (int)IppStatusCode.ClientErrorDocumentFormatError };

	/// <summary>Gets the Cancel-Job requests received, in order.</summary>
	public List<CancelJobRequest> CancelJobRequests { get; } = [];

	/// <summary>Gets the last Get-Job-Attributes request received.</summary>
	public GetJobAttributesRequest? LastGetJobAttributesRequest { get; private set; }

	/// <summary>Gets the last Cancel-Job request received.</summary>
	public CancelJobRequest? LastCancelJobRequest { get; private set; }

	/// <summary>Gets a value indicating whether the client has been disposed.</summary>
	public bool IsDisposed { get; private set; }

	/// <summary>
	/// Makes Get-Printer-Attributes return the given attributes for a printer URI. Other URIs answer not-found.
	/// </summary>
	/// <param name="printerUri">The printer URI.</param>
	/// <param name="attributes">The attributes to return.</param>
	public void AddPrinter(Uri printerUri, PrinterDescriptionAttributes attributes)
	{
		this.printersByUri[printerUri.ToString()] = attributes;
	}

	/// <summary>
	/// Makes Get-Printer-Attributes for a printer URI fail as if nothing could be connected to there, with the
	/// connection error <see cref="SharpIppClientAdapter"/> reports then.
	/// </summary>
	/// <param name="printerUri">The printer URI.</param>
	public void AddUnreachable(Uri printerUri)
	{
		this.unreachableUris.Add(printerUri.ToString());
	}

	/// <summary>
	/// Makes a URI's printer refuse the encrypted connection, as when its certificate isn't trusted.
	/// </summary>
	/// <param name="printerUri">The printer's ipps URI.</param>
	public void AddUntrusted(Uri printerUri)
	{
		this.untrustedUris.Add(printerUri.ToString());
	}

	/// <summary>
	/// Makes every printer reachable again, as if they had come back on.
	/// </summary>
	public void ClearUnreachable()
	{
		this.unreachableUris.Clear();
	}

	/// <summary>
	/// Makes Get-Printer-Attributes for a printer URI wait until it is cancelled, as if the host never answered.
	/// </summary>
	/// <param name="printerUri">The printer URI.</param>
	public void AddUnresponsive(Uri printerUri)
	{
		this.unresponsiveUris.Add(printerUri.ToString());
	}

	/// <summary>Returns the configured CUPS printers.</summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	public Task<CUPSGetPrintersResponse> GetCupsPrintersAsync
	(
		CUPSGetPrintersRequest request,
		CancellationToken cancellationToken
	)
	{
		this.ThrowIfFailing();
		this.cupsGetPrintersRequests.Add(request);

		return Task.FromResult(new CUPSGetPrintersResponse { PrintersAttributes = this.CupsPrinters });
	}

	/// <summary>Returns the configured default queue name.</summary>
	/// <param name="serverUri">Not used.</param>
	/// <param name="requestingUserName">Not used.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The default queue name.</returns>
	public async Task<string?> GetCupsDefaultPrinterNameAsync
	(
		Uri serverUri,
		string requestingUserName,
		CancellationToken cancellationToken
	)
	{
		this.CupsGetDefaultRequestCount++;
		this.ThrowIfFailing();

		if (this.CupsGetDefaultAnswerGate is not null)
		{
			await this.CupsGetDefaultAnswerGate.ConfigureAwait(false);
		}

		return this.DefaultPrinterName;
	}

	/// <summary>
	/// Returns the attributes added for the request's printer URI, fails for unreachable or unresponsive URIs, or
	/// answers not-found.
	/// </summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Ends the wait for an unresponsive URI.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">
	/// The URI is unreachable (no IPP status), or no printer was added for it (the IPP not-found status).
	/// </exception>
	/// <exception cref="OperationCanceledException">The URI is unresponsive and the wait was cancelled.</exception>
	public async Task<GetPrinterAttributesResponse> GetPrinterAttributesAsync
	(
		GetPrinterAttributesRequest request,
		CancellationToken cancellationToken
	)
	{
		this.ThrowIfFailing();
		this.getPrinterAttributesRequests.Add(request);

		if (this.AttributesFailureFor?.Invoke(request) is { } failure)
		{
			throw failure;
		}

		string printerUri = request.OperationAttributes?.PrinterUri?.Value?.ToString() ?? string.Empty;

		if (this.unresponsiveUris.Contains(printerUri))
		{
			await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
		}

		if (this.unreachableUris.Contains(printerUri))
		{
			throw new PrinterUnreachableException("Could not connect.", new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused."));
		}

		if (this.untrustedUris.Contains(printerUri))
		{
			throw new PrintException("Could not open an encrypted connection.", new HttpRequestException(HttpRequestError.SecureConnectionError, "The certificate isn't trusted."));
		}

		if (!this.printersByUri.TryGetValue(printerUri, out PrinterDescriptionAttributes? attributes))
		{
			throw new PrintException("Not found.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotFound };
		}

		return new GetPrinterAttributesResponse { PrinterAttributes = attributes };
	}

	/// <summary>Gets or sets what chooses an exception for some typed Get-Printer-Attributes requests, after they are
	/// recorded, as for a printer that refuses one; <see langword="null"/>, or a choice of <see langword="null"/>,
	/// answers as usual. Not used for the request allowed a large answer.</summary>
	public Func<GetPrinterAttributesRequest, PrintException?>? AttributesFailureFor { get; set; }

	/// <summary>Gets or sets an exception the Get-Printer-Attributes request allowed a large answer alone throws, as
	/// for a <c>media-col-database</c> too large even for it.</summary>
	public PrintException? LargeAttributesFailureToThrow { get; set; }

	/// <summary>Gets the Get-Printer-Attributes requests allowed a large answer, recorded apart from the others.</summary>
	public List<GetPrinterAttributesRequest> LargeAttributesRequests { get; } = [];

	/// <summary>
	/// Answers as <see cref="GetPrinterAttributesAsync"/> does, but records the request apart, so tests counting
	/// the other requests are unaffected; or throws <see cref="LargeAttributesFailureToThrow"/>.
	/// </summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	public Task<GetPrinterAttributesResponse> GetLargePrinterAttributesAsync
	(
		GetPrinterAttributesRequest request,
		CancellationToken cancellationToken
	)
	{
		this.ThrowIfFailing();
		this.LargeAttributesRequests.Add(request);

		if (this.LargeAttributesFailureToThrow is not null)
		{
			throw this.LargeAttributesFailureToThrow;
		}

		string printerUri = request.OperationAttributes?.PrinterUri?.Value?.ToString() ?? string.Empty;

		if (!this.printersByUri.TryGetValue(printerUri, out PrinterDescriptionAttributes? attributes))
		{
			throw new PrintException("Not found.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotFound };
		}

		return Task.FromResult(new GetPrinterAttributesResponse { PrinterAttributes = attributes });
	}

	/// <summary>Gets or sets an exception the raw Get-Printer-Attributes request alone throws, as from a printer
	/// that refuses the job-template group, or one whose answer can't be read.</summary>
	public Exception? AttributeListFailureToThrow { get; set; }

	/// <summary>Gets or sets an exception the raw Get-Printer-Attributes request throws when it asks for the job-template
	/// group, as from a printer that refuses that group alone; other raw requests are answered.</summary>
	public Exception? JobTemplateFailureToThrow { get; set; }

	/// <summary>Gets the raw Get-Printer-Attributes requests made, in order.</summary>
	public List<GetPrinterAttributesRequest> AttributeListRequests { get; } = [];

	/// <summary>Gets how many raw Get-Printer-Attributes requests were made.</summary>
	public int AttributeListRequestCount
	{
		get
		{
			return this.attributeListRequestCount;
		}
	}

	/// <summary>
	/// Sets the raw printer attributes a printer reports, for its vendor options.
	/// </summary>
	/// <param name="printerUri">The printer's URI.</param>
	/// <param name="attributes">The attributes.</param>
	public void SetAttributeList(Uri printerUri, IReadOnlyList<IppAttribute> attributes)
	{
		this.attributeListsByUri[printerUri.ToString()] = attributes;
	}

	/// <summary>
	/// Returns the raw attributes set for the printer, or none, failing as <see cref="GetPrinterAttributesAsync"/>
	/// does. When the attributes set don't include <c>printer-state</c>, the printer's state, message, reasons and
	/// whether it accepts jobs come first, from the attributes given to <see cref="AddPrinter"/>, as a status read
	/// asks for them in this form (ADR 0066).
	/// </summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Ends the wait for an unresponsive URI.</param>
	/// <returns>The attributes.</returns>
	public async Task<IReadOnlyList<IppAttribute>> GetPrinterAttributeListAsync
	(
		GetPrinterAttributesRequest request,
		CancellationToken cancellationToken
	)
	{
		// Fails as the typed call does, but is recorded apart, so tests counting typed requests are unaffected
		this.ThrowIfFailing();
		this.attributeListRequestCount++;
		this.AttributeListRequests.Add(request);

		if (this.AttributeListFailureToThrow is not null)
		{
			throw this.AttributeListFailureToThrow;
		}

		if (this.JobTemplateFailureToThrow is not null && request.OperationAttributes?.RequestedAttributes?.Value?.Contains("job-template") == true)
		{
			throw this.JobTemplateFailureToThrow;
		}

		string printerUri = request.OperationAttributes?.PrinterUri?.Value?.ToString() ?? string.Empty;

		if (this.unresponsiveUris.Contains(printerUri))
		{
			await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
		}

		if (this.unreachableUris.Contains(printerUri))
		{
			throw new PrinterUnreachableException("Could not connect.", new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused."));
		}

		if (!this.printersByUri.ContainsKey(printerUri))
		{
			throw new PrintException("Not found.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotFound };
		}

		IReadOnlyList<IppAttribute> set = this.attributeListsByUri.GetValueOrDefault(printerUri) ?? Array.Empty<IppAttribute>();

		return set.Any(attribute => attribute.Name == IppRequestedAttributes.PrinterState)
			? set
			: [.. FakeIppClient.ToStatusAttributes(this.printersByUri[printerUri]), .. set];
	}

	/// <summary>
	/// Gives a printer's state attributes in their raw form.
	/// </summary>
	/// <param name="printer">The printer's attributes.</param>
	/// <returns>Its state, message, reasons and whether it accepts jobs, those it has.</returns>
	private static List<IppAttribute> ToStatusAttributes(PrinterDescriptionAttributes printer)
	{
		List<IppAttribute> attributes = [];
		IppPrinterState? state = IppValueReader.ReadValue(printer.PrinterState);
		string? message = IppValueReader.ReadString(printer.PrinterStateMessage);
		bool? isAcceptingJobs = IppValueReader.ReadValue(printer.PrinterIsAcceptingJobs);

		if (state is not null)
		{
			attributes.Add(new IppAttribute(Tag.Enum, IppRequestedAttributes.PrinterState, (int)state.Value));
		}

		if (message is not null)
		{
			attributes.Add(new IppAttribute(Tag.TextWithoutLanguage, IppRequestedAttributes.PrinterStateMessage, message));
		}

		foreach (PrinterStateReason reason in IppValueReader.ReadReference(printer.PrinterStateReasons) ?? [])
		{
			if (reason.Value is not null)
			{
				attributes.Add(new IppAttribute(Tag.Keyword, IppPrinterStatusMapper.PrinterStateReasons, reason.Value));
			}
		}

		if (isAcceptingJobs is not null)
		{
			attributes.Add(new IppAttribute(Tag.Boolean, IppPrinterStatusMapper.PrinterIsAcceptingJobs, isAcceptingJobs.Value));
		}

		return attributes;
	}

	/// <summary>Gets the Validate-Job requests received, in order.</summary>
	public IReadOnlyList<ValidateJobRequest> ValidateJobRequests
	{
		get
		{
			return this.validateJobRequests;
		}
	}

	/// <summary>Gets the vendor attributes the last Validate-Job carried, or <see langword="null"/>.</summary>
	public IppVendorAttributes? LastValidateJobVendorAttributes { get; private set; }

	/// <summary>Gets or sets an exception Validate-Job throws, as a printer's refusal (an IPP client error) or a busy
	/// answer would.</summary>
	public PrintException? ValidateJobFailureToThrow { get; set; }

	/// <summary>Gets or sets the attributes Validate-Job says it ignores while accepting the job.</summary>
	public IReadOnlyList<string> IgnoredAttributes { get; set; } = [];

	/// <summary>
	/// Records the request, then accepts it or throws <see cref="ValidateJobFailureToThrow"/>.
	/// </summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="vendorAttributes">The vendor attributes, which are recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns><see cref="IgnoredAttributes"/>, or a faulted task.</returns>
	public Task<IReadOnlyList<string>> ValidateJobAsync(ValidateJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken)
	{
		this.ThrowIfFailing();
		this.validateJobRequests.Add(request);
		this.LastValidateJobVendorAttributes = vendorAttributes;

		return this.ValidateJobFailureToThrow is null ? Task.FromResult(this.IgnoredAttributes) : Task.FromException<IReadOnlyList<string>>(this.ValidateJobFailureToThrow);
	}

	/// <summary>
	/// Records the request and reads its document, as sending it would; then turns it away as busy if
	/// <see cref="BusyPrintJobCount"/> says so, or returns the configured job ID.
	/// </summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="vendorAttributes">The vendor attributes, which are recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">A failure has been configured, or the request is turned away as busy.</exception>
	public Task<PrintJobResponse> PrintJobAsync(PrintJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken)
	{
		this.ThrowIfFailing();
		this.LastPrintJobRequest = request;
		this.LastVendorAttributes = vendorAttributes;
		this.receivedDocuments.Add(FakeIppClient.ReadDocument(request.Document));

		if (this.PrintJobFailureToThrow is not null)
		{
			throw this.PrintJobFailureToThrow;
		}

		if (this.BusyPrintJobCount > 0)
		{
			this.BusyPrintJobCount--;

			throw new PrintException("Busy.") { NativeErrorCode = (int)IppStatusCode.ServerErrorBusy };
		}

		return Task.FromResult(new PrintJobResponse
		{
			JobAttributes = new JobAttributes { JobId = this.PrintJobId, JobState = JobState.Pending }
		});
	}

	/// <summary>Records the request and creates the job, as <see cref="PrintJobId"/>, unless told to fail.</summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="vendorAttributes">The vendor attributes, which are recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	public Task<CreateJobResponse> CreateJobAsync(CreateJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken)
	{
		this.ThrowIfFailing();

		this.LastCreateJobRequest = request;
		this.LastCreateJobVendorAttributes = vendorAttributes;
		this.CreateJobCount++;

		if (this.CreateJobFailureToThrow is not null)
		{
			throw this.CreateJobFailureToThrow;
		}

		if (this.BusyCreateJobCount > 0)
		{
			this.BusyCreateJobCount--;

			throw new PrintException("Busy.") { NativeErrorCode = (int)IppStatusCode.ServerErrorBusy };
		}

		return Task.FromResult(new CreateJobResponse
		{
			JobAttributes = new JobAttributes { JobId = this.PrintJobId, JobState = JobState.PendingHeld }
		});
	}

	/// <summary>Records the request and reads its document, unless told to fail.</summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	public Task<SendDocumentResponse> SendDocumentAsync(SendDocumentRequest request, CancellationToken cancellationToken)
	{
		this.ThrowIfFailing();

		this.SendDocumentRequests.Add(request);
		this.SentDocuments.Add(FakeIppClient.ReadDocument(request.Document));

		if (this.BusySendDocumentCount > 0)
		{
			this.BusySendDocumentCount--;

			throw new PrintException("Busy.") { NativeErrorCode = (int)IppStatusCode.ServerErrorBusy };
		}

		if (this.SendDocumentFailureAt == this.acceptedSendDocumentCount)
		{
			throw this.SendDocumentFailureToThrow;
		}

		this.acceptedSendDocumentCount++;

		return Task.FromResult(new SendDocumentResponse
		{
			JobAttributes = new JobAttributes { JobId = this.PrintJobId, JobState = JobState.Pending }
		});
	}

	/// <summary>Records the request and returns the configured job attributes.</summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	public Task<GetJobAttributesResponse> GetJobAttributesAsync
	(
		GetJobAttributesRequest request,
		CancellationToken cancellationToken
	)
	{
		this.ThrowIfFailing();
		this.LastGetJobAttributesRequest = request;

		if (this.JobAttributesAnswer is not null)
		{
			return this.JobAttributesAnswer();
		}

		if (this.JobFailureToThrow is not null)
		{
			throw this.JobFailureToThrow;
		}

		// The null-forgiving operator is deliberate: tests use a null JobAttributes to simulate an empty response
		return Task.FromResult(new GetJobAttributesResponse { JobAttributes = this.JobAttributes! });
	}

	/// <summary>Gets or sets the unfinished jobs Get-Jobs answers with, in the order the printer gives them.</summary>
	public JobDescriptionAttributes[] UnfinishedJobs { get; set; } = [];

	/// <summary>Gets or sets the finished jobs Get-Jobs answers with, in the order the printer gives them.</summary>
	public JobDescriptionAttributes[] FinishedJobs { get; set; } = [];

	/// <summary>Gets or sets whether Get-Jobs ignores <c>limit</c>, as some printers do.</summary>
	public bool IgnoresJobLimit { get; set; }

	/// <summary>Gets or sets a failure Get-Jobs throws for a request, or <see langword="null"/> to answer it.</summary>
	public Func<GetJobsRequest, PrintException?>? GetJobsFailureFor { get; set; }

	/// <summary>Gets the Get-Jobs requests received.</summary>
	public List<GetJobsRequest> GetJobsRequests { get; } = [];

	/// <summary>Records the request, then fails as set, or answers with the jobs of the kind asked for.</summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	public Task<GetJobsResponse> GetJobsAsync(GetJobsRequest request, CancellationToken cancellationToken)
	{
		this.ThrowIfFailing();
		this.GetJobsRequests.Add(request);

		if (this.GetJobsFailureFor?.Invoke(request) is { } failure)
		{
			throw failure;
		}

		bool isFinished = request.OperationAttributes?.WhichJobs is { IsValue: true } which
						  && which.Value.Value == WhichJobs.Completed.Value;
		JobDescriptionAttributes[] jobs = isFinished ? this.FinishedJobs : this.UnfinishedJobs;

		if (!this.IgnoresJobLimit && request.OperationAttributes?.Limit is { IsValue: true } limit && jobs.Length > limit.Value)
		{
			jobs = jobs[..limit.Value];
		}

		return Task.FromResult(new GetJobsResponse { JobsAttributes = jobs });
	}

	/// <summary>Records the request.</summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	public Task<CancelJobResponse> CancelJobAsync(CancelJobRequest request, CancellationToken cancellationToken)
	{
		this.ThrowIfFailing();

		this.LastCancelJobRequest = request;
		this.CancelJobRequests.Add(request);

		if (this.JobFailureToThrow is not null)
		{
			throw this.JobFailureToThrow;
		}

		return Task.FromResult(new CancelJobResponse());
	}

	/// <summary>Gets the Hold-Job, Release-Job, Restart-Job and Set-Job-Attributes requests received, in order.</summary>
	public List<object> JobControlRequests { get; } = [];

	/// <summary>Gets or sets a failure Hold-Job, Release-Job, Restart-Job and Set-Job-Attributes throw, such as
	/// client-error-not-possible.</summary>
	public PrintException? JobControlFailureToThrow { get; set; }

	/// <summary>Gets or sets a task Restart-Job's answer waits for once the request is received, so a test can act
	/// while the restart is on its way; or <see langword="null"/> to answer at once.</summary>
	public Task? RestartAnswerGate { get; set; }

	/// <summary>Records the request, then fails as set, or answers.</summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	public Task<HoldJobResponse> HoldJobAsync(HoldJobRequest request, CancellationToken cancellationToken)
	{
		this.ThrowIfFailing();
		this.JobControlRequests.Add(request);

		if (this.JobControlFailureToThrow is not null)
		{
			throw this.JobControlFailureToThrow;
		}

		return Task.FromResult(new HoldJobResponse());
	}

	/// <summary>Records the request, then fails as set, or answers.</summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	public Task<ReleaseJobResponse> ReleaseJobAsync(ReleaseJobRequest request, CancellationToken cancellationToken)
	{
		this.ThrowIfFailing();
		this.JobControlRequests.Add(request);

		if (this.JobControlFailureToThrow is not null)
		{
			throw this.JobControlFailureToThrow;
		}

		return Task.FromResult(new ReleaseJobResponse());
	}

#pragma warning disable CS0618 // Restart-Job is deprecated by RFC 8011, but CUPS supports it (ADR 0077)
	/// <summary>Records the request, then fails as set, or answers.</summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	public async Task<RestartJobResponse> RestartJobAsync(RestartJobRequest request, CancellationToken cancellationToken)
	{
		this.ThrowIfFailing();
		this.JobControlRequests.Add(request);

		if (this.JobControlFailureToThrow is not null)
		{
			throw this.JobControlFailureToThrow;
		}

		if (this.RestartAnswerGate is not null)
		{
			await this.RestartAnswerGate.ConfigureAwait(false);
		}

		return new RestartJobResponse();
	}
#pragma warning restore CS0618

	/// <summary>Records the request, then fails as set, or answers.</summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	public Task<SetJobAttributesResponse> SetJobAttributesAsync(SetJobAttributesRequest request, CancellationToken cancellationToken)
	{
		this.ThrowIfFailing();
		this.JobControlRequests.Add(request);

		if (this.JobControlFailureToThrow is not null)
		{
			throw this.JobControlFailureToThrow;
		}

		return Task.FromResult(new SetJobAttributesResponse());
	}

	/// <summary>Gets the Identify-Printer requests received.</summary>
	public List<IdentifyPrinterRequest> IdentifyPrinterRequests { get; } = [];

	/// <summary>Gets or sets a failure Identify-Printer alone throws, such as operation-not-supported.</summary>
	public PrintException? IdentifyFailureToThrow { get; set; }

	/// <summary>Records the request, then fails as set, or answers.</summary>
	/// <param name="request">The request, which is recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The response.</returns>
	public Task<IdentifyPrinterResponse> IdentifyPrinterAsync(IdentifyPrinterRequest request, CancellationToken cancellationToken)
	{
		this.ThrowIfFailing();
		this.IdentifyPrinterRequests.Add(request);

		if (this.IdentifyFailureToThrow is not null)
		{
			throw this.IdentifyFailureToThrow;
		}

		return Task.FromResult(new IdentifyPrinterResponse());
	}

	/// <summary>Marks the client as disposed.</summary>
	public void Dispose()
	{
		this.IsDisposed = true;
	}

	/// <summary>Reads a request's document from where it stands to its end.</summary>
	/// <param name="document">The document stream.</param>
	/// <returns>The bytes read; none when there is no document.</returns>
	private static byte[] ReadDocument(Stream? document)
	{
		if (document is null)
		{
			return [];
		}

		using MemoryStream copy = new MemoryStream();
		document.CopyTo(copy);

		return copy.ToArray();
	}

	/// <summary>Throws the configured failure, if any.</summary>
	/// <exception cref="PrintException">A failure has been configured.</exception>
	private void ThrowIfFailing()
	{
		if (this.FailureToThrow is not null)
		{
			throw this.FailureToThrow;
		}
	}
}
