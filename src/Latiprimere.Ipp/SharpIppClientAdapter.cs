using System.Net;
using Latiprimere.Ipp.Resources;
using SharpIpp;
using SharpIpp.Exceptions;
using SharpIpp.Models.Requests;
using SharpIpp.Models.Responses;
using SharpIpp.Protocol;
using SharpIpp.Protocol.Models;

namespace Latiprimere.Ipp;

/// <summary>
/// Sends IPP requests with SharpIppNext, translating its failures into <see cref="PrintException"/>.
/// </summary>
internal sealed class SharpIppClientAdapter : IIppClient, IDisposable
{
	/// <summary>The CUPS-Get-Default operation code, which SharpIppNext has no typed request for.</summary>
	private const short CupsGetDefaultOperation = 0x4001;

	/// <summary>The IPP major version sent with raw requests.</summary>
	private const byte IppMajorVersion = 1;

	/// <summary>The IPP minor version sent with raw requests.</summary>
	private const byte IppMinorVersion = 1;

	/// <summary>
	/// How long a request other than Print-Job may take, from sending to the whole answer: HttpClient's former
	/// default. Print-Job uploads the document, which can take much longer, so it has no limit of its own; its answer,
	/// once the document is sent, has this limit too, from <see cref="StallWatch"/>.
	/// </summary>
	internal static readonly TimeSpan DefaultResponseTimeout = StallWatch.DefaultResponseDeadline;

	/// <summary>The job's paper collection, which takes members the typed request doesn't model.</summary>
	private const string MediaColName = "media-col";

	/// <summary>
	/// The most attributes an answer to <see cref="GetLargePrinterAttributesAsync"/> may hold: twenty times
	/// SharpIppNext's 5,000, as a home inkjet's <c>media-col-database</c> already passes that. Its limit on bytes,
	/// 10 MiB, still bounds what is read (ADR 0061).
	/// </summary>
	internal const int LargeAnswerAttributes = 100_000;

	private readonly HttpClient httpClient;   // The HTTP connection, owned by this adapter
	private readonly SharpIppClient client;   // SharpIppNext client sending over httpClient
	private readonly SharpIppClient largeClient; // The same, allowed more attributes in an answer (ADR 0061)
	private readonly bool sendsCredentials;   // Whether httpClient adds a user name and password to requests
	private readonly TimeSpan responseTimeout; // The limit on requests other than Print-Job

	/// <summary>
	/// Initialises a new instance of the <see cref="SharpIppClientAdapter"/> class for an HTTP client that sends no
	/// credentials.
	/// </summary>
	/// <param name="httpClient">The HTTP client to send requests with. The adapter takes ownership of it.</param>
	public SharpIppClientAdapter(HttpClient httpClient)
		: this(httpClient, sendsCredentials: false)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="SharpIppClientAdapter"/> class.
	/// </summary>
	/// <param name="httpClient">The HTTP client to send requests with. The adapter takes ownership of it.</param>
	/// <param name="sendsCredentials">Whether the HTTP client adds a user name and password to requests, which
	/// decides how a refusal is explained.</param>
	public SharpIppClientAdapter(HttpClient httpClient, bool sendsCredentials)
		: this(httpClient, sendsCredentials, SharpIppClientAdapter.DefaultResponseTimeout)
	{
	}

	/// <summary>
	/// Gets how the HTTP client protects requests, so a refusal can say whether credentials or a Kerberos token were
	/// sent; or <see langword="null"/> to go by the constructor's flag.
	/// </summary>
	internal Connections.IppConnectionSecurity? Security { get; init; }

	/// <summary>
	/// Gets the check of printers' certificates, which remembers the fingerprints it refuses, so a refusal can give
	/// the fingerprint to pin (ADR 0037); or <see langword="null"/>.
	/// </summary>
	internal CertificateTrust? CertificateTrust { get; init; }

	/// <summary>
	/// Initialises a new instance of the <see cref="SharpIppClientAdapter"/> class with a response timeout.
	/// </summary>
	/// <param name="httpClient">The HTTP client to send requests with. The adapter takes ownership of it.</param>
	/// <param name="sendsCredentials">Whether the HTTP client adds a user name and password to requests.</param>
	/// <param name="responseTimeout">How long a request other than Print-Job may take.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="responseTimeout"/> isn't positive.</exception>
	internal SharpIppClientAdapter(HttpClient httpClient, bool sendsCredentials, TimeSpan responseTimeout)
	{
		ArgumentNullException.ThrowIfNull(httpClient);
		ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(responseTimeout, TimeSpan.Zero);

		this.httpClient = httpClient;
		this.client = new SharpIppClient(httpClient);
		this.largeClient = new SharpIppClient
		(
			httpClient,
			new IppProtocol { MaxMessageAttributesCount = SharpIppClientAdapter.LargeAnswerAttributes }
		);
		this.sendsCredentials = sendsCredentials;
		this.responseTimeout = responseTimeout;
	}

