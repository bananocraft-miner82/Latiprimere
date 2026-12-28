using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Latiprimere.FakeIppPrinter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Latiprimere.FakeEsclScanner;

/// <summary>
/// A scripted eSCL scanner on <c>127.0.0.1</c>: it answers like a scanner, records every request, and misbehaves when
/// its <see cref="Behaviour"/> says so. Nothing is scanned.
/// </summary>
/// <remarks>
/// It has a glass and a feeder, as its <see cref="FakeScannerProfile"/> says; put paper in the feeder with
/// <see cref="FakeScannerBehaviour.SheetsInFeeder"/>. Start one with <see cref="StartAsync"/> and dispose it to stop it.
/// </remarks>
public sealed class FakeScanner : IAsyncDisposable
{
	private const string XmlContentType = "text/xml"; // What every answer but a page is
	private const int EndlessChunkBytes = 64 * 1024;  // How much of an endless page is sent at a time

	private readonly WebApplication app;                 // The Kestrel server
	private readonly FakeScannerOptions options;         // How it was set up
	private readonly ScanResponder responder;            // Keeps its scans
	private readonly X509Certificate2? certificate;      // For https, or null
	private readonly List<RecordedScanRequest> requests = new List<RecordedScanRequest>(); // Every request, in order
	private readonly Lock stateLock = new Lock();        // Guards responder and requests
	private readonly CancellationTokenSource stopping = new CancellationTokenSource(); // Releases stalled answers on stop
	private bool isDisposed;                             // Whether it has been stopped

	/// <summary>
	/// Initialises a new instance of the <see cref="FakeScanner"/> class, ready to start.
	/// </summary>
	/// <param name="options">How to set it up.</param>
	/// <param name="certificate">The certificate for https, or <see langword="null"/>.</param>
	private FakeScanner(FakeScannerOptions options, X509Certificate2? certificate)
	{
		this.options = options;
		this.certificate = certificate;
		this.responder = new ScanResponder(options.Profile, this.Behaviour);
		this.ScannerUri = new Uri("http://127.0.0.1" + options.Path);

		WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
		builder.Logging.ClearProviders();

		builder.WebHost.ConfigureKestrel
		(
			kestrel => kestrel.Listen
			(
				IPAddress.Loopback,
				options.Port,
				listen =>
				{
					listen.Protocols = HttpProtocols.Http1;

					if (certificate is not null)
					{
						listen.UseHttps(certificate);
					}
				}
			)
		);

		this.app = builder.Build();
		this.app.Run(this.HandleAsync);
	}

	/// <summary>Gets the scanner's address, such as <c>http://127.0.0.1:54321/eSCL</c>.</summary>
	public Uri ScannerUri { get; private set; }

	/// <summary>Gets what the scanner does; change it at any time.</summary>
	public FakeScannerBehaviour Behaviour { get; } = new FakeScannerBehaviour();

	/// <summary>
	/// Gets the SHA-256 fingerprint of the scanner's certificate, as colon-separated pairs of upper-case hexadecimal
	/// digits, or <see langword="null"/> without TLS.
	/// </summary>
	public string? CertificateFingerprint
	{
		get
		{
			return this.certificate is null
				? null
				: string.Join(':', this.certificate.GetCertHash(HashAlgorithmName.SHA256).Select(value => value.ToString("X2", CultureInfo.InvariantCulture)));
		}
	}

	/// <summary>Gets every request answered so far, in order.</summary>
	public IReadOnlyList<RecordedScanRequest> Requests
	{
		get
		{
			lock (this.stateLock)
			{
				return this.requests.ToList();
			}
		}
	}

	/// <summary>
	/// Starts a fake scanner.
	/// </summary>
	/// <param name="options">How to set it up, or <see langword="null"/> for an office scanner on a free port.</param>
	/// <param name="cancellationToken">Cancels starting.</param>
	/// <returns>The running scanner. Dispose it to stop it.</returns>
	public static async Task<FakeScanner> StartAsync(FakeScannerOptions? options = null, CancellationToken cancellationToken = default)
	{
		options ??= new FakeScannerOptions();
		FakeScanner scanner = new FakeScanner(options, options.UseTls ? SelfSignedCertificate.Create() : null);

		try
		{
			await scanner.app.StartAsync(cancellationToken);
			string address = scanner.app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
			scanner.ScannerUri = new Uri($"{(options.UseTls ? "https" : "http")}://127.0.0.1:{new Uri(address).Port}{options.Path}");

			return scanner;
		}
		catch
		{
			await scanner.DisposeAsync();

			throw;
		}
	}

	/// <summary>
	/// Stops the scanner. Stopping it again does nothing.
	/// </summary>
	/// <returns>A task that completes when it has stopped.</returns>
	public async ValueTask DisposeAsync()
	{
		if (this.isDisposed)
		{
			return;
		}

		this.isDisposed = true;

		// A stalled answer would otherwise be waited for until the shutdown timeout
		await this.stopping.CancelAsync();
		await this.app.StopAsync(CancellationToken.None);
		await this.app.DisposeAsync();
		this.stopping.Dispose();
		this.certificate?.Dispose();
	}

