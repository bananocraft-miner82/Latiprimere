using System.Net.Http.Headers;
using System.Text;
using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Tests.Fakes;

/// <summary>
/// An office's end, which sends one request at a time over HTTP.
/// </summary>
internal sealed class OfficeClient : IDisposable
{
	/// <summary>
	/// The device most tests' printers are.
	/// </summary>
	internal const string DeviceId = "urn:uuid:5c3a7f0e-1111-4222-8333-444455556666";

	private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30); // The longest wait for an answer

	private readonly HttpClient http;   // The connection
	private readonly string device;     // The device it says it is
	private readonly string root;       // The path that a printer's name follows

	/// <summary>
	/// Initialises a new instance of the <see cref="OfficeClient"/> class.
	/// </summary>
	/// <param name="address">The server's address.</param>
	/// <param name="officeId">The office, or <see langword="null"/> to give no credentials.</param>
	/// <param name="secret">Its secret.</param>
	/// <param name="device">The device it says it is.</param>
	/// <param name="root">The path that a printer's name follows.</param>
	/// <param name="handler">Makes the connection, or <see langword="null"/> for the usual one.</param>
	internal OfficeClient(Uri address, string? officeId, string secret, string device = OfficeClient.DeviceId, string root = "ipp/print", HttpMessageHandler? handler = null)
	{
		// A request that asks first is sent only once the server says so, however slow it is: by default it is sent anyway
		// after a second
		this.http = new HttpClient(handler ?? new SocketsHttpHandler { Expect100ContinueTimeout = OfficeClient.Timeout }) { BaseAddress = address, Timeout = OfficeClient.Timeout };
		this.device = device;
		this.root = root;

		if (officeId is not null)
		{
			this.http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{officeId}:{secret}")));
		}
	}

	/// <summary>
	/// Gets the connection, for requests that aren't IPP.
	/// </summary>
	internal HttpClient Http
	{
		get
		{
			return this.http;
		}
	}

	/// <summary>
	/// Sends a request.
	/// </summary>
	/// <param name="operation">What to ask.</param>
	/// <param name="printer">The printer's name.</param>
	/// <param name="more">The operation attributes, after those every request has.</param>
	/// <param name="job">The job attributes.</param>
	/// <param name="attributes">The printer attributes.</param>
	/// <param name="subscription">The subscription attributes.</param>
	/// <param name="hasDevice">Whether to say which device it is.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The answer.</returns>
	internal async Task<OfficeAnswer> SendAsync
	(
		IppOperation      operation,
		string            printer,
		IppAttributeSet?  more = null,
		IppAttributeSet?  job = null,
		IppAttributeSet?  attributes = null,
		IppAttributeSet?  subscription = null,
		bool              hasDevice = true,
		CancellationToken cancellationToken = default
	)
	{
		byte[] request = await this.CreateAsync(operation, printer, more, job, attributes, subscription, hasDevice).ConfigureAwait(false);

		return await this.SendAsync(request, printer, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Sends a request as it is.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="printer">The printer's name.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The answer.</returns>
	internal async Task<OfficeAnswer> SendAsync(byte[] request, string printer, CancellationToken cancellationToken = default)
	{
		using ByteArrayContent content = new ByteArrayContent(request);
		content.Headers.ContentType = new MediaTypeHeaderValue("application/ipp");
		using HttpResponseMessage response = await this.http.PostAsync(new Uri($"{this.root}/{printer}", UriKind.Relative), content, cancellationToken).ConfigureAwait(false);

		if (response.Content.Headers.ContentType?.MediaType != "application/ipp")
		{
			return new OfficeAnswer(response.StatusCode, null, new IppAttributeSet(), new IppAttributeSet(), [], [], new IppAttributeSet(), []);
		}

		using Stream body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
		IIppResponseMessage message = await new IppProtocol { ReadDocumentStream = false }.ReadIppResponseAsync(body, cancellationToken).ConfigureAwait(false);
		using MemoryStream document = new MemoryStream();
		await body.CopyToAsync(document, cancellationToken).ConfigureAwait(false);

		return new OfficeAnswer
		(
			response.StatusCode,
			message.StatusCode,
			OfficeClient.First(message.OperationAttributes),
			OfficeClient.First(message.PrinterAttributes),
			message.JobAttributes.Select(IppAttributeSet.Read).ToList(),
			message.EventNotificationAttributes.Select(IppAttributeSet.Read).ToList(),
			OfficeClient.First(message.UnsupportedAttributes),
			document.ToArray()
		);
	}

	/// <summary>
	/// Shares a printer.
	/// </summary>
	/// <param name="printer">The printer's name.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The answer.</returns>
	internal Task<OfficeAnswer> ShareAsync(string printer, CancellationToken cancellationToken = default)
	{
		return this.SendAsync(IppOperation.UpdateOutputDeviceAttributes, printer, attributes: OfficeClient.CreatePrinterAttributes(), cancellationToken: cancellationToken);
	}

	/// <summary>
	/// Creates what the tests' printers are described as.
	/// </summary>
	/// <returns>The attributes.</returns>
	internal static IppAttributeSet CreatePrinterAttributes()
	{
		return new IppAttributeSet()
			.Add(Tag.MimeMediaType, "document-format-supported", "application/pdf")
			.Add(Tag.MimeMediaType, "document-format-supported", "image/jpeg")
			.Add(Tag.TextWithoutLanguage, "printer-make-and-model", "Example LaserPrinter 9")
			.Add(Tag.TextWithoutLanguage, "printer-location", "First floor")
			.Add(Tag.Uri, "printer-more-info", "http://10.1.2.3/")
			.Add(Tag.Keyword, "sides-supported", "one-sided")
			.Add(Tag.Keyword, "sides-supported", "two-sided-long-edge")
			.Add(Tag.Keyword, "job-password-encryption-supported", "sha2-256")
			.Add(Tag.Enum, "operations-supported", (int)IppOperation.CreateJob)
			.Add(Tag.Enum, "printer-state", 3)
			.Add(Tag.Keyword, "printer-state-reasons", "none");
	}

	/// <summary>
	/// Takes a job, as far as having it, without its document.
	/// </summary>
	/// <param name="printer">The printer's name.</param>
	/// <param name="jobId">The job.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is taken.</returns>
	internal async Task TakeAsync(string printer, int jobId, CancellationToken cancellationToken = default)
	{
		Xunit.Assert.Equal(IppStatusCode.SuccessfulOk, (await this.SendAsync(IppOperation.FetchJob, printer, OfficeClient.Job(jobId), cancellationToken: cancellationToken).ConfigureAwait(false)).Status);
		Xunit.Assert.Equal(IppStatusCode.SuccessfulOk, (await this.SendAsync(IppOperation.AcknowledgeJob, printer, OfficeClient.Job(jobId), cancellationToken: cancellationToken).ConfigureAwait(false)).Status);
	}

	/// <summary>
	/// Says what state a job is in.
	/// </summary>
	/// <param name="printer">The printer's name.</param>
	/// <param name="jobId">The job.</param>
	/// <param name="state">IPP's value for the state.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The answer.</returns>
	internal Task<OfficeAnswer> ReportAsync(string printer, int jobId, int state, CancellationToken cancellationToken = default)
	{
		return this.SendAsync(IppOperation.UpdateJobStatus, printer, OfficeClient.Job(jobId), new IppAttributeSet().Add(Tag.Enum, "output-device-job-state", state), cancellationToken: cancellationToken);
	}

	/// <summary>
	/// Names a job.
	/// </summary>
	/// <param name="jobId">The job.</param>
	/// <returns>The attributes.</returns>
	internal static IppAttributeSet Job(int jobId)
	{
		return new IppAttributeSet().Add(Tag.Integer, "job-id", jobId);
	}

	/// <summary>
	/// Asks for events.
	/// </summary>
	/// <param name="from">The first event's number.</param>
	/// <param name="canWait">Whether to wait for one.</param>
	/// <returns>The attributes.</returns>
	internal static IppAttributeSet Events(int from, bool canWait)
	{
		return new IppAttributeSet()
			.Add(Tag.Integer, "notify-subscription-ids", 1)
			.Add(Tag.Integer, "notify-sequence-numbers", from)
			.Add("notify-wait", canWait);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.http.Dispose();
	}

	/// <summary>
	/// Creates a request.
	/// </summary>
	/// <param name="operation">What to ask.</param>
	/// <param name="printer">The printer's name.</param>
	/// <param name="more">The operation attributes, after those every request has.</param>
	/// <param name="job">The job attributes.</param>
	/// <param name="attributes">The printer attributes.</param>
	/// <param name="subscription">The subscription attributes.</param>
	/// <param name="hasDevice">Whether to say which device it is.</param>
	/// <returns>The request.</returns>
	internal async Task<byte[]> CreateAsync
	(
		IppOperation     operation,
		string           printer,
		IppAttributeSet? more = null,
		IppAttributeSet? job = null,
		IppAttributeSet? attributes = null,
		IppAttributeSet? subscription = null,
		bool             hasDevice = true
	)
	{
		IppAttributeSet all = new IppAttributeSet()
			.Add(Tag.Charset, "attributes-charset", "utf-8")
			.Add(Tag.NaturalLanguage, "attributes-natural-language", "en")
			.Add(Tag.Uri, "printer-uri", $"ipp://127.0.0.1/{this.root}/{printer}");

		if (hasDevice)
		{
			all.Add(Tag.Uri, "output-device-uuid", this.device);
		}

		foreach (string name in more?.Names ?? [])
		{
			all.Copy(more!, name);
		}

		IppRequestMessage message = new IppRequestMessage { Version = new IppVersion(2, 0), IppOperation = operation, RequestId = 7 };
		message.OperationAttributes.AddRange(all.ToList());
		message.JobAttributes.AddRange(job?.ToList() ?? []);
		message.PrinterAttributes.AddRange(attributes?.ToList() ?? []);
		message.SubscriptionAttributes.AddRange(subscription?.ToList() ?? []);

		using MemoryStream stream = new MemoryStream();
		await new IppProtocol().WriteIppRequestAsync(message, stream, writeDocument: false, CancellationToken.None).ConfigureAwait(false);

		return stream.ToArray();
	}

	/// <summary>
	/// Reads the first group of a kind.
	/// </summary>
	/// <param name="groups">The groups.</param>
	/// <returns>The first; empty if there is none.</returns>
	private static IppAttributeSet First(List<List<IppAttribute>> groups)
	{
		return groups.Count > 0 ? IppAttributeSet.Read(groups[0]) : new IppAttributeSet();
	}
}