	/// <inheritdoc/>
	public Task<CUPSGetPrintersResponse> GetCupsPrintersAsync
	(
		CUPSGetPrintersRequest request,
		CancellationToken cancellationToken
	)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.SendCupsGetPrintersAsync(request, token),
			isUpload: false,
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<string?> GetCupsDefaultPrinterNameAsync(Uri serverUri, string requestingUserName, CancellationToken cancellationToken)
	{
		return this.SendAsync
		(
			new IppValue<Uri>(serverUri),
			token => this.SendCupsGetDefaultAsync(serverUri, requestingUserName, token),
			isUpload: false,
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<GetPrinterAttributesResponse> GetPrinterAttributesAsync
	(
		GetPrinterAttributesRequest request,
		CancellationToken cancellationToken
	)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.client.GetPrinterAttributesAsync(request, token),
			isUpload: false,
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<GetPrinterAttributesResponse> GetLargePrinterAttributesAsync
	(
		GetPrinterAttributesRequest request,
		CancellationToken cancellationToken
	)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.largeClient.GetPrinterAttributesAsync(request, token),
			isUpload: false,
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<IppAttribute>> GetPrinterAttributeListAsync
	(
		GetPrinterAttributesRequest request,
		CancellationToken cancellationToken
	)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.SendRawGetPrinterAttributesAsync(request, token),
			isUpload: false,
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<string>> ValidateJobAsync(ValidateJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.SendRawValidateJobAsync(request, vendorAttributes, token),
			isUpload: false,
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<CreateJobResponse> CreateJobAsync(CreateJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken)
	{
		// As for Print-Job: vendor attributes go in the raw form, which SharpIppNext sends and checks the same way
		Func<CancellationToken, Task<CreateJobResponse>> send = vendorAttributes.IsEmpty
			? token => this.client.CreateJobAsync(request, token)
			: token => this.SendRawCreateJobAsync(request, vendorAttributes, token);

		return this.SendAsync(request.OperationAttributes?.PrinterUri, send, isUpload: false, cancellationToken);
	}

	/// <inheritdoc/>
	public Task<SendDocumentResponse> SendDocumentAsync(SendDocumentRequest request, CancellationToken cancellationToken)
	{
		return this.SendAsync(request.OperationAttributes?.PrinterUri, token => this.client.SendDocumentAsync(request, token), isUpload: true, cancellationToken);
	}

	/// <inheritdoc/>
	public Task<PrintJobResponse> PrintJobAsync(PrintJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken)
	{
		// The typed request can't carry attributes SharpIppNext doesn't model, so a job with vendor attributes
		// goes in its raw form, which SharpIppNext sends and checks the same way
		Func<CancellationToken, Task<PrintJobResponse>> send = vendorAttributes.IsEmpty
			? token => this.client.PrintJobAsync(request, token)
			: token => this.SendRawPrintJobAsync(request, vendorAttributes, token);

		return this.SendAsync(request.OperationAttributes?.PrinterUri, send, isUpload: true, cancellationToken);
	}

	/// <summary>
	/// Reads the parts of a raw Print-Job response that <see cref="IppPrinter"/> uses: the status, and the job's
	/// ID and state.
	/// </summary>
	/// <param name="response">The raw response.</param>
	/// <returns>The response.</returns>
	internal static PrintJobResponse ToPrintJobResponse(IIppResponseMessage response)
	{
		IppAttribute[] jobAttributes = response.JobAttributes.SelectMany(group => group).ToArray();
		int? jobId = SharpIppClientAdapter.FindInteger(jobAttributes, "job-id");
		int? jobState = SharpIppClientAdapter.FindInteger(jobAttributes, "job-state");

		// IppPrinter treats a response without a job ID as an error, as for the typed response
		return new PrintJobResponse
		{
			Version       = response.Version,
			StatusCode    = response.StatusCode,
			RequestId     = response.RequestId,
			JobAttributes = jobId is null
				? null
				: new JobAttributes { JobId = jobId.Value, JobState = (JobState)(jobState ?? (int)JobState.Pending) }
		};
	}

	/// <summary>
	/// Finds an integer or enum attribute's first value.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <param name="name">The attribute's name.</param>
	/// <returns>The value, or <see langword="null"/> if absent or not an integer.</returns>
	private static int? FindInteger(IEnumerable<IppAttribute> attributes, string name)
	{
		return attributes
			.Where(attribute => attribute.Name == name && attribute.Value is int)
			.Select(attribute => (int?)(int)attribute.Value)
			.FirstOrDefault();
	}

	/// <summary>
	/// Adds vendor attributes to a raw request: each group's to its group, and <c>media-col</c>'s members inside the
	/// job's <c>media-col</c>, before the end of the collection, or in one of their own if the job sends none.
	/// </summary>
	/// <param name="raw">The request, as SharpIppNext wrote it: a collection is its start, its members and its end.</param>
	/// <param name="vendorAttributes">The attributes to add.</param>
	internal static void AddVendorAttributes(IIppRequestMessage raw, IppVendorAttributes vendorAttributes)
	{
		raw.OperationAttributes.AddRange(vendorAttributes.Operation);

		if (vendorAttributes.MediaColMembers.Count > 0)
		{
			int end = SharpIppClientAdapter.FindMediaColEnd(raw.JobAttributes);

			if (end < 0)
			{
				raw.JobAttributes.Add(new IppAttribute(Tag.BegCollection, SharpIppClientAdapter.MediaColName, NoValue.Instance));
				raw.JobAttributes.AddRange(vendorAttributes.MediaColMembers);
				raw.JobAttributes.Add(new IppAttribute(Tag.EndCollection, string.Empty, NoValue.Instance));
			}
			else
			{
				raw.JobAttributes.InsertRange(end, vendorAttributes.MediaColMembers);
			}
		}

		raw.JobAttributes.AddRange(vendorAttributes.Job);
	}

	/// <summary>
	/// Finds the end of the job's <c>media-col</c>, past any collections inside it, such as <c>media-size</c>.
	/// </summary>
	/// <param name="attributes">The job's attributes.</param>
	/// <returns>The index of its <c>endCollection</c>, or -1 if it sends none.</returns>
	private static int FindMediaColEnd(List<IppAttribute> attributes)
	{
		int start = attributes.FindIndex(attribute => attribute.Tag == Tag.BegCollection && attribute.Name == SharpIppClientAdapter.MediaColName);

		if (start < 0)
		{
			return -1;
		}

		int depth = 0;

		for (int index = start; index < attributes.Count; index++)
		{
			if (attributes[index].Tag == Tag.BegCollection)
			{
				depth++;
			}
			else if (attributes[index].Tag == Tag.EndCollection && --depth == 0)
			{
				return index;
			}
		}

		return -1;
	}

	/// <summary>
	/// Sends a Create-Job request in its raw form, with vendor attributes added to their groups.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="vendorAttributes">The vendor attributes.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response, with the job's ID if the printer gave one.</returns>
	private async Task<CreateJobResponse> SendRawCreateJobAsync
	(
		CreateJobRequest    request,
		IppVendorAttributes vendorAttributes,
		CancellationToken   cancellationToken
	)
	{
		IIppRequestMessage raw = this.client.CreateRawRequest(request);
		SharpIppClientAdapter.AddVendorAttributes(raw, vendorAttributes);

		Uri printerUri = request.OperationAttributes?.PrinterUri?.Value
						 ?? throw new ArgumentException(ExceptionMessages.IppRequestWithoutPrinterUri, nameof(request));

		IIppResponseMessage response = await this.client.SendAsync(printerUri, raw, cancellationToken).ConfigureAwait(false);
		PrintJobResponse read = SharpIppClientAdapter.ToPrintJobResponse(response);

		return new CreateJobResponse
		{
			Version       = read.Version,
			StatusCode    = read.StatusCode,
			RequestId     = read.RequestId,
			JobAttributes = read.JobAttributes
		};
	}

	/// <summary>
	/// Sends a Print-Job request in its raw form, with the vendor attributes added to their groups.
	/// </summary>
	/// <param name="request">The typed request.</param>
	/// <param name="vendorAttributes">The attributes to add.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The response.</returns>
	private async Task<PrintJobResponse> SendRawPrintJobAsync
	(
		PrintJobRequest     request,
		IppVendorAttributes vendorAttributes,
		CancellationToken   cancellationToken
	)
	{
		IIppRequestMessage raw = this.client.CreateRawRequest(request);
		SharpIppClientAdapter.AddVendorAttributes(raw, vendorAttributes);

		Uri printerUri = request.OperationAttributes?.PrinterUri?.Value
						 ?? throw new ArgumentException(ExceptionMessages.IppRequestWithoutPrinterUri, nameof(request));

		IIppResponseMessage response = await this.client.SendAsync(printerUri, raw, cancellationToken).ConfigureAwait(false);

		return SharpIppClientAdapter.ToPrintJobResponse(response);
	}

	/// <summary>
	/// Sends a Validate-Job request in its raw form, with the vendor attributes added to their groups, as Print-Job
	/// sends them, so the printer judges exactly what the job will carry.
	/// </summary>
	/// <param name="request">The typed request.</param>
	/// <param name="vendorAttributes">The attributes to add.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>True, once the printer has accepted the attributes; SharpIppNext throws for a refusal.</returns>
	private async Task<IReadOnlyList<string>> SendRawValidateJobAsync
	(
		ValidateJobRequest  request,
		IppVendorAttributes vendorAttributes,
		CancellationToken   cancellationToken
	)
	{
		IIppRequestMessage raw = this.client.CreateRawRequest(request);
		SharpIppClientAdapter.AddVendorAttributes(raw, vendorAttributes);

		Uri printerUri = request.OperationAttributes?.PrinterUri?.Value
						 ?? throw new ArgumentException(ExceptionMessages.IppRequestWithoutPrinterUri, nameof(request));

		IIppResponseMessage response = await this.client.SendAsync(printerUri, raw, cancellationToken).ConfigureAwait(false);

		// A printer may accept a job and ignore what it can't do, naming it here (RFC 8011, 4.1.7). A collection's
		// members have no name of their own
		return
		[
			.. response.UnsupportedAttributes
				.SelectMany(group => group)
				.Select(attribute => attribute.Name)
				.Where(name => !string.IsNullOrEmpty(name))
				.Distinct(StringComparer.Ordinal)
		];
	}

	/// <summary>
	/// Sends a Get-Printer-Attributes request in its raw form, and reads the printer attributes as they came.
	/// </summary>
	/// <param name="request">The typed request.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The printer attributes, from every printer attributes group.</returns>
	private async Task<IReadOnlyList<IppAttribute>> SendRawGetPrinterAttributesAsync
	(
		GetPrinterAttributesRequest request,
		CancellationToken           cancellationToken
	)
	{
		IIppRequestMessage raw = this.client.CreateRawRequest(request);

		Uri printerUri = request.OperationAttributes?.PrinterUri?.Value
						 ?? throw new ArgumentException(ExceptionMessages.IppRequestWithoutPrinterUri, nameof(request));

		IIppResponseMessage response = await this.client.SendAsync(printerUri, raw, cancellationToken).ConfigureAwait(false);

		return response.PrinterAttributes.SelectMany(group => group).ToList();
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Sent in its raw form, so a job without a <c>job-state-message</c> can take CUPS's
	/// <c>job-printer-state-message</c> instead, which SharpIppNext doesn't model: CUPS says there why it cancelled a
	/// job, such as "Printer cannot print with supplied options." (ADR 0043).
	/// </remarks>
	public Task<GetJobAttributesResponse> GetJobAttributesAsync(GetJobAttributesRequest request, CancellationToken cancellationToken)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.SendRawGetJobAttributesAsync(request, token),
			isUpload: false,
			cancellationToken
		);
	}

	/// <summary>
	/// Sends a Get-Job-Attributes request in its raw form, reads the typed response from the answer, and gives a job
	/// without a <c>job-state-message</c> its <c>job-printer-state-message</c>, when it has one.
	/// </summary>
	/// <param name="request">The typed request.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The response.</returns>
	private async Task<GetJobAttributesResponse> SendRawGetJobAttributesAsync(GetJobAttributesRequest request, CancellationToken cancellationToken)
	{
		IIppRequestMessage raw = this.client.CreateRawRequest(request);

		Uri printerUri = request.OperationAttributes?.PrinterUri?.Value
						 ?? throw new ArgumentException(ExceptionMessages.IppRequestWithoutPrinterUri, nameof(request));

		IIppResponseMessage response = await this.client.SendAsync(printerUri, raw, cancellationToken).ConfigureAwait(false);
		GetJobAttributesResponse typed = this.client.CreateResponse<GetJobAttributesResponse>(response);

		if (typed.JobAttributes is { } job)
		{
			SharpIppClientAdapter.UsePrinterStateMessage(job, response.JobAttributes.SelectMany(group => group));
		}

		return typed;
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Sent in its raw form, as Get-Job-Attributes is, so each job without a <c>job-state-message</c> can take its
	/// <c>job-printer-state-message</c> (ADR 0070). The printer answers with one group of attributes for each job, in
	/// the order of the typed response's jobs.
	/// </remarks>
	public Task<GetJobsResponse> GetJobsAsync(GetJobsRequest request, CancellationToken cancellationToken)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.SendRawGetJobsAsync(request, token),
			isUpload: false,
			cancellationToken
		);
	}

	/// <summary>
	/// Sends a Get-Jobs request in its raw form, reads the typed response from the answer, and gives each job without a
	/// <c>job-state-message</c> its <c>job-printer-state-message</c>, when it has one.
	/// </summary>
	/// <param name="request">The typed request.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The response.</returns>
	private async Task<GetJobsResponse> SendRawGetJobsAsync(GetJobsRequest request, CancellationToken cancellationToken)
	{
		IIppRequestMessage raw = this.client.CreateRawRequest(request);

		Uri printerUri = request.OperationAttributes?.PrinterUri?.Value
						 ?? throw new ArgumentException(ExceptionMessages.IppRequestWithoutPrinterUri, nameof(request));

		IIppResponseMessage response = await this.client.SendAsync(printerUri, raw, cancellationToken).ConfigureAwait(false);
		GetJobsResponse typed = this.client.CreateResponse<GetJobsResponse>(response);

		// An empty queue may come back with no jobs at all
		JobDescriptionAttributes[] jobs = typed.JobsAttributes ?? [];
		int groups = Math.Min(jobs.Length, response.JobAttributes.Count);

		for (int index = 0; index < groups; index++)
		{
			SharpIppClientAdapter.UsePrinterStateMessage(jobs[index], response.JobAttributes[index]);
			SharpIppClientAdapter.UseJobPriority(jobs[index], response.JobAttributes[index]);
		}

		return typed;
	}

	/// <summary>
	/// Gives a job without a <c>job-priority-actual</c> its <c>job-priority</c>, which SharpIppNext doesn't read
	/// into a job's description, so the listing has the job's priority (ADR 0077).
	/// </summary>
	/// <param name="job">The job's typed attributes.</param>
	/// <param name="attributes">The job's attributes as the printer sent them.</param>
	private static void UseJobPriority(JobDescriptionAttributes job, IEnumerable<IppAttribute> attributes)
	{
		if (job.JobPriorityActual is { IsValue: true })
		{
			return;
		}

		int? priority = attributes
			.Where(attribute => attribute.Name == IppRequestedAttributes.JobPriority)
			.Select(attribute => attribute.Value as int?)
			.FirstOrDefault(value => value is not null);

		if (priority is not null)
		{
			job.JobPriorityActual = new IppValue<int[]>([priority.Value]);
		}
	}

	/// <summary>
	/// Gives a job without a <c>job-state-message</c> its <c>job-printer-state-message</c>, when it has one.
	/// </summary>
	/// <param name="job">The job's typed attributes.</param>
	/// <param name="attributes">The job's attributes as the printer sent them.</param>
	private static void UsePrinterStateMessage(JobDescriptionAttributes job, IEnumerable<IppAttribute> attributes)
	{
		if (!string.IsNullOrWhiteSpace(job.JobStateMessage?.Value))
		{
			return;
		}

		string? printerMessage = attributes
			.Where(attribute => attribute.Name == IppRequestedAttributes.JobPrinterStateMessage)
			.Select(attribute => attribute.Value switch
			{
				string text => text,
				StringWithLanguage text => text.Value,
				_ => null,
			})
			.FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));