	/// <summary>
	/// Handles one HTTP request: checks the credentials, waits, then answers and records it.
	/// </summary>
	/// <param name="context">The HTTP request.</param>
	/// <returns>A task that completes when it has been answered.</returns>
	private async Task HandleAsync(HttpContext context)
	{
		using CancellationTokenSource answering = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, this.stopping.Token);

		try
		{
			// The whole request first, so the client has sent everything before any answer, even a refusal
			using StreamReader reader = new StreamReader(context.Request.Body, Encoding.UTF8);
			string body = await reader.ReadToEndAsync(answering.Token);

			if (this.Behaviour.ResponseDelay > TimeSpan.Zero)
			{
				await Task.Delay(this.Behaviour.ResponseDelay, answering.Token);
			}

			await this.AnswerAsync(context, body, answering.Token);
		}
		catch (OperationCanceledException)
		{
			// The client closed the connection, or the scanner was stopped
			context.Abort();
		}
	}

	/// <summary>
	/// Answers a request.
	/// </summary>
	/// <param name="context">The HTTP request.</param>
	/// <param name="body">Its body.</param>
	/// <param name="cancellationToken">Cancelled when the client or the scanner stops.</param>
	/// <returns>A task that completes when it has been answered.</returns>
	private Task AnswerAsync(HttpContext context, string body, CancellationToken cancellationToken)
	{
		if (!this.IsAuthorized(context.Request))
		{
			context.Response.Headers.WWWAuthenticate = "Basic realm=\"Latiprimere fake scanner\"";

			return this.AnswerEmptyAsync(context, body, StatusCodes.Status401Unauthorized);
		}

		string path = context.Request.Path.Value ?? string.Empty;
		string relative = path.StartsWith(this.options.Path + "/", StringComparison.Ordinal) ? path[(this.options.Path.Length + 1)..] : string.Empty;
		string[] parts = relative.Split('/');

		return (context.Request.Method, parts) switch
		{
			("GET", ["ScannerCapabilities"])           => this.AnswerXmlAsync(context, body, this.Behaviour.CapabilitiesXml ?? EsclAnswers.WriteCapabilities(this.options.Profile), cancellationToken),
			("GET", ["ScannerStatus"])                 => this.AnswerXmlAsync(context, body, this.Behaviour.StatusXml ?? this.GetStatus(), cancellationToken),
			("POST", ["ScanJobs"])                     => this.StartScanAsync(context, body),
			("GET", ["ScanJobs", string id, "NextDocument"]) => this.AnswerDocumentAsync(context, body, id, cancellationToken),
			("DELETE", ["ScanJobs", string id])        => this.EndScanAsync(context, body, id),
			_                                          => this.AnswerEmptyAsync(context, body, StatusCodes.Status404NotFound)
		};
	}

	/// <summary>
	/// Writes the scanner's status.
	/// </summary>
	/// <returns>The XML.</returns>
	private string GetStatus()
	{
		lock (this.stateLock)
		{
			return this.responder.GetStatus(this.options.Path, DateTimeOffset.UtcNow);
		}
	}

	/// <summary>
	/// Starts a scan, giving its address in <c>Location</c>.
	/// </summary>
	/// <param name="context">The HTTP request.</param>
	/// <param name="body">Its body.</param>
	/// <returns>A task that completes when it has been answered.</returns>
	private Task StartScanAsync(HttpContext context, string body)
	{
		FakeScanSettings? settings = FakeScanner.ReadSettings(body);
		int status;
		FakeScanJob? job;

		lock (this.stateLock)
		{
			(status, job) = this.responder.Start(settings, DateTimeOffset.UtcNow);
		}

		if (job is not null)
		{
			string path = $"{this.options.Path}/ScanJobs/{job.Id}";

			context.Response.Headers.Location = this.Behaviour.JobLocation
				?? (this.Behaviour.HasRelativeJobLocation ? path : this.ScannerUri.GetLeftPart(UriPartial.Authority) + path);
		}

		return this.AnswerEmptyAsync(context, body, status, settings);
	}

	/// <summary>
	/// Ends a scan.
	/// </summary>
	/// <param name="context">The HTTP request.</param>
	/// <param name="body">Its body.</param>
	/// <param name="id">The scan's ID.</param>
	/// <returns>A task that completes when it has been answered.</returns>
	private Task EndScanAsync(HttpContext context, string body, string id)
	{
		int status;

		lock (this.stateLock)
		{
			status = this.responder.End(id);
		}

		return this.AnswerEmptyAsync(context, body, status);
	}

	/// <summary>
	/// Answers with the next document, or as its <see cref="Behaviour"/> says.
	/// </summary>
	/// <param name="context">The HTTP request.</param>
	/// <param name="body">Its body.</param>
	/// <param name="id">The scan's ID.</param>
	/// <param name="cancellationToken">Cancelled when the client or the scanner stops.</param>
	/// <returns>A task that completes when it has been answered.</returns>
	private async Task AnswerDocumentAsync(HttpContext context, string body, string id, CancellationToken cancellationToken)
	{
		int status;
		byte[]? document;
		string? contentType;

		lock (this.stateLock)
		{
			(status, document, contentType) = this.responder.GetNextDocument(id);
		}

		if (document is null)
		{
			await this.AnswerEmptyAsync(context, body, status);

			return;
		}

		this.Record(context, body, status);
		context.Response.StatusCode = status;
		context.Response.ContentType = contentType;

		if (this.Behaviour.SendsEndlessPage)
		{
			await context.Response.Body.WriteAsync(document, cancellationToken);
			byte[] more = new byte[FakeScanner.EndlessChunkBytes];

			while (true)
			{
				await context.Response.Body.WriteAsync(more, cancellationToken);
			}
		}

		context.Response.ContentLength = document.Length;

		if (!this.Behaviour.StallsInPage && !this.Behaviour.DropsConnectionInPage)
		{
			await context.Response.Body.WriteAsync(document, cancellationToken);

			return;
		}

		await context.Response.Body.WriteAsync(document.AsMemory(0, document.Length / 2), cancellationToken);
		await context.Response.Body.FlushAsync(cancellationToken);

		if (this.Behaviour.StallsInPage)
		{
			await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
		}

		context.Abort();
	}

	/// <summary>
	/// Answers with XML.
	/// </summary>
	/// <param name="context">The HTTP request.</param>
	/// <param name="body">Its body.</param>
	/// <param name="xml">The XML.</param>
	/// <param name="cancellationToken">Cancelled when the client or the scanner stops.</param>
	/// <returns>A task that completes when it has been answered.</returns>
	private Task AnswerXmlAsync(HttpContext context, string body, string xml, CancellationToken cancellationToken)
	{
		byte[] content = Encoding.UTF8.GetBytes(xml);
		this.Record(context, body, StatusCodes.Status200OK);
		context.Response.ContentType = FakeScanner.XmlContentType;
		context.Response.ContentLength = content.Length;

		return context.Response.Body.WriteAsync(content, cancellationToken).AsTask();
	}

	/// <summary>
	/// Answers with only a status.
	/// </summary>
	/// <param name="context">The HTTP request.</param>
	/// <param name="body">Its body.</param>
	/// <param name="status">The HTTP status.</param>
	/// <param name="settings">The settings it asked for a scan with, or <see langword="null"/>.</param>
	/// <returns>A task that completes when it has been answered.</returns>
	private Task AnswerEmptyAsync(HttpContext context, string body, int status, FakeScanSettings? settings = null)
	{
		this.Record(context, body, status, settings);
		context.Response.StatusCode = status;
		context.Response.ContentLength = 0;

		return Task.CompletedTask;
	}

	/// <summary>
	/// Reads the settings a scan is asked for with.
	/// </summary>
	/// <param name="body">The request.</param>
	/// <returns>The settings, or <see langword="null"/> if they can't be read.</returns>
	private static FakeScanSettings? ReadSettings(string body)
	{
		try
		{
			return FakeScanSettings.Read(XDocument.Parse(body));
		}
		catch (XmlException)
		{
			return null;
		}
	}

	/// <summary>
	/// Checks the request's credentials, when the scanner requires them.
	/// </summary>
	/// <param name="request">The HTTP request.</param>
	/// <returns><see langword="true"/> if none are required, or the right ones were sent.</returns>
	private bool IsAuthorized(HttpRequest request)
	{
		if (this.options.RequiredCredentials is not NetworkCredential required)
		{
			return true;
		}

		string expected = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{required.UserName}:{required.Password}"));

		return string.Equals(request.Headers.Authorization.ToString(), expected, StringComparison.Ordinal);
	}

	/// <summary>
	/// Records a request and how it is answered.
	/// </summary>
	/// <param name="context">The HTTP request.</param>
	/// <param name="body">Its body.</param>
	/// <param name="status">The HTTP status.</param>
	/// <param name="settings">The settings it asked for a scan with, or <see langword="null"/>.</param>
	private void Record(HttpContext context, string body, int status, FakeScanSettings? settings = null)
	{
		RecordedScanRequest recorded = new RecordedScanRequest
		{
			Method           = context.Request.Method,
			Path             = context.Request.Path.Value ?? string.Empty,
			Body             = body,
			Settings         = settings,
			HasAuthorization = context.Request.Headers.Authorization.Count > 0,
			HttpStatus       = status
		};

		lock (this.stateLock)
		{
			this.requests.Add(recorded);
		}

		this.options.RequestRecorded?.Invoke(recorded);
	}
}