		if (printerMessage is not null)
		{
			job.JobStateMessage = new StringWithLanguage(printerMessage);
		}
	}

	/// <inheritdoc/>
	public Task<CancelJobResponse> CancelJobAsync(CancelJobRequest request, CancellationToken cancellationToken)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.client.CancelJobAsync(request, token),
			isUpload: false,
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<HoldJobResponse> HoldJobAsync(HoldJobRequest request, CancellationToken cancellationToken)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.client.HoldJobAsync(request, token),
			isUpload: false,
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<ReleaseJobResponse> ReleaseJobAsync(ReleaseJobRequest request, CancellationToken cancellationToken)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.client.ReleaseJobAsync(request, token),
			isUpload: false,
			cancellationToken
		);
	}

#pragma warning disable CS0618 // Restart-Job is deprecated by RFC 8011, but CUPS supports it (ADR 0077)
	/// <inheritdoc/>
	public Task<RestartJobResponse> RestartJobAsync(RestartJobRequest request, CancellationToken cancellationToken)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.client.RestartJobAsync(request, token),
			isUpload: false,
			cancellationToken
		);
	}
#pragma warning restore CS0618

	/// <inheritdoc/>
	public Task<SetJobAttributesResponse> SetJobAttributesAsync(SetJobAttributesRequest request, CancellationToken cancellationToken)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.client.SetJobAttributesAsync(request, token),
			isUpload: false,
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<IdentifyPrinterResponse> IdentifyPrinterAsync(IdentifyPrinterRequest request, CancellationToken cancellationToken)
	{
		return this.SendAsync
		(
			request.OperationAttributes?.PrinterUri,
			token => this.client.IdentifyPrinterAsync(request, token),
			isUpload: false,
			cancellationToken
		);
	}

	/// <summary>
	/// Releases the HTTP connection.
	/// </summary>
	public void Dispose()
	{
		// SharpIppNext doesn't dispose an HTTP client it was given, so the adapter does
		this.client.Dispose();
		this.largeClient.Dispose();
		this.httpClient.Dispose();
	}

	/// <summary>
	/// Sends a request, translating SharpIppNext and HTTP failures into <see cref="PrintException"/>.
	/// </summary>
	/// <typeparam name="TResponse">The response type.</typeparam>
	/// <param name="printerUri">The URI the request is sent to, for error messages.</param>
	/// <param name="send">Sends the request with the token it is given.</param>
	/// <param name="isUpload">Whether the request uploads a document (Print-Job), which isn't limited by the
	/// response timeout; every other request is.</param>
	/// <param name="cancellationToken">The caller's token.</param>
	/// <returns>The response.</returns>
	/// <exception cref="PrintException">The request failed or was rejected, or didn't finish within the response
	/// timeout.</exception>
	/// <exception cref="OperationCanceledException">The caller cancelled, including while the answer was being
	/// read.</exception>
	private async Task<TResponse> SendAsync<TResponse>
	(
		IppValue<Uri>?                           printerUri,
		Func<CancellationToken, Task<TResponse>> send,
		bool                                     isUpload,
		CancellationToken                        cancellationToken
	)
	{
		// Without any user name or password, as messages and logs mustn't carry them
		string target = printerUri?.Value is Uri uri ? Connections.IppConnectionSecurity.WithoutUserInfo(uri) : string.Empty;
		using CancellationTokenSource? responseTimeout = isUpload
			? null
			: CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

		responseTimeout?.CancelAfter(this.responseTimeout);

		try
		{
			return await this.SendWithFreshTokenAsync(printerUri?.Value, send, isUpload, responseTimeout?.Token ?? cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (SharpIppClientAdapter.FindStall(exception) is { } stall)
		{
			// The printer stopped reading the document, or didn't answer once it had it (StallGuardHandler). The
			// stall is kept as the inner exception, which isn't a connect failure, so a Windows queue's job isn't
			// sent through the spooler as well
			string seconds = TransferStalledException.FormatSeconds(stall.StallTimeout);
			string message = stall.IsAwaitingResponse
				? ExceptionMessages.FormatIppResponseStalled(target, seconds)
				: ExceptionMessages.FormatIppUploadStalled(target, seconds);

			throw new PrintException(message, stall);
		}
		catch (Exception exception) when (SharpIppClientAdapter.FindKerberosFailure(exception) is { } kerberos)
		{
			// No Kerberos token could be made, so nothing was sent (IppConnectionHandler). Its message says why and
			// what to do, at the address the caller gave, as every other message does
			throw new PrintAuthenticationException(kerberos.Describe(target), kerberos);
		}
		catch (Exception exception) when (SharpIppClientAdapter.FindAccessTokenFailure(exception) is { } accessToken)
		{
			// The application gave no access token that could be sent, so nothing was (IppConnectionHandler). Its own
			// failure is the inner exception
			throw new PrintAuthenticationException(accessToken.Describe(target), accessToken.InnerException ?? accessToken)
			{
				IsCredentialUnavailable = accessToken.IsProviderFailure
			};
		}
		catch (Exception exception) when (SharpIppClientAdapter.FindKerberosChallenge(exception) is not null)
		{
			// The server asked only for Kerberos, and wasn't sent a token (IppConnectionHandler)
			throw this.CreateAuthenticationException(target, (int)HttpStatusCode.Unauthorized, exception);
		}
		catch (Exception exception)
			when (exception is not OperationCanceledException
				&& SharpIppClientAdapter.FindCancellation(exception) is not null
				&& (cancellationToken.IsCancellationRequested || responseTimeout?.IsCancellationRequested == true))
		{
			// A read of the answer's body was cancelled, and SharpIppNext or the HTTP client wrapped the cancellation:
			// it isn't an answer that couldn't be read. The caller's own cancellation passes through as a
			// cancellation; the response timeout running out is a failure to get an answer, as it is before one comes
			if (cancellationToken.IsCancellationRequested)
			{
				throw new OperationCanceledException(null, exception, cancellationToken);
			}

			throw new PrintException(ExceptionMessages.FormatIppConnectionTimedOut(target), exception);
		}
		catch (IppResponseException exception)
			when (exception.InnerException is HttpRequestException { StatusCode: HttpStatusCode httpStatus }
				&& SharpIppClientAdapter.IsRefusal(httpStatus))
		{
			// An HTTP refusal that came with an IPP body, which SharpIppNext decodes before rethrowing
			throw this.CreateRefusedException(target, httpStatus, exception);
		}
		catch (IppResponseException exception)
			when (exception.ResponseMessage is null || exception.InnerException is not (null or HttpRequestException))
		{
			// No IPP answer could be read, so there is no IPP status to report. SharpIppNext checks the
			// Content-Type first and gives no response for an answer that isn't IPP at all, as from a web
			// interface. It gives one that failed to parse partway as an inner exception, alongside the part read,
			// whose status is only the default.
			string message = exception.InnerException is null
				? ExceptionMessages.FormatIppResponseNotIpp(target)
				: ExceptionMessages.FormatIppResponseUnreadable(target);

			throw new PrintException(message, exception);
		}
		catch (IppResponseException exception)
		{
			// The print system answered, but with an error status
			IppStatusCode statusCode = exception.ResponseMessage?.StatusCode ?? IppStatusCode.ServerErrorInternalError;

			throw this.CreateRejectedException(target, statusCode, exception);
		}
		catch (IppRequestException exception)
		{
			// The request was refused before or while it was sent
			throw this.CreateRejectedException(target, exception.StatusCode, exception);
		}
		catch (HttpRequestException exception)
			when (exception.StatusCode is HttpStatusCode httpStatus && SharpIppClientAdapter.IsRefusal(httpStatus))
		{
			// CUPS answers authentication failures with an HTML page, not IPP
			throw this.CreateRefusedException(target, exception.StatusCode.Value, exception);
		}
		catch (HttpRequestException exception) when (exception.HttpRequestError == HttpRequestError.SecureConnectionError)
		{
			// The TLS handshake failed, most often because the server's certificate isn't trusted: for a printer
			// whose certificate was refused, say which, so it can be pinned
			_ = Uri.TryCreate(target, UriKind.Absolute, out Uri? targetUri);

			RefusedCertificate? refused = this.CertificateTrust is not null && targetUri is not null
				? this.CertificateTrust.FindRefusal(targetUri.Host)
				: null;

			if (refused is null)
			{
				throw new PrintException(ExceptionMessages.FormatIppSecureConnectionFailed(target), exception);
			}

			// The fingerprint goes in the exception as well as the message, so an application can offer to pin it
			string message = refused.IsTrustedBySystem
				? ExceptionMessages.FormatIppCertificateNotVouchedForCredentials(target, refused.Fingerprint)
				: ExceptionMessages.FormatIppCertificateNotTrusted(target, refused.Fingerprint);

			throw new PrintCertificateException(message, exception)
			{
				CertificateFingerprint = refused.Fingerprint,
				PrinterUri             = targetUri
			};
		}
		catch (HttpRequestException exception)
			when (exception.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError)
		{
			// The print system could not be reached: no connection opened, so nothing was sent (ADR 0088)
			throw new PrinterUnreachableException(ExceptionMessages.FormatIppConnectionFailed(target), exception);
		}
		catch (HttpRequestException exception)
		{
			// The connection failed once it was open, or the print system answered with an HTTP error such as 401
			string message = ExceptionMessages.FormatIppConnectionFailed(target);

			throw new PrintException(message, exception)
			{
				NativeErrorCode = (int?)exception.StatusCode
			};
		}
		catch (OperationCanceledException exception) when (exception.InnerException is TimeoutException)
		{
			// The connection didn't open within the connect timeout, so nothing was sent (ADR 0088). Not a
			// cancellation by the caller, whose own cancellation passes through unchanged
			throw new PrinterUnreachableException(ExceptionMessages.FormatIppConnectionTimedOut(target), exception);
		}
		catch (OperationCanceledException exception)
			when (responseTimeout?.IsCancellationRequested == true && !cancellationToken.IsCancellationRequested)
		{
			// No answer came within the response timeout: the request may have reached the print system
			string message = ExceptionMessages.FormatIppConnectionTimedOut(target);

			throw new PrintException(message, exception);
		}
	}

	/// <summary>
	/// Sends a request, and once more if the printer refuses its access token, as one that has expired: the
	/// application is asked for another, and told why (ADR 0094). A request with a document isn't sent again, as its
	/// stream has been read; the refusal is still noted, so the application is told the next time it is asked.
	/// </summary>
	/// <typeparam name="TResponse">The response type.</typeparam>
	/// <param name="printerUri">The URI the request is sent to, or <see langword="null"/>.</param>
	/// <param name="send">Sends the request with the token it is given.</param>
	/// <param name="isUpload">Whether the request uploads a document.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The response.</returns>
	private async Task<TResponse> SendWithFreshTokenAsync<TResponse>
	(
		Uri?                                     printerUri,
		Func<CancellationToken, Task<TResponse>> send,
		bool                                     isUpload,
		CancellationToken                        cancellationToken
	)
	{
		if (printerUri is null || this.Security?.FindAccessTokensToSend(printerUri) is not { } tokens)
		{
			return await send(cancellationToken).ConfigureAwait(false);
		}

		try
		{
			return await send(cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (SharpIppClientAdapter.IsNotAuthenticated(exception))
		{
			if (!tokens.MarkRefused(printerUri) || isUpload)
			{
				throw;
			}
		}

		try
		{
			return await send(cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (SharpIppClientAdapter.IsNotAuthenticated(exception))
		{
			tokens.MarkRefused(printerUri);

			throw;
		}
	}

	/// <summary>
	/// Checks whether a failure is a refusal of who sent the request: HTTP 401, or IPP's own status for it, however
	/// SharpIppNext wrapped it.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsNotAuthenticated(Exception exception)
	{
		for (Exception? current = exception; current is not null; current = current.InnerException)
		{
			if (current is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized }
				or IppResponseException { ResponseMessage.StatusCode: IppStatusCode.ClientErrorNotAuthenticated })
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Finds the access token the application couldn't give, however SharpIppNext or the HTTP client wrapped it.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns>The failure to get a token, or <see langword="null"/> if the request failed for another
	/// reason.</returns>
	private static Connections.AccessTokenException? FindAccessTokenFailure(Exception exception)
	{
		for (Exception? current = exception; current is not null; current = current.InnerException)
		{
			if (current is Connections.AccessTokenException accessToken)
			{
				return accessToken;
			}
		}

		return null;
	}

	/// <summary>
	/// Finds the stall that ended a request, however SharpIppNext or the HTTP client wrapped it.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns>The stall, or <see langword="null"/> if the request failed for another reason.</returns>
	private static TransferStalledException? FindStall(Exception exception)
	{
		for (Exception? current = exception; current is not null; current = current.InnerException)
		{
			if (current is TransferStalledException stall)
			{
				return stall;
			}
		}

		return null;
	}

	/// <summary>
	/// Finds the Kerberos token that couldn't be made, however SharpIppNext or the HTTP client wrapped it.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns>The failure to make a token, or <see langword="null"/> if the request failed for another
	/// reason.</returns>
	private static Connections.KerberosTokenException? FindKerberosFailure(Exception exception)
	{
		for (Exception? current = exception; current is not null; current = current.InnerException)
		{
			if (current is Connections.KerberosTokenException kerberos)
			{
				return kerberos;
			}
		}

		return null;
	}

	/// <summary>
	/// Finds the mark of a server that asked only for Kerberos and wasn't sent a token, however SharpIppNext or the
	/// HTTP client wrapped it.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns>The mark, or <see langword="null"/> if the request failed for another reason.</returns>
	private static Connections.KerberosChallengeException? FindKerberosChallenge(Exception exception)
	{
		for (Exception? current = exception; current is not null; current = current.InnerException)
		{
			if (current is Connections.KerberosChallengeException challenge)
			{
				return challenge;
			}
		}

		return null;
	}

	/// <summary>
	/// Finds a cancellation inside a failure, however SharpIppNext or the HTTP client wrapped it.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns>The cancellation, or <see langword="null"/> if the failure has none inside it.</returns>
	private static OperationCanceledException? FindCancellation(Exception exception)
	{
		for (Exception? current = exception.InnerException; current is not null; current = current.InnerException)
		{
			if (current is OperationCanceledException cancellation)
			{
				return cancellation;
			}
		}

		return null;
	}

	/// <summary>
	/// Builds a raw CUPS-Get-Default request asking only for the queue name.
	/// </summary>
	/// <param name="serverUri">The base URI of the CUPS server, sent as <c>printer-uri</c>.</param>
	/// <param name="requestingUserName">The user name to send.</param>
	/// <returns>The request message.</returns>
	/// <remarks>
	/// CUPS ignores <c>printer-uri</c> for this operation, but SharpIppNext rejects requests without one before
	/// sending them.
	/// </remarks>
	private static IppRequestMessage CreateCupsGetDefaultRequest(Uri serverUri, string requestingUserName)
	{
		return new IppRequestMessage
		{
			Version      = new IppVersion(SharpIppClientAdapter.IppMajorVersion, SharpIppClientAdapter.IppMinorVersion),
			IppOperation = (IppOperation)SharpIppClientAdapter.CupsGetDefaultOperation,
			RequestId    = 1,
			OperationAttributes =
			{
				new IppAttribute(Tag.Charset, "attributes-charset", "utf-8"),
				new IppAttribute(Tag.NaturalLanguage, "attributes-natural-language", "en"),
				new IppAttribute(Tag.Uri, "printer-uri", serverUri.ToString()),
				new IppAttribute(Tag.NameWithoutLanguage, "requesting-user-name", requestingUserName),
				new IppAttribute(Tag.Keyword, "requested-attributes", IppRequestedAttributes.PrinterName)
			}
		};
	}

	/// <summary>
	/// Sends a CUPS-Get-Printers request.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The response, without printers if CUPS has no queues.</returns>
	/// <exception cref="IppResponseException">CUPS returned an error other than not-found.</exception>
	private async Task<CUPSGetPrintersResponse> SendCupsGetPrintersAsync(CUPSGetPrintersRequest request, CancellationToken cancellationToken)
	{
		try
		{
			return await this.client.GetCUPSPrintersAsync(request, cancellationToken).ConfigureAwait(false);
		}
		catch (IppResponseException exception) when (exception.ResponseMessage?.StatusCode == IppStatusCode.ClientErrorNotFound)
		{
			// CUPS answers not-found, "No destinations added.", when it has no queues, as on a new Mac. That is an empty
			// list, not a print system that failed.
			return new CUPSGetPrintersResponse();
		}
	}

	/// <summary>
	/// Sends a CUPS-Get-Default request and reads the default queue's name.
	/// </summary>
	/// <param name="serverUri">The base URI of the CUPS server.</param>
	/// <param name="requestingUserName">The user name to send.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The default queue's name, or <see langword="null"/> if CUPS has no default.</returns>
	/// <exception cref="IppResponseException">CUPS returned an error other than not-found.</exception>
	private async Task<string?> SendCupsGetDefaultAsync(Uri serverUri, string requestingUserName, CancellationToken cancellationToken)
	{
		IppRequestMessage request = SharpIppClientAdapter.CreateCupsGetDefaultRequest(serverUri, requestingUserName);
		IIppResponseMessage response;

		try
		{
			response = await this.client.SendAsync(serverUri, request, cancellationToken).ConfigureAwait(false);
		}
		catch (IppResponseException exception) when (exception.ResponseMessage?.StatusCode == IppStatusCode.ClientErrorNotFound)
		{
			// SharpIppNext throws for every error status, before the response can be read. For CUPS-Get-Default,
			// not-found means that no default destination is set, as on a Mac with no printer chosen as default.
			return null;
		}

		return SharpIppClientAdapter.ReadDefaultPrinterName(response);
	}

	/// <summary>
	/// Reads the queue name from a CUPS-Get-Default response.
	/// </summary>
	/// <param name="response">The response message.</param>
	/// <returns>The default queue's name, or <see langword="null"/> if CUPS has no default.</returns>
	/// <exception cref="IppResponseException">CUPS returned an error other than not-found.</exception>
	private static string? ReadDefaultPrinterName(IIppResponseMessage response)
	{
		// CUPS answers client-error-not-found when no default destination is set
		if (response.StatusCode == IppStatusCode.ClientErrorNotFound)
		{
			return null;
		}

		if (response.StatusCode >= IppStatusCode.ClientErrorBadRequest)
		{
			throw new IppResponseException(response);
		}

		object? value = response.PrinterAttributes
			.SelectMany(attributeGroup => attributeGroup)
			.Where(attribute => attribute.Name == IppRequestedAttributes.PrinterName)
			.Select(attribute => attribute.Value)
			.FirstOrDefault();

		return value switch
		{
			string name => name,
			StringWithLanguage nameWithLanguage => nameWithLanguage.Value,
			_ => null,
		};
	}

	/// <summary>
	/// Creates the exception for a request the print system rejected.
	/// </summary>
	/// <param name="target">The URI the request was sent to.</param>
	/// <param name="statusCode">The IPP status code returned.</param>
	/// <param name="innerException">The SharpIppNext exception.</param>
	/// <returns>The exception to throw.</returns>
	private PrintException CreateRejectedException(string target, IppStatusCode statusCode, Exception innerException)
	{
		// IPP's own authentication statuses, which printers send where CUPS uses HTTP
		if (statusCode == IppStatusCode.ClientErrorNotAuthenticated)
		{
			return this.CreateAuthenticationException(target, (int)statusCode, innerException);
		}

		string message = statusCode == IppStatusCode.ClientErrorNotAuthorized
			? ExceptionMessages.FormatIppRequestForbidden(target)
			: ExceptionMessages.FormatIppRequestRejected(target, statusCode);

		return new PrintException(message, innerException)
		{
			NativeErrorCode = (int)statusCode
		};
	}

	/// <summary>
	/// Creates the exception for an HTTP refusal: authentication needed or not accepted, encryption needed, or the
	/// user not allowed.
	/// </summary>
	/// <param name="target">The URI the request was sent to.</param>
	/// <param name="httpStatus">The HTTP status, one that <see cref="IsRefusal"/> accepts.</param>
	/// <param name="innerException">The exception that reported it.</param>
	/// <returns>The exception to throw.</returns>
	private PrintException CreateRefusedException(string target, HttpStatusCode httpStatus, Exception innerException)
	{
		if (httpStatus == HttpStatusCode.Unauthorized)
		{
			return this.CreateAuthenticationException(target, (int)httpStatus, innerException);
		}

		if (httpStatus == HttpStatusCode.UpgradeRequired)
		{
			// CUPS asks for TLS before it asks for a password. Without credentials, the password is what's missing
			string message = this.sendsCredentials
				? ExceptionMessages.FormatIppEncryptionRequired(target)
				: ExceptionMessages.FormatIppEncryptedAuthenticationRequired(target);

			return new PrintAuthenticationException(message, innerException)
			{
				NativeErrorCode = (int)httpStatus
			};
		}

		return new PrintException(ExceptionMessages.FormatIppRequestForbidden(target), innerException)
		{
			NativeErrorCode = (int)httpStatus
		};
	}

	/// <summary>
	/// Creates the exception for a request that needs credentials, or whose credentials weren't accepted.
	/// </summary>
	/// <param name="target">The URI the request was sent to.</param>
	/// <param name="nativeErrorCode">The HTTP or IPP status.</param>
	/// <param name="innerException">The exception that reported it.</param>
	/// <returns>The exception to throw.</returns>
	private PrintAuthenticationException CreateAuthenticationException(string target, int nativeErrorCode, Exception innerException)
	{
		string? accessTokenMessage = null;
		bool targetHasAccessTokens = false;
		bool sent = this.sendsCredentials;
		bool withheld = false;
		bool sentKerberos = false;
		bool withheldKerberos = false;

		// Credentials and Kerberos are chosen per printer, and for direct IPP sent only over TLS (ADR 0037, ADR 0086)
		if (this.Security is not null && Uri.TryCreate(target, UriKind.Absolute, out Uri? targetUri))
		{
			bool hasKerberos = this.Security.FindKerberos(targetUri) is not null;

			sentKerberos = this.Security.FindKerberosToSend(targetUri) is not null;
			withheldKerberos = hasKerberos && !sentKerberos;
			sent = this.Security.FindCredentialsToSend(targetUri) is not null;
			withheld = !sent && this.Security.FindCredentials(targetUri) is not null;

			// Only what was really sent is said to be refused: shared credentials go when the application gives no token
			targetHasAccessTokens = this.Security.FindAccessTokens(targetUri) is not null;
			accessTokenMessage = this.DescribeAccessTokenRefusal(targetUri, target, sent || hasKerberos);
		}

		// A server that asked only for Kerberos, and wasn't sent a token because it isn't on (IppConnectionHandler)
		bool asksForKerberos = !withheldKerberos
			&& this.Security?.KerberosOptionName is not null
			&& SharpIppClientAdapter.FindKerberosChallenge(innerException) is not null;

		// A printer that asked only for an access token (IppConnectionHandler): the application gave none, or has no
		// provider, or didn't name this printer
		if (accessTokenMessage is null
			&& this.Security?.AccessTokenOptionName is { } accessTokenOption
			&& Connections.IppConnectionHandler.IsAccessTokenChallenge(innerException))
		{
			accessTokenMessage = targetHasAccessTokens
				? ExceptionMessages.FormatIppAccessTokenNotGiven(target)
				: ExceptionMessages.FormatIppAccessTokenNotOn(target, accessTokenOption);
		}

		string message = accessTokenMessage
			?? (sentKerberos
				? ExceptionMessages.FormatIppKerberosRejected(target)
				: withheldKerberos
					? ExceptionMessages.FormatIppKerberosNeedsIpps(target)
					: asksForKerberos
						? this.Security!.DescribeKerberosNotSent(target)
						: sent
							? ExceptionMessages.FormatIppCredentialsRejected(target)
							: withheld
								? ExceptionMessages.FormatIppCredentialsNeedIpps(target)
								: ExceptionMessages.FormatIppAuthenticationRequired(target));

		return new PrintAuthenticationException(message, innerException)
		{
			NativeErrorCode = nativeErrorCode
		};
	}

	/// <summary>
	/// Says what became of the access token for a printer that refused a request, where that is why it was refused.
	/// </summary>
	/// <param name="targetUri">The URI the request was sent to.</param>
	/// <param name="target">The same, for the message.</param>
	/// <param name="hasOther">Whether shared credentials or Kerberos go to the printer when there is no token.</param>
	/// <returns>The message, or <see langword="null"/> when access tokens have nothing to do with it.</returns>
	private string? DescribeAccessTokenRefusal(Uri targetUri, string target, bool hasOther)
	{
		if (this.Security?.FindAccessTokens(targetUri) is not { } tokens)
		{
			return null;
		}

		if (this.Security.FindAccessTokensToSend(targetUri) is null)
		{
			return ExceptionMessages.FormatIppAccessTokenNeedsIpps(target);
		}

		return tokens.GetLastState(targetUri) switch
		{
			Connections.AccessTokenState.Given or Connections.AccessTokenState.Refused => ExceptionMessages.FormatIppAccessTokenRejected(target),
			_ => hasOther ? null : ExceptionMessages.FormatIppAccessTokenNotGiven(target)
		};
	}

	/// <summary>
	/// Checks whether an HTTP status refuses the request for who sent it or how: 401, 403 or 426.
	/// </summary>
	/// <param name="httpStatus">The HTTP status.</param>
	/// <returns><see langword="true"/> for a refusal.</returns>
	private static bool IsRefusal(HttpStatusCode httpStatus)
	{
		return httpStatus is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.UpgradeRequired;
	}
}
