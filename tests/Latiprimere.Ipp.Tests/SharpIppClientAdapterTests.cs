using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Latiprimere.Ipp.Connections;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Tests.Connections;
using Latiprimere.Ipp.Tests.Fakes;
using SharpIpp.Exceptions;
using SharpIpp.Models.Requests;
using SharpIpp.Models.Responses;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Ipp.Tests;

public sealed class SharpIppClientAdapterTests
{
	private static readonly Uri PrinterUri = new Uri("ipp://192.0.2.10/ipp/print"); // A printer that can't be reached

	[Fact]
	public async Task GivenAJobAcceptedWithoutSomeSettingsWhenValidatedThenTheirNamesAreReturned()
	{
		// Arrange — as the HP ENVY 5540 answers: successful-ok-ignored-or-substituted-attributes, and the names in the
		// unsupported attributes group, with the out-of-band value "unsupported"
		byte[] response =
		[
			0x01, 0x01, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
			0x01,
			0x47, 0x00, 0x12, .. "attributes-charset"u8, 0x00, 0x05, .. "utf-8"u8,
			0x48, 0x00, 0x1B, .. "attributes-natural-language"u8, 0x00, 0x02, .. "en"u8,
			0x05,
			0x10, 0x00, 0x06, .. "copies"u8, 0x00, 0x00,
			0x10, 0x00, 0x0D, .. "print-quality"u8, 0x00, 0x00,
			0x03
		];

		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", response);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub));

		ValidateJobRequest request = new ValidateJobRequest
		{
			OperationAttributes = new ValidateJobOperationAttributes { PrinterUri = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri) }
		};

		// Act
		IReadOnlyList<string> ignored = await client.ValidateJobAsync(request, IppVendorAttributes.None, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(["copies", "print-quality"], ignored);
	}

	[Fact]
	public async Task GivenConnectTimeoutWhenRequestSentThenThrowsPrinterUnreachableExceptionKeepingTheTimeout()
	{
		// Arrange — what SocketsHttpHandler throws when ConnectTimeout runs out
		TaskCanceledException timeout = new TaskCanceledException
		(
			"The operation was canceled.",
			new TimeoutException("A connection could not be established within the configured ConnectTimeout.")
		);

		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateFailingClient(timeout);

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		PrinterUnreachableException exception = await Assert.ThrowsAsync<PrinterUnreachableException>(request);
		Assert.Contains(SharpIppClientAdapterTests.PrinterUri.ToString(), exception.Message, StringComparison.Ordinal);
		Assert.Same(timeout, exception.InnerException);
		Assert.Null(exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenCancellationWithoutTimeoutWhenRequestSentThenCancellationPassesThrough()
	{
		// Arrange — the caller's own cancellation carries no TimeoutException
		TaskCanceledException cancellation = new TaskCanceledException("The operation was canceled.");
		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateFailingClient(cancellation);

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		TaskCanceledException exception = await Assert.ThrowsAsync<TaskCanceledException>(request);
		Assert.Same(cancellation, exception);
	}

	[Theory]
	[InlineData(HttpRequestError.ConnectionError)]
	[InlineData(HttpRequestError.NameResolutionError)]
	public async Task GivenConnectionThatNeverOpenedWhenRequestSentThenThrowsPrinterUnreachableException(HttpRequestError error)
	{
		// Arrange — what SocketsHttpHandler throws when nothing listens at the address, or its name doesn't resolve
		// (provided by InlineData above)
		HttpRequestException refused = new HttpRequestException
		(
			error,
			"No connection could be made because the target machine actively refused it.",
			new SocketException((int)SocketError.ConnectionRefused)
		);

		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateFailingClient(refused);

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		PrinterUnreachableException exception = await Assert.ThrowsAsync<PrinterUnreachableException>(request);
		Assert.Contains(SharpIppClientAdapterTests.PrinterUri.ToString(), exception.Message, StringComparison.Ordinal);
		Assert.Same(refused, exception.InnerException);
	}

	[Theory]
	[InlineData(HttpRequestError.ResponseEnded)]
	[InlineData(HttpRequestError.Unknown)]
	public async Task GivenFailureOnceConnectedWhenRequestSentThenThrowsPrintExceptionNotPrinterUnreachable(HttpRequestError error)
	{
		// Arrange — a connection that opened, so some of a job may have reached the printer (provided by InlineData
		// above)
		HttpRequestException failure = new HttpRequestException(error, "The response ended prematurely.");
		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateFailingClient(failure);

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(request);
		Assert.Same(failure, exception.InnerException);
	}

	[Theory]
	[InlineData(false, "needs a user name and password")]
	[InlineData(true, "did not accept the user name and password")]
	public async Task GivenHttpUnauthorizedWhenRequestSentThenThrowsPrintAuthenticationException(bool sendsCredentials, string expected)
	{
		// Arrange — sendsCredentials is whether credentials were sent, and expected what the message says (provided
		// by InlineData above). CUPS answers 401 with an HTML page
		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateHtmlClient(HttpStatusCode.Unauthorized, sendsCredentials);

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(request);
		Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
		Assert.Contains(SharpIppClientAdapterTests.PrinterUri.ToString(), exception.Message, StringComparison.Ordinal);
		Assert.Equal(401, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenKerberosSentWhenHttpUnauthorizedThenThrowsPrintAuthenticationExceptionAboutTheTicket()
	{
		// Arrange — cupsd answers 401 when the queue's <Location> doesn't take Kerberos (KB-1)
		byte[] page = Encoding.UTF8.GetBytes("<!DOCTYPE HTML><html><body>Unauthorized</body></html>");
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.Unauthorized, "text/html", page);

		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true), sendsCredentials: false)
		{
			Security = SharpIppClientAdapterTests.CreateCupsKerberosSecurity(new FakeKerberosTokenMaker())
		};

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(request);
		Assert.Contains("did not accept the Kerberos ticket", exception.Message, StringComparison.Ordinal);
		Assert.Contains("AuthType Negotiate", exception.Message, StringComparison.Ordinal);
		Assert.Equal(401, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenKerberosTokenNotMadeWhenRequestSentThenThrowsPrintAuthenticationExceptionWithItsMessage()
	{
		// Arrange — through the handler, as the CUPS print system sends requests
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", SharpIppClientAdapterTests.CreateIppResponse(0));

		Latiprimere.Ipp.Connections.IppConnectionSecurity security = SharpIppClientAdapterTests.CreateCupsKerberosSecurity
		(
			new FakeKerberosTokenMaker(System.Net.Security.NegotiateAuthenticationStatusCode.TargetUnknown)
		);

		HttpClient httpClient = new HttpClient(new Latiprimere.Ipp.Connections.IppConnectionHandler(security, stub), disposeHandler: true);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(httpClient, sendsCredentials: false) { Security = security };

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert — nothing was sent
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(request);
		Assert.Contains("no service principal 'HTTP/", exception.Message, StringComparison.Ordinal);
		Assert.IsType<Latiprimere.Ipp.Connections.KerberosTokenException>(exception.InnerException);
		Assert.Null(stub.LastRequestUri);

		// It names the address the caller gave, as every other message does, not the request's
		Assert.Contains("for 'ipp://", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("http", exception.Message.Replace("HTTP/", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAServerThatAsksOnlyForKerberosWhenItIsOffThenThrowsPrintAuthenticationExceptionNamingTheOption()
	{
		// Arrange — through the handler, as a CUPS print system without CupsOptions.Kerberos sends requests
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.Unauthorized, "text/html", [])
		{
			Challenges = ["Negotiate"]
		};

		Latiprimere.Ipp.Connections.IppConnectionSecurity security = new Latiprimere.Ipp.Connections.IppConnectionSecurity
		{
			KerberosOptionName = "CupsOptions.Kerberos"
		};

		HttpClient httpClient = new HttpClient(new Latiprimere.Ipp.Connections.IppConnectionHandler(security, stub), disposeHandler: true);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(httpClient, sendsCredentials: false) { Security = security };

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert — not that it needs a user name and password
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(request);
		Assert.Contains("asks for a Kerberos ticket", exception.Message, StringComparison.Ordinal);
		Assert.Contains("Set CupsOptions.Kerberos", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("user name and password", exception.Message, StringComparison.Ordinal);
		Assert.Equal(401, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenKerberosOnThatCantNameThePrinterWhenItAsksOnlyForKerberosThenNamesPrinterKerberos()
	{
		// Arrange — direct IPP with shared Kerberos and no principal, to a printer at an IP address, which it can't
		// name: it's sent nothing, and Kerberos is already on
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.Unauthorized, "text/html", [])
		{
			Challenges = ["Negotiate"]
		};

		FakeKerberosTokenMaker maker = new FakeKerberosTokenMaker();

		Latiprimere.Ipp.Connections.IppConnectionSecurity security = new Latiprimere.Ipp.Connections.IppConnectionSecurity
		{
			Kerberos                  = new Latiprimere.Ipp.Connections.KerberosAuthentication(servicePrincipalName: null, credentials: null, maker),
			KerberosOptionName        = "IppNetworkOptions.Kerberos, or PrinterKerberos for this printer,",
			PrinterKerberosOptionName = "IppNetworkOptions.PrinterKerberos"
		};

		HttpClient httpClient = new HttpClient(new Latiprimere.Ipp.Connections.IppConnectionHandler(security, stub), disposeHandler: true);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(httpClient, sendsCredentials: false) { Security = security };

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert — not to set IppNetworkOptions.Kerberos, which is set
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(request);
		Assert.Contains("Kerberos is on", exception.Message, StringComparison.Ordinal);
		Assert.Contains("entry in IppNetworkOptions.PrinterKerberos, with its ServicePrincipalName", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("Set IppNetworkOptions.Kerberos", exception.Message, StringComparison.Ordinal);
		Assert.Equal(0, maker.Calls);
	}

	[Fact]
	public async Task GivenKerberosForAPrinterWhenRefusedOverPlainIppThenThrowsPrintAuthenticationExceptionSayingToUseIpps()
	{
		// Arrange — direct IPP keeps the token to TLS, so none was sent
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.Unauthorized, "text/html", [])
		{
			Challenges = ["Negotiate"]
		};

		FakeKerberosTokenMaker maker = new FakeKerberosTokenMaker();

		Latiprimere.Ipp.Connections.IppConnectionSecurity security = new Latiprimere.Ipp.Connections.IppConnectionSecurity
		{
			SendsCredentialsOnlyOverTls = true,
			KerberosOptionName          = "IppNetworkOptions.Kerberos",
			PrinterKerberos             = new Dictionary<string, Latiprimere.Ipp.Connections.KerberosAuthentication>
			{
				["192.0.2.10:631"] = new Latiprimere.Ipp.Connections.KerberosAuthentication("HTTP/printer.example.com", credentials: null, maker)
			}
		};

		HttpClient httpClient = new HttpClient(new Latiprimere.Ipp.Connections.IppConnectionHandler(security, stub), disposeHandler: true);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(httpClient) { Security = security };

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(request);
		Assert.Contains("only over an encrypted connection", exception.Message, StringComparison.Ordinal);
		Assert.Contains("ipps://", exception.Message, StringComparison.Ordinal);
		Assert.Null(stub.LastAuthorization);
		Assert.Equal(0, maker.Calls);
	}

	[Theory]
	[InlineData(false, "needs a user name and password, sent over an encrypted connection")]
	[InlineData(true, "encryption is turned off")]
	public async Task GivenHttpUpgradeRequiredWhenRequestSentThenThrowsPrintAuthenticationException(bool sendsCredentials, string expected)
	{
		// Arrange — sendsCredentials is whether credentials were sent, and expected what the message says (provided
		// by InlineData above). CUPS answers 426 when it wants TLS before it asks for a password
		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateHtmlClient(HttpStatusCode.UpgradeRequired, sendsCredentials);

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(request);
		Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
		Assert.Equal(426, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenHttpForbiddenWhenRequestSentThenThrowsPrintExceptionSayingTheUserIsNotAllowed()
	{
		// Arrange — CUPS answers 403 to an authenticated user the policy doesn't allow
		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateHtmlClient(HttpStatusCode.Forbidden, sendsCredentials: true);

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert — the credentials were accepted, so asking for others wouldn't help
		PrintException exception = await Assert.ThrowsAsync<PrintException>(request);
		Assert.IsNotType<PrintAuthenticationException>(exception);
		Assert.Contains("does not allow this user", exception.Message, StringComparison.Ordinal);
		Assert.Equal(403, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenIppNotAuthenticatedStatusWhenRequestSentThenThrowsPrintAuthenticationException()
	{
		// Arrange — a printer answering with IPP's own client-error-not-authenticated (0x0402)
		byte[] response = SharpIppClientAdapterTests.CreateIppResponse(0x0402);
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", response);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(request);
		Assert.Equal(0x0402, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenQueryAnsweredAfterResponseTimeoutWhenSentThenThrowsPrintExceptionAboutTheTimeout()
	{
		// Arrange — a printer that takes longer to answer than the response timeout allows
		StubHttpMessageHandler stub = new StubHttpMessageHandler
		(
			HttpStatusCode.OK,
			"application/ipp",
			SharpIppClientAdapterTests.CreateIppResponse(0x0000),
			TimeSpan.FromSeconds(30)
		);

		using SharpIppClientAdapter client = new SharpIppClientAdapter
		(
			new HttpClient(stub, disposeHandler: true),
			sendsCredentials: false,
			TimeSpan.FromMilliseconds(100)
		);

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(request);
		Assert.Contains("did not answer in time", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(null, "Printer cannot print with supplied options.", "Printer cannot print with supplied options.")]
	[InlineData("Paper jam", "Printer cannot print with supplied options.", "Paper jam")]
	[InlineData(null, null, null)]
	public async Task GivenJobAttributesWhenGetJobAttributesThenCupsPrinterStateMessageStandsInForAMissingStateMessage
	(
		string? stateMessage,
		string? printerStateMessage,
		string? expected
	)
	{
		// Arrange — CUPS cancels a job its printer refuses with no job-state-message, saying why in its
		// job-printer-state-message; a printer's own job-state-message wins (provided by InlineData above)
		byte[] answer = SharpIppClientAdapterTests.CreateJobAttributesResponse(stateMessage, printerStateMessage);
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", answer);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		GetJobAttributesRequest request = new GetJobAttributesRequest
		{
			OperationAttributes = new GetJobAttributesOperationAttributes
			{
				PrinterUri          = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri),
				JobId               = new IppValue<int>(2),
				RequestingUserName  = new StringWithLanguage("ann"),
				RequestedAttributes = new IppValue<string[]>(IppRequestedAttributes.JobStatusAttributes)
			}
		};

		// Act
		GetJobAttributesResponse response = await client.GetJobAttributesAsync(request, TestContext.Current.CancellationToken);

		// Assert — the rest is read as SharpIppNext reads it, and job-printer-state-message is asked for
		Assert.Equal(expected, response.JobAttributes?.JobStateMessage?.Value);
		Assert.Equal(JobState.Canceled, response.JobAttributes?.JobState?.Value);
		byte[] body = Assert.IsType<byte[]>(stub.LastRequestBody);
		Assert.True(SharpIppClientAdapterTests.Contains(body, Encoding.ASCII.GetBytes("job-printer-state-message")));
	}

	[Fact]
	public async Task GivenSeveralJobsWhenGetJobsThenEachTakesItsOwnPrinterStateMessageWhenItHasNoStateMessage()
	{
		// Arrange — one group of attributes for each job, as printers answer Get-Jobs (ADR 0070)
		byte[] answer = SharpIppClientAdapterTests.CreateGetJobsResponse
		(
			(3, null, "Printer cannot print with supplied options."),
			(4, "Paper jam", "Something else"),
			(5, null, null)
		);

		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", answer);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		GetJobsRequest request = new GetJobsRequest
		{
			OperationAttributes = new GetJobsOperationAttributes
			{
				PrinterUri          = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri),
				RequestingUserName  = new StringWithLanguage("ann"),
				WhichJobs           = new IppValue<WhichJobs>(WhichJobs.Completed),
				MyJobs              = new IppValue<bool>(true),
				Limit               = new IppValue<int>(10),
				RequestedAttributes = new IppValue<string[]>(IppRequestedAttributes.JobListingAttributes)
			}
		};

		// Act
		GetJobsResponse response = await client.GetJobsAsync(request, TestContext.Current.CancellationToken);

		// Assert
		JobDescriptionAttributes[] jobs = response.JobsAttributes ?? [];
		Assert.Equal([3, 4, 5], jobs.Select(job => job.JobId?.Value ?? 0));
		Assert.Equal("Printer cannot print with supplied options.", jobs[0].JobStateMessage?.Value);
		Assert.Equal("Paper jam", jobs[1].JobStateMessage?.Value);
		Assert.Null(jobs[2].JobStateMessage?.Value);
		byte[] body = Assert.IsType<byte[]>(stub.LastRequestBody);
		Assert.True(SharpIppClientAdapterTests.Contains(body, Encoding.ASCII.GetBytes("which-jobs")));
		Assert.True(SharpIppClientAdapterTests.Contains(body, Encoding.ASCII.GetBytes("completed")));
		Assert.True(SharpIppClientAdapterTests.Contains(body, Encoding.ASCII.GetBytes("my-jobs")));
		Assert.True(SharpIppClientAdapterTests.Contains(body, Encoding.ASCII.GetBytes("limit")));
	}

	[Fact]
	public async Task GivenEmptyQueueWhenGetJobsThenGivesNoJobs()
	{
		// Arrange
		byte[] answer = SharpIppClientAdapterTests.CreateGetJobsResponse();
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", answer);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		GetJobsRequest request = new GetJobsRequest
		{
			OperationAttributes = new GetJobsOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri),
				RequestingUserName = new StringWithLanguage("ann")
			}
		};

		// Act
		GetJobsResponse response = await client.GetJobsAsync(request, TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(response.JobsAttributes ?? []);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenPrinterThatStopsReadingWhenPrintJobSentThenThrowsPrintExceptionAboutTheUpload(bool isSeekable)
	{
		// Arrange — over real TCP, a printer that accepts the connection and then reads nothing, so the upload stops
		// once the network's buffers are full. SharpIppNext writes a seekable document in one write, which Windows
		// reports finished as soon as it has queued it, and a forward-only one in pieces (isSeekable provided by
		// InlineData above)
		using TcpListener printer = new TcpListener(IPAddress.Loopback, 0);
		printer.Start();

		using CancellationTokenSource guard = SharpIppClientAdapterTests.CreateGuard();
		Task<TcpClient> accepted = printer.AcceptTcpClientAsync(guard.Token).AsTask();

		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateStallGuardedClient(TimeSpan.FromSeconds(1));
		byte[] content = new byte[64 * 1024 * 1024];
		using Stream document = isSeekable ? new MemoryStream(content) : new Latiprimere.Testing.Fakes.ForwardOnlyStream(content);
		PrintJobRequest request = SharpIppClientAdapterTests.CreatePrintJobRequest(printer, document);

		// Act
		Func<Task> send = () => client.PrintJobAsync(request, IppVendorAttributes.None, guard.Token);

		// Assert — told it stopped taking the document, and not as a failure to connect, which a Windows queue would
		// answer by printing through the spooler as well
		PrintException exception = await Assert.ThrowsAsync<PrintException>(send);
		Assert.Contains("stopped taking the document", exception.Message, StringComparison.Ordinal);
		Assert.Contains("1 seconds", exception.Message, StringComparison.Ordinal);
		TransferStalledException stall = Assert.IsType<TransferStalledException>(exception.InnerException);
		Assert.False(stall.IsAwaitingResponse);
		Assert.False(IppConnectionErrors.IsConnectFailure(exception));
		Assert.False(guard.IsCancellationRequested);

		using TcpClient connection = await accepted;
	}

	[Fact]
	public async Task GivenPrinterThatNeverAnswersWhenPrintJobSentThenThrowsPrintExceptionAboutTheAnswer()
	{
		// Arrange — over real TCP, a printer that reads the whole request and never answers
		using TcpListener printer = new TcpListener(IPAddress.Loopback, 0);
		printer.Start();

		using CancellationTokenSource guard = SharpIppClientAdapterTests.CreateGuard();
		Task reading = SharpIppClientAdapterTests.ReadWithoutAnsweringAsync(printer, guard.Token);

		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateStallGuardedClient(TimeSpan.FromSeconds(1));
		using Stream document = new MemoryStream(new byte[1024]);
		PrintJobRequest request = SharpIppClientAdapterTests.CreatePrintJobRequest(printer, document);

		// Act
		Func<Task> send = () => client.PrintJobAsync(request, IppVendorAttributes.None, guard.Token);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(send);
		Assert.Contains("did not answer within 1 seconds", exception.Message, StringComparison.Ordinal);
		TransferStalledException stall = Assert.IsType<TransferStalledException>(exception.InnerException);
		Assert.True(stall.IsAwaitingResponse);
		Assert.False(guard.IsCancellationRequested);

		await reading;
	}

	[Fact]
	public async Task GivenPrinterThatStopsPartwayThroughItsAnswerWhenPrintJobSentThenThrowsPrintExceptionAboutTheAnswer()
	{
		// Arrange — over real TCP, a printer that reads the request, sends the answer's headers, then nothing more.
		// Print-Job has no response timeout, so only the stall guard can end it
		using TcpListener printer = new TcpListener(IPAddress.Loopback, 0);
		printer.Start();

		using CancellationTokenSource guard = SharpIppClientAdapterTests.CreateGuard();
		Task answering = SharpIppClientAdapterTests.AnswerHeadersOnlyAsync(printer, guard.Token);

		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateStallGuardedClient(TimeSpan.FromSeconds(1));
		using Stream document = new MemoryStream(new byte[1024]);
		PrintJobRequest request = SharpIppClientAdapterTests.CreatePrintJobRequest(printer, document);

		// Act
		Func<Task> send = () => client.PrintJobAsync(request, IppVendorAttributes.None, guard.Token);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(send);
		Assert.Contains("did not answer within 1 seconds", exception.Message, StringComparison.Ordinal);
		TransferStalledException stall = Assert.IsType<TransferStalledException>(exception.InnerException);
		Assert.True(stall.IsAwaitingResponse);
		Assert.False(guard.IsCancellationRequested);

		await guard.CancelAsync();
		await SharpIppClientAdapterTests.IgnoreCancellationAsync(answering);
	}

	[Fact]
	public async Task GivenCallerCancelsWhileTheAnswerIsReadWhenPrintJobSentThenThrowsOperationCanceledException()
	{
		// Arrange — the answer stops after its headers, and the caller gives up long before the stall timeout
		using TcpListener printer = new TcpListener(IPAddress.Loopback, 0);
		printer.Start();

		using CancellationTokenSource guard = SharpIppClientAdapterTests.CreateGuard();
		Task answering = SharpIppClientAdapterTests.AnswerHeadersOnlyAsync(printer, guard.Token);

		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateStallGuardedClient(TimeSpan.FromHours(1));
		using Stream document = new MemoryStream(new byte[1024]);
		PrintJobRequest request = SharpIppClientAdapterTests.CreatePrintJobRequest(printer, document);
		using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(guard.Token);
		caller.CancelAfter(TimeSpan.FromSeconds(1));

		// Act
		Func<Task> send = () => client.PrintJobAsync(request, IppVendorAttributes.None, caller.Token);

		// Assert — a cancellation, not an answer that couldn't be read
		OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(send);
		Assert.Equal(caller.Token, exception.CancellationToken);
		Assert.False(guard.IsCancellationRequested);

		await guard.CancelAsync();
		await SharpIppClientAdapterTests.IgnoreCancellationAsync(answering);
	}

	[Fact]
	public async Task GivenAnswerThatStopsAfterItsHeadersWhenAttributesAskedThenThrowsPrintExceptionAboutTheTimeout()
	{
		// Arrange — no stall guard, as for CUPS, so the response timeout ends the wait for the body
		using TcpListener printer = new TcpListener(IPAddress.Loopback, 0);
		printer.Start();

		using CancellationTokenSource guard = SharpIppClientAdapterTests.CreateGuard();
		Task answering = SharpIppClientAdapterTests.AnswerHeadersOnlyAsync(printer, guard.Token);

		HttpClient httpClient = IppHttpClientFactory.CreateForTcp(TimeSpan.FromSeconds(10));
		using SharpIppClientAdapter client = new SharpIppClientAdapter(httpClient, sendsCredentials: false, TimeSpan.FromSeconds(1));
		int port = ((IPEndPoint)printer.LocalEndpoint).Port;
		GetPrinterAttributesRequest request = new GetPrinterAttributesRequest
		{
			OperationAttributes = new GetPrinterAttributesOperationAttributes
			{
				PrinterUri = new IppValue<Uri>(new Uri($"ipp://127.0.0.1:{port}/ipp/print"))
			}
		};

		// Act
		Func<Task> send = () => client.GetPrinterAttributesAsync(request, guard.Token);

		// Assert — reported as no answer in time, not as an answer that couldn't be read
		PrintException exception = await Assert.ThrowsAsync<PrintException>(send);
		Assert.Contains("did not answer in time", exception.Message, StringComparison.Ordinal);
		Assert.False(guard.IsCancellationRequested);

		await guard.CancelAsync();
		await SharpIppClientAdapterTests.IgnoreCancellationAsync(answering);
	}

	[Fact]
	public async Task GivenColourTrayAndSizeWhenPrintJobSentThenEncodesThemAsPrintersExpect()
	{
		// Arrange
		StubHttpMessageHandler stub = new StubHttpMessageHandler
		(
			HttpStatusCode.OK,
			"application/ipp",
			SharpIppClientAdapterTests.CreateIppResponse(0x0000)
		);

		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true), sendsCredentials: false);
		using MemoryStream document = new MemoryStream(new byte[] { 0x25, 0x50, 0x44, 0x46 });

		PrintOptions options = new PrintOptions
		{
			ColorMode = ColorMode.Monochrome,
			MediaSize = new MediaSize
			{
				Name              = "iso_a4_210x297mm",
				DisplayName       = "A4",
				WidthMillimeters  = 210,
				HeightMillimeters = 297
			},
			InputTray = new InputTray { Id = "tray-1", Name = "Tray 1" }
		};

		PrintJobRequest request = new PrintJobRequest
		{
			Document              = document,
			OperationAttributes   = new PrintJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri),
				RequestingUserName = new StringWithLanguage("ann")
			},
			JobTemplateAttributes = Latiprimere.Ipp.Mapping.IppJobTemplateMapper.ToJobTemplateAttributes(options)
		};

		// Act
		await client.PrintJobAsync(request, IppVendorAttributes.None, TestContext.Current.CancellationToken);

		// Assert — media-size dimensions must be plain integers (tag 0x21), not ranges (0x33), inside a request
		byte[] body = Assert.IsType<byte[]>(stub.LastRequestBody);
		Assert.True(SharpIppClientAdapterTests.Contains(body, SharpIppClientAdapterTests.EncodeValue(0x44, "print-color-mode", "monochrome")));
		Assert.True(SharpIppClientAdapterTests.Contains(body, SharpIppClientAdapterTests.EncodeMember(0x44, "media-source", Encoding.ASCII.GetBytes("tray-1"))));
		Assert.True(SharpIppClientAdapterTests.Contains(body, SharpIppClientAdapterTests.EncodeMember(0x21, "x-dimension", [0x00, 0x00, 0x52, 0x08])));
		Assert.True(SharpIppClientAdapterTests.Contains(body, SharpIppClientAdapterTests.EncodeMember(0x21, "y-dimension", [0x00, 0x00, 0x74, 0x04])));
	}

	[Fact]
	public async Task GivenVendorAttributesWhenPrintJobSentThenAddsThemToTheirGroupsAndReadsTheJob()
	{
		// Arrange — a printer accepting the job as job 42, pending
		StubHttpMessageHandler stub = new StubHttpMessageHandler
		(
			HttpStatusCode.OK,
			"application/ipp",
			SharpIppClientAdapterTests.CreatePrintJobResponse(42)
		);

		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true), sendsCredentials: false);
		using MemoryStream document = new MemoryStream(new byte[] { 0x25, 0x50, 0x44, 0x46 });

		PrintJobRequest request = new PrintJobRequest
		{
			Document              = document,
			OperationAttributes   = new PrintJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri),
				RequestingUserName = new StringWithLanguage("ann")
			},
			JobTemplateAttributes = new JobTemplateAttributes { Copies = new IppValue<int>(2) }
		};

		IppVendorAttributes vendorAttributes = new IppVendorAttributes
		{
			Operation = [new IppAttribute(Tag.Boolean, "ipp-attribute-fidelity", true)],
			Job       = [new IppAttribute(Tag.Enum, "print-quality", 5)]
		};

		// Act
		PrintJobResponse response = await client.PrintJobAsync(request, vendorAttributes, TestContext.Current.CancellationToken);

		// Assert — fidelity in the operation group (tag 0x01) before the job group (0x02), which keeps copies
		byte[] body = Assert.IsType<byte[]>(stub.LastRequestBody);
		int fidelity = body.AsSpan().IndexOf(SharpIppClientAdapterTests.EncodeAttribute(0x22, "ipp-attribute-fidelity", [0x01]));
		int jobGroup = body.AsSpan().IndexOf(SharpIppClientAdapterTests.EncodeAttribute(0x21, "copies", [0x00, 0x00, 0x00, 0x02]));
		int quality = body.AsSpan().IndexOf(SharpIppClientAdapterTests.EncodeAttribute(0x23, "print-quality", [0x00, 0x00, 0x00, 0x05]));
		Assert.True(fidelity > 0);
		Assert.True(jobGroup > fidelity);
		Assert.True(quality > jobGroup);
		Assert.Equal(0x02, body[jobGroup - 1]);
		Assert.Equal(42, response.JobAttributes?.JobId);
		Assert.Equal(JobState.Pending, response.JobAttributes?.JobState);
		Assert.Equal(new byte[] { 0x25, 0x50, 0x44, 0x46 }, body[^4..]);
	}

	[Fact]
	public async Task GivenVendorAttributesWhenCreateJobSentThenAddsThemToTheirGroupsAndSendsNoDocument()
	{
		// Arrange: a job of several documents is created first, and its documents sent after (ADR 0087)
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", SharpIppClientAdapterTests.CreatePrintJobResponse(42));
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true), sendsCredentials: false);

		CreateJobRequest request = new CreateJobRequest
		{
			OperationAttributes   = new CreateJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri),
				RequestingUserName = new StringWithLanguage("ann")
			},
			JobTemplateAttributes = new JobTemplateAttributes { Copies = new IppValue<int>(2) }
		};

		IppVendorAttributes vendorAttributes = new IppVendorAttributes
		{
			Operation = [new IppAttribute(Tag.Boolean, "ipp-attribute-fidelity", true)],
			Job       = [new IppAttribute(Tag.Enum, "print-quality", 5)]
		};

		// Act
		CreateJobResponse response = await client.CreateJobAsync(request, vendorAttributes, TestContext.Current.CancellationToken);

		// Assert: Create-Job is operation 0x0005
		byte[] body = Assert.IsType<byte[]>(stub.LastRequestBody);
		Assert.Equal(new byte[] { 0x00, 0x05 }, body[2..4]);
		int fidelity = body.AsSpan().IndexOf(SharpIppClientAdapterTests.EncodeAttribute(0x22, "ipp-attribute-fidelity", [0x01]));
		int jobGroup = body.AsSpan().IndexOf(SharpIppClientAdapterTests.EncodeAttribute(0x21, "copies", [0x00, 0x00, 0x00, 0x02]));
		int quality = body.AsSpan().IndexOf(SharpIppClientAdapterTests.EncodeAttribute(0x23, "print-quality", [0x00, 0x00, 0x00, 0x05]));
		Assert.True(fidelity > 0);
		Assert.True(jobGroup > fidelity);
		Assert.True(quality > jobGroup);
		Assert.Equal(0x03, body[^1]);
		Assert.Equal(42, response.JobAttributes?.JobId);
	}

	[Fact]
	public async Task GivenNoVendorAttributesWhenCreateJobSentThenTheJobIsRead()
	{
		// Arrange
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", SharpIppClientAdapterTests.CreatePrintJobResponse(9));
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true), sendsCredentials: false);

		CreateJobRequest request = new CreateJobRequest
		{
			OperationAttributes = new CreateJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri),
				RequestingUserName = new StringWithLanguage("ann")
			}
		};

		// Act
		CreateJobResponse response = await client.CreateJobAsync(request, new IppVendorAttributes(), TestContext.Current.CancellationToken);

		// Assert
		byte[] body = Assert.IsType<byte[]>(stub.LastRequestBody);
		Assert.Equal(new byte[] { 0x00, 0x05 }, body[2..4]);
		Assert.Equal(9, response.JobAttributes?.JobId);
	}

	[Fact]
	public async Task GivenTheLastDocumentWhenSendDocumentSentThenItCarriesTheJobAndTheDocument()
	{
		// Arrange
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", SharpIppClientAdapterTests.CreatePrintJobResponse(42));
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true), sendsCredentials: false);
		using MemoryStream document = new MemoryStream(new byte[] { 0x1B, 0x45, 0x0C });

		SendDocumentRequest request = new SendDocumentRequest
		{
			Document            = document,
			OperationAttributes = new SendDocumentOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri),
				JobId              = new IppValue<int>(42),
				RequestingUserName = new StringWithLanguage("ann"),
				DocumentFormat     = new IppValue<SharpIpp.Protocol.Models.DocumentFormat>(new SharpIpp.Protocol.Models.DocumentFormat("application/octet-stream")),
				LastDocument       = true
			}
		};

		// Act
		SendDocumentResponse response = await client.SendDocumentAsync(request, TestContext.Current.CancellationToken);

		// Assert: Send-Document is operation 0x0006
		byte[] body = Assert.IsType<byte[]>(stub.LastRequestBody);
		Assert.Equal(new byte[] { 0x00, 0x06 }, body[2..4]);
		Assert.True(SharpIppClientAdapterTests.Contains(body, SharpIppClientAdapterTests.EncodeAttribute(0x21, "job-id", [0x00, 0x00, 0x00, 0x2A])));
		Assert.True(SharpIppClientAdapterTests.Contains(body, SharpIppClientAdapterTests.EncodeAttribute(0x22, "last-document", [0x01])));
		Assert.Equal(new byte[] { 0x1B, 0x45, 0x0C }, body[^3..]);
		Assert.Equal(42, response.JobAttributes?.JobId);
	}

	[Fact]
	public async Task GivenADocumentPasswordWhenPrintJobSentThenItIsAnOctetStringOfItsUtf8Bytes()
	{
		// Arrange: a password with a character outside ASCII, as PWG 5100.13 sends passwords as octets (ADR 0054).
		// SharpIppNext writes a string value as ASCII, which would turn the character into '?', so bytes are given
		StubHttpMessageHandler stub = new StubHttpMessageHandler
		(
			HttpStatusCode.OK,
			"application/ipp",
			SharpIppClientAdapterTests.CreatePrintJobResponse(7)
		);

		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true), sendsCredentials: false);
		using MemoryStream document = new MemoryStream(new byte[] { 0x25, 0x50, 0x44, 0x46 });

		PrintJobRequest request = new PrintJobRequest
		{
			Document            = document,
			OperationAttributes = new PrintJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri),
				RequestingUserName = new StringWithLanguage("ann")
			}
		};

		IppVendorAttributes vendorAttributes = new IppVendorAttributes
		{
			Operation = [new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, "document-password", Encoding.UTF8.GetBytes("pass\u00e9"))]
		};

		// Act
		await client.PrintJobAsync(request, vendorAttributes, TestContext.Current.CancellationToken);

		// Assert: tag 0x30, octetString, holding the UTF-8 bytes
		byte[] body = Assert.IsType<byte[]>(stub.LastRequestBody);
		byte[] expected = SharpIppClientAdapterTests.EncodeAttribute(0x30, "document-password", Encoding.UTF8.GetBytes("pass\u00e9"));
		Assert.True(body.AsSpan().IndexOf(expected) > 0);
	}

	[Fact]
	public async Task GivenVendorAttributesRefusedByPrinterWhenPrintJobSentThenThrowsPrintExceptionWithTheStatus()
	{
		// Arrange — client-error-attributes-or-values-not-supported (0x040B)
		StubHttpMessageHandler stub = new StubHttpMessageHandler
		(
			HttpStatusCode.OK,
			"application/ipp",
			SharpIppClientAdapterTests.CreateIppResponse(0x040B)
		);

		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true), sendsCredentials: false);
		using MemoryStream document = new MemoryStream(new byte[] { 0x25, 0x50, 0x44, 0x46 });

		PrintJobRequest request = new PrintJobRequest
		{
			Document            = document,
			OperationAttributes = new PrintJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri),
				RequestingUserName = new StringWithLanguage("ann")
			}
		};

		IppVendorAttributes vendorAttributes = new IppVendorAttributes { Job = [new IppAttribute(Tag.Enum, "print-quality", 99)] };

		// Act
		Func<Task> send = () => client.PrintJobAsync(request, vendorAttributes, TestContext.Current.CancellationToken);

		// Assert — the same as for a typed request
		PrintException exception = await Assert.ThrowsAsync<PrintException>(send);
		Assert.Equal(0x040B, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenSizeWithoutTrayWhenPrintJobSentThenEncodesMediaKeyword()
	{
		// Arrange
		StubHttpMessageHandler stub = new StubHttpMessageHandler
		(
			HttpStatusCode.OK,
			"application/ipp",
			SharpIppClientAdapterTests.CreateIppResponse(0x0000)
		);

		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true), sendsCredentials: false);
		using MemoryStream document = new MemoryStream(new byte[] { 0x25, 0x50, 0x44, 0x46 });

		PrintOptions options = new PrintOptions
		{
			MediaSize = new MediaSize
			{
				Name              = "na_letter_8.5x11in",
				DisplayName       = "Letter",
				WidthMillimeters  = 215.9,
				HeightMillimeters = 279.4
			}
		};

		PrintJobRequest request = new PrintJobRequest
		{
			Document              = document,
			OperationAttributes   = new PrintJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri),
				RequestingUserName = new StringWithLanguage("ann")
			},
			JobTemplateAttributes = Latiprimere.Ipp.Mapping.IppJobTemplateMapper.ToJobTemplateAttributes(options)
		};

		// Act
		await client.PrintJobAsync(request, IppVendorAttributes.None, TestContext.Current.CancellationToken);

		// Assert
		byte[] body = Assert.IsType<byte[]>(stub.LastRequestBody);
		Assert.True(SharpIppClientAdapterTests.Contains(body, SharpIppClientAdapterTests.EncodeValue(0x44, "media", "na_letter_8.5x11in")));
		Assert.False(SharpIppClientAdapterTests.Contains(body, Encoding.ASCII.GetBytes("media-col")));
	}

	[Fact]
	public async Task GivenPrintJobTakingLongerThanResponseTimeoutWhenSentThenWaitsForTheAnswer()
	{
		// Arrange — uploading a document can take far longer than a query, so Print-Job has no response timeout
		StubHttpMessageHandler stub = new StubHttpMessageHandler
		(
			HttpStatusCode.OK,
			"application/ipp",
			SharpIppClientAdapterTests.CreateIppResponse(0x0000),
			TimeSpan.FromMilliseconds(500)
		);

		using SharpIppClientAdapter client = new SharpIppClientAdapter
		(
			new HttpClient(stub, disposeHandler: true),
			sendsCredentials: false,
			TimeSpan.FromMilliseconds(100)
		);

		using MemoryStream document = new MemoryStream(new byte[] { 0x25, 0x50, 0x44, 0x46 });

		PrintJobRequest request = new PrintJobRequest
		{
			Document            = document,
			OperationAttributes = new PrintJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(SharpIppClientAdapterTests.PrinterUri),
				RequestingUserName = new StringWithLanguage("ann")
			}
		};

		// Act
		PrintJobResponse response = await client.PrintJobAsync(request, IppVendorAttributes.None, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.SuccessfulOk, response.StatusCode);
	}

	[Fact]
	public async Task GivenNoDefaultDestinationWhenCupsDefaultPrinterRequestedThenReturnsNull()
	{
		// Arrange — CUPS answers CUPS-Get-Default with client-error-not-found (0x0406) when no default is set, as on a
		// Mac with no printer chosen as default
		byte[] response = SharpIppClientAdapterTests.CreateIppResponse(0x0406);
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", response);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		// Act
		string? name = await client.GetCupsDefaultPrinterNameAsync
		(
			new Uri("ipp://printserver:631/"),
			"ann",
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Null(name);
	}

	[Fact]
	public async Task GivenNoQueuesWhenCupsPrintersRequestedThenReturnsNone()
	{
		// Arrange — CUPS answers CUPS-Get-Printers with client-error-not-found (0x0406), "No destinations added.", when
		// it has no queues, as on a new Mac
		byte[] response = SharpIppClientAdapterTests.CreateIppResponse(0x0406);
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", response);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		// Act
		CUPSGetPrintersResponse printers = await client.GetCupsPrintersAsync(SharpIppClientAdapterTests.CreateCupsPrintersRequest(), TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(printers.PrintersAttributes ?? []);
	}

	[Theory]
	[InlineData(0x0400)]
	[InlineData(0x0403)]
	[InlineData(0x0500)]
	public async Task GivenOtherErrorStatusWhenCupsPrintersRequestedThenThrowsPrintException(int statusCode)
	{
		// Arrange — statusCode is client-error-bad-request, client-error-forbidden or server-error-internal-error
		// (provided by InlineData above): only not-found means "no queues"
		byte[] response = SharpIppClientAdapterTests.CreateIppResponse((short)statusCode);
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", response);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		// Act
		Func<Task> request = () => client.GetCupsPrintersAsync(SharpIppClientAdapterTests.CreateCupsPrintersRequest(), TestContext.Current.CancellationToken);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(request);
		Assert.Equal(statusCode, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenOtherErrorStatusWhenCupsDefaultPrinterRequestedThenThrowsPrintException()
	{
		// Arrange — client-error-bad-request (0x0400): only not-found means "no default"
		byte[] response = SharpIppClientAdapterTests.CreateIppResponse(0x0400);
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", response);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		// Act
		Func<Task> request = () => client.GetCupsDefaultPrinterNameAsync
		(
			new Uri("ipp://printserver:631/"),
			"ann",
			TestContext.Current.CancellationToken
		);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(request);
		Assert.Equal(0x0400, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenTlsHandshakeFailureWhenRequestSentThenThrowsPrintExceptionAboutTheCertificate()
	{
		// Arrange — what SocketsHttpHandler throws when the server's certificate isn't trusted
		HttpRequestException handshakeFailure = new HttpRequestException
		(
			HttpRequestError.SecureConnectionError,
			"The SSL connection could not be established, see inner exception.",
			new AuthenticationException("The remote certificate is invalid because of errors in the certificate chain: UntrustedRoot")
		);

		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateFailingClient(handshakeFailure);

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(request);
		Assert.Contains("encrypted connection", exception.Message, StringComparison.Ordinal);
		Assert.Contains("certificate", exception.Message, StringComparison.Ordinal);
		Assert.Same(handshakeFailure, exception.InnerException);
	}

	[Fact]
	public async Task GivenPrinterCertificateRefusedWhenRequestSentThenThrowsPrintCertificateExceptionWithItsFingerprint()
	{
		// Arrange — the trust refused the printer's self-signed certificate, so the handshake failed
		using X509Certificate2 certificate = IppCertificateTrustTests.CreateCertificate();
		CertificateTrust trust = new CertificateTrust([], callback: null);
		_ = trust.Validate(new object(), SharpIppClientAdapterTests.PrinterUri.Host, certificate, null, SslPolicyErrors.RemoteCertificateChainErrors);

		HttpRequestException handshakeFailure = new HttpRequestException
		(
			HttpRequestError.SecureConnectionError,
			"The SSL connection could not be established, see inner exception.",
			new AuthenticationException("The remote certificate was rejected by the provided RemoteCertificateValidationCallback.")
		);

		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(new FailingHttpMessageHandler(handshakeFailure), disposeHandler: true))
		{
			CertificateTrust = trust
		};

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		PrintCertificateException exception = await Assert.ThrowsAsync<PrintCertificateException>(request);
		Assert.Equal(CertificateTrust.GetFingerprint(certificate), exception.CertificateFingerprint);
		Assert.Equal(SharpIppClientAdapterTests.PrinterUri, exception.PrinterUri);
		Assert.Contains(exception.CertificateFingerprint!, exception.Message, StringComparison.Ordinal);
		Assert.Same(handshakeFailure, exception.InnerException);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenDefaultDestinationWhenCupsDefaultPrinterRequestedThenReturnsItsName(bool withLanguage)
	{
		// Arrange — withLanguage is whether CUPS sends the name as nameWithLanguage (0x36) rather than
		// nameWithoutLanguage (0x42) (provided by InlineData above)
		byte[] response = withLanguage
			? SharpIppClientAdapterTests.CreateIppResponse(0, 0x36, SharpIppClientAdapterTests.EncodeWithLanguage("en", "Office"))
			: SharpIppClientAdapterTests.CreateIppResponse(0, 0x42, Encoding.ASCII.GetBytes("Office"));

		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", response);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		// Act
		string? name = await client.GetCupsDefaultPrinterNameAsync
		(
			new Uri("ipp://printserver:631/"),
			"ann",
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal("Office", name);
	}

	[Fact]
	public async Task GivenSuccessWithoutPrinterNameWhenCupsDefaultPrinterRequestedThenReturnsNull()
	{
		// Arrange — successful-ok, but no printer attributes
		byte[] response = SharpIppClientAdapterTests.CreateIppResponse(0);
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", response);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		// Act
		string? name = await client.GetCupsDefaultPrinterNameAsync
		(
			new Uri("ipp://printserver:631/"),
			"ann",
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Null(name);
	}

	[Theory]
	[InlineData(new byte[] { 1, 1, 0 })]
	[InlineData(new byte[] { 1, 1, 0, 0, 0, 0, 0, 1, 0x01, 0x47, 0, 50 })]
	public async Task GivenMalformedIppAnswerWhenRequestSentThenThrowsPrintExceptionNamingThePrinter(byte[] response)
	{
		// Arrange — response ends partway through its header, or through an attribute name (provided by InlineData
		// above). A PrintException lets the catalog skip the print system instead of failing (ADR 0008)
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", response);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert — no IPP status to report, so none is named
		PrintException exception = await Assert.ThrowsAsync<PrintException>(request);
		Assert.Contains("can't read", exception.Message, StringComparison.Ordinal);
		Assert.Contains(SharpIppClientAdapterTests.PrinterUri.ToString(), exception.Message, StringComparison.Ordinal);
		Assert.Null(exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenWebPageAnswerWhenRequestSentThenThrowsPrintExceptionSayingTheAddressIsNotIpp()
	{
		// Arrange — a URI that points at a printer's or CUPS's web interface, which answers 200 with HTML
		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateHtmlClient(HttpStatusCode.OK, sendsCredentials: false);

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert — says where to look, rather than reporting an IPP status the page never sent
		PrintException exception = await Assert.ThrowsAsync<PrintException>(request);
		Assert.Contains("not with IPP", exception.Message, StringComparison.Ordinal);
		Assert.Contains("web interface", exception.Message, StringComparison.Ordinal);
		Assert.Contains(SharpIppClientAdapterTests.PrinterUri.ToString(), exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("IPP status", exception.Message, StringComparison.Ordinal);
		Assert.Null(exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenHttpUnauthorizedWithIppBodyWhenRequestSentThenThrowsPrintAuthenticationException()
	{
		// Arrange — a refusal that comes with an IPP body, which SharpIppNext decodes before throwing
		byte[] response = SharpIppClientAdapterTests.CreateIppResponse(0x0402);
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.Unauthorized, "application/ipp", response);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert — reported by its HTTP status, as an HTML refusal would be
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(request);
		Assert.Equal(401, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenIppNotAuthorizedStatusWhenRequestSentThenThrowsPrintExceptionSayingTheUserIsNotAllowed()
	{
		// Arrange — a printer answering with IPP's own client-error-not-authorized (0x0403)
		byte[] response = SharpIppClientAdapterTests.CreateIppResponse(0x0403);
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", response);
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert — the user is known but not allowed, so asking for other credentials wouldn't help
		PrintException exception = await Assert.ThrowsAsync<PrintException>(request);
		Assert.IsNotType<PrintAuthenticationException>(exception);
		Assert.Contains("does not allow this user", exception.Message, StringComparison.Ordinal);
		Assert.Equal(0x0403, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenRequestRefusedWithIppRequestExceptionWhenSentThenThrowsPrintExceptionWithItsStatus()
	{
		// Arrange — SharpIppNext's exception for a request refused before or while it was sent
		IppRequestException refusal = new IppRequestException
		(
			"Refused.",
			new IppRequestMessage(),
			IppStatusCode.ClientErrorDocumentFormatNotSupported
		);

		using SharpIppClientAdapter client = SharpIppClientAdapterTests.CreateFailingClient(refusal);

		// Act
		Func<Task> request = () => SharpIppClientAdapterTests.GetAttributesAsync(client);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(request);
		Assert.Equal((int)IppStatusCode.ClientErrorDocumentFormatNotSupported, exception.NativeErrorCode);
		Assert.Same(refusal, exception.InnerException);
	}

	/// <summary>
	/// Encodes an attribute with a single string value: value tag, name length and name, value length and value.
	/// </summary>
	/// <param name="tag">The value tag, such as 0x44 for a keyword.</param>
	/// <param name="name">The attribute name.</param>
	/// <param name="value">The value.</param>
	/// <returns>The encoded attribute.</returns>
	private static byte[] EncodeValue(byte tag, string name, string value)
	{
		using MemoryStream stream = new MemoryStream();
		using BinaryWriter writer = new BinaryWriter(stream);
		SharpIppClientAdapterTests.WriteAttribute(writer, tag, name, value);
		writer.Flush();

		return stream.ToArray();
	}

	/// <summary>
	/// Encodes an attribute with one value: value tag, name length and name, value length and value.
	/// </summary>
	/// <param name="tag">The value tag.</param>
	/// <param name="name">The attribute name.</param>
	/// <param name="value">The encoded value.</param>
	/// <returns>The encoded attribute.</returns>
	private static byte[] EncodeAttribute(byte tag, string name, byte[] value)
	{
		using MemoryStream stream = new MemoryStream();
		using BinaryWriter writer = new BinaryWriter(stream);
		SharpIppClientAdapterTests.WriteAttribute(writer, tag, name, value);
		writer.Flush();

		return stream.ToArray();
	}

	/// <summary>
	/// Creates a successful Print-Job response for a pending job.
	/// </summary>
	/// <param name="jobId">The job's ID.</param>
	/// <returns>The encoded response.</returns>
	private static byte[] CreatePrintJobResponse(int jobId)
	{
		using MemoryStream stream = new MemoryStream();
		using BinaryWriter writer = new BinaryWriter(stream);

		// Version 1.1, successful-ok, request ID 1
		writer.Write(new byte[] { 0x01, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01 });
		writer.Write((byte)0x01);
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x47, "attributes-charset", "utf-8");
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x48, "attributes-natural-language", "en");
		writer.Write((byte)0x02);
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x21, "job-id", [0x00, 0x00, (byte)(jobId >> 8), (byte)jobId]);
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x23, "job-state", [0x00, 0x00, 0x00, 0x03]);
		writer.Write((byte)0x03);
		writer.Flush();

		return stream.ToArray();
	}

	/// <summary>
	/// Creates a Get-Jobs response, with one group of attributes for each job.
	/// </summary>
	/// <param name="jobs">Each job's <c>job-id</c>, <c>job-state-message</c> and <c>job-printer-state-message</c>,
	/// either message <see langword="null"/> for none.</param>
	/// <returns>The encoded response.</returns>
	private static byte[] CreateGetJobsResponse(params (int Id, string? StateMessage, string? PrinterStateMessage)[] jobs)
	{
		using MemoryStream stream = new MemoryStream();
		using BinaryWriter writer = new BinaryWriter(stream);

		// Version 1.1, successful-ok, request ID 1
		writer.Write(new byte[] { 0x01, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01 });
		writer.Write((byte)0x01);
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x47, "attributes-charset", "utf-8");
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x48, "attributes-natural-language", "en");

		foreach ((int id, string? stateMessage, string? printerStateMessage) in jobs)
		{
			writer.Write((byte)0x02);
			SharpIppClientAdapterTests.WriteAttribute(writer, 0x21, "job-id", [0x00, 0x00, 0x00, (byte)id]);
			SharpIppClientAdapterTests.WriteAttribute(writer, 0x23, "job-state", [0x00, 0x00, 0x00, 0x07]);

			if (stateMessage is not null)
			{
				SharpIppClientAdapterTests.WriteAttribute(writer, 0x41, "job-state-message", stateMessage);
			}

			if (printerStateMessage is not null)
			{
				SharpIppClientAdapterTests.WriteAttribute(writer, 0x41, "job-printer-state-message", printerStateMessage);
			}
		}

		writer.Write((byte)0x03);
		writer.Flush();

		return stream.ToArray();
	}

	/// <summary>
	/// Creates a Get-Job-Attributes response for a cancelled job, as CUPS answers one.
	/// </summary>
	/// <param name="stateMessage">Its <c>job-state-message</c>, or <see langword="null"/> for none.</param>
	/// <param name="printerStateMessage">Its <c>job-printer-state-message</c>, or <see langword="null"/> for none.</param>
	/// <returns>The encoded response.</returns>
	private static byte[] CreateJobAttributesResponse(string? stateMessage, string? printerStateMessage)
	{
		using MemoryStream stream = new MemoryStream();
		using BinaryWriter writer = new BinaryWriter(stream);

		// Version 1.1, successful-ok, request ID 1
		writer.Write(new byte[] { 0x01, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01 });
		writer.Write((byte)0x01);
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x47, "attributes-charset", "utf-8");
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x48, "attributes-natural-language", "en");
		writer.Write((byte)0x02);
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x21, "job-id", [0x00, 0x00, 0x00, 0x02]);
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x23, "job-state", [0x00, 0x00, 0x00, 0x07]);
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x44, "job-state-reasons", "processing-to-stop-point");

		if (stateMessage is not null)
		{
			SharpIppClientAdapterTests.WriteAttribute(writer, 0x41, "job-state-message", stateMessage);
		}

		if (printerStateMessage is not null)
		{
			SharpIppClientAdapterTests.WriteAttribute(writer, 0x41, "job-printer-state-message", printerStateMessage);
		}

		writer.Write((byte)0x03);
		writer.Flush();

		return stream.ToArray();
	}

	/// <summary>
	/// Encodes a collection member as RFC 8010 does: a <c>memberAttrName</c> (tag 0x4A, no name, the member's name as
	/// its value), then the member's value with no name.
	/// </summary>
	/// <param name="tag">The member value's tag.</param>
	/// <param name="name">The member's name.</param>
	/// <param name="value">The member's encoded value.</param>
	/// <returns>The encoded member.</returns>
	private static byte[] EncodeMember(byte tag, string name, byte[] value)
	{
		using MemoryStream stream = new MemoryStream();
		using BinaryWriter writer = new BinaryWriter(stream);
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x4A, string.Empty, Encoding.ASCII.GetBytes(name));
		SharpIppClientAdapterTests.WriteAttribute(writer, tag, string.Empty, value);
		writer.Flush();

		return stream.ToArray();
	}

	/// <summary>
	/// Checks whether a byte sequence appears in a buffer.
	/// </summary>
	/// <param name="buffer">The buffer.</param>
	/// <param name="sequence">The sequence.</param>
	/// <returns>Whether it appears.</returns>
	private static bool Contains(byte[] buffer, byte[] sequence)
	{
		return buffer.AsSpan().IndexOf(sequence) >= 0;
	}

	/// <summary>
	/// Creates an adapter whose every request is answered with an HTML page and the given status, as CUPS refuses
	/// requests.
	/// </summary>
	/// <param name="statusCode">The HTTP status.</param>
	/// <param name="sendsCredentials">Whether the adapter is told credentials are sent.</param>
	/// <returns>The adapter. The caller disposes it.</returns>
	private static SharpIppClientAdapter CreateHtmlClient(HttpStatusCode statusCode, bool sendsCredentials)
	{
		byte[] page = Encoding.UTF8.GetBytes("<!DOCTYPE HTML><html><body>Refused</body></html>");
		StubHttpMessageHandler stub = new StubHttpMessageHandler(statusCode, "text/html", page);

		return new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true), sendsCredentials);
	}

	/// <summary>
	/// Creates a request for a CUPS server's queues.
	/// </summary>
	/// <returns>The request.</returns>
	private static CUPSGetPrintersRequest CreateCupsPrintersRequest()
	{
		return new CUPSGetPrintersRequest
		{
			OperationAttributes = new CUPSGetPrintersOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(new Uri("ipp://printserver:631/")),
				RequestingUserName = new StringWithLanguage("ann")
			}
		};
	}

	/// <summary>
	/// Creates an IPP response with the given status and only the required operation attributes.
	/// </summary>
	/// <param name="statusCode">The IPP status code.</param>
	/// <returns>The encoded response.</returns>
	private static byte[] CreateIppResponse(short statusCode)
	{
		return SharpIppClientAdapterTests.CreateIppResponse(statusCode, printerNameTag: 0, printerName: null);
	}

	/// <summary>
	/// Creates an IPP response with the given status, the required operation attributes and, optionally, a printer
	/// attributes group holding <c>printer-name</c>, as CUPS answers CUPS-Get-Default.
	/// </summary>
	/// <param name="statusCode">The IPP status code.</param>
	/// <param name="printerNameTag">The value tag of <c>printer-name</c>.</param>
	/// <param name="printerName">The encoded value of <c>printer-name</c>, or <see langword="null"/> for no printer
	/// attributes group.</param>
	/// <returns>The encoded response.</returns>
	private static byte[] CreateIppResponse(short statusCode, byte printerNameTag, byte[]? printerName)
	{
		using MemoryStream stream = new MemoryStream();
		using BinaryWriter writer = new BinaryWriter(stream);

		// Version 1.1, status, request ID 1
		writer.Write(new byte[] { 1, 1 });
		SharpIppClientAdapterTests.WriteBigEndian(writer, statusCode);
		writer.Write(new byte[] { 0, 0, 0, 1 });

		// Operation attributes: charset and natural language
		writer.Write((byte)0x01);
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x47, "attributes-charset", "utf-8");
		SharpIppClientAdapterTests.WriteAttribute(writer, 0x48, "attributes-natural-language", "en");

		// Printer attributes, if any, then the end tag
		if (printerName is not null)
		{
			writer.Write((byte)0x04);
			SharpIppClientAdapterTests.WriteAttribute(writer, printerNameTag, "printer-name", printerName);
		}

		writer.Write((byte)0x03);
		writer.Flush();

		return stream.ToArray();
	}

	/// <summary>
	/// Encodes a text value with its language, as IPP's <c>nameWithLanguage</c> and <c>textWithLanguage</c> carry it.
	/// </summary>
	/// <param name="language">The natural language.</param>
	/// <param name="text">The text.</param>
	/// <returns>The encoded value.</returns>
	private static byte[] EncodeWithLanguage(string language, string text)
	{
		using MemoryStream stream = new MemoryStream();
		using BinaryWriter writer = new BinaryWriter(stream);

		SharpIppClientAdapterTests.WriteBigEndian(writer, (short)language.Length);
		writer.Write(Encoding.ASCII.GetBytes(language));
		SharpIppClientAdapterTests.WriteBigEndian(writer, (short)text.Length);
		writer.Write(Encoding.ASCII.GetBytes(text));
		writer.Flush();

		return stream.ToArray();
	}

	/// <summary>
	/// Writes one IPP attribute with a single text value.
	/// </summary>
	/// <param name="writer">The writer.</param>
	/// <param name="tag">The value tag.</param>
	/// <param name="name">The attribute name.</param>
	/// <param name="value">The value.</param>
	private static void WriteAttribute(BinaryWriter writer, byte tag, string name, string value)
	{
		SharpIppClientAdapterTests.WriteAttribute(writer, tag, name, Encoding.ASCII.GetBytes(value));
	}

	/// <summary>
	/// Writes one IPP attribute with a single encoded value.
	/// </summary>
	/// <param name="writer">The writer.</param>
	/// <param name="tag">The value tag.</param>
	/// <param name="name">The attribute name.</param>
	/// <param name="value">The encoded value.</param>
	private static void WriteAttribute(BinaryWriter writer, byte tag, string name, byte[] value)
	{
		writer.Write(tag);
		SharpIppClientAdapterTests.WriteBigEndian(writer, (short)name.Length);
		writer.Write(Encoding.ASCII.GetBytes(name));
		SharpIppClientAdapterTests.WriteBigEndian(writer, (short)value.Length);
		writer.Write(value);
	}

	/// <summary>
	/// Writes a 16-bit value in network byte order, as IPP encodes them.
	/// </summary>
	/// <param name="writer">The writer.</param>
	/// <param name="value">The value.</param>
	private static void WriteBigEndian(BinaryWriter writer, short value)
	{
		writer.Write((byte)((value >> 8) & 0xFF));
		writer.Write((byte)(value & 0xFF));
	}

	/// <summary>
	/// Creates an adapter over real TCP whose uploads have the given stall timeout.
	/// </summary>
	/// <param name="uploadStallTimeout">The stall timeout.</param>
	/// <returns>The adapter. The caller disposes it.</returns>
	private static SharpIppClientAdapter CreateStallGuardedClient(TimeSpan uploadStallTimeout)
	{
		HttpClient httpClient = IppHttpClientFactory.CreateForTcp(TimeSpan.FromSeconds(10), IppConnectionSecurity.None, uploadStallTimeout);

		return new SharpIppClientAdapter(httpClient);
	}

	/// <summary>
	/// Creates a Print-Job request for a printer listening on the loopback address.
	/// </summary>
	/// <param name="printer">The printer's listener.</param>
	/// <param name="document">The document.</param>
	/// <returns>The request.</returns>
	private static PrintJobRequest CreatePrintJobRequest(TcpListener printer, Stream document)
	{
		int port = ((IPEndPoint)printer.LocalEndpoint).Port;

		return new PrintJobRequest
		{
			Document            = document,
			OperationAttributes = new PrintJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(new Uri($"ipp://127.0.0.1:{port}/ipp/print")),
				RequestingUserName = new StringWithLanguage("ann")
			}
		};
	}

	/// <summary>
	/// Accepts one connection and reads everything sent on it, never answering, until the client gives up.
	/// </summary>
	/// <param name="printer">The printer's listener.</param>
	/// <param name="cancellationToken">A token that ends the reading.</param>
	/// <returns>A task that completes when the client closes the connection.</returns>
	private static async Task ReadWithoutAnsweringAsync(TcpListener printer, CancellationToken cancellationToken)
	{
		using TcpClient connection = await printer.AcceptTcpClientAsync(cancellationToken);
		NetworkStream stream = connection.GetStream();
		byte[] buffer = new byte[16 * 1024];

		try
		{
			while (await stream.ReadAsync(buffer, cancellationToken) > 0)
			{
				// Read and drop it, as a printer that has taken the job but won't say so
			}
		}
		catch (IOException)
		{
			// The client reset the connection when it gave up
		}
	}

	/// <summary>
	/// Accepts one connection, reads the request until the client pauses, then sends the headers of an IPP answer
	/// promising a body that never comes, keeping the connection open until cancelled.
	/// </summary>
	/// <param name="printer">The printer's listener.</param>
	/// <param name="cancellationToken">A token that ends the answering.</param>
	/// <returns>A task that completes when cancelled or the client closes the connection.</returns>
	private static async Task AnswerHeadersOnlyAsync(TcpListener printer, CancellationToken cancellationToken)
	{
		using TcpClient connection = await printer.AcceptTcpClientAsync(cancellationToken);
		NetworkStream stream = connection.GetStream();
		byte[] buffer = new byte[16 * 1024];
		bool hasRead = false;

		// The whole request, which ends when the client stops sending for a moment
		while (true)
		{
			using CancellationTokenSource pause = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			pause.CancelAfter(hasRead ? TimeSpan.FromMilliseconds(300) : TimeSpan.FromSeconds(20));

			try
			{
				if (await stream.ReadAsync(buffer, pause.Token) == 0)
				{
					return;
				}

				hasRead = true;
			}
			catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
			{
				break;
			}
		}

		byte[] headers = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/ipp\r\nContent-Length: 100\r\n\r\n");

		try
		{
			await stream.WriteAsync(headers, cancellationToken);
			await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
		}
		catch (IOException)
		{
			// The client reset the connection when it gave up
		}
	}

	/// <summary>
	/// Waits for a task that ends with a cancellation once its work is no longer needed.
	/// </summary>
	/// <param name="task">The task.</param>
	/// <returns>A task that completes when it has.</returns>
	private static async Task IgnoreCancellationAsync(Task task)
	{
		try
		{
			await task;
		}
		catch (OperationCanceledException)
		{
			// As expected
		}
	}

	/// <summary>
	/// Creates a token that ends a test with a cancellation, rather than letting it hang, if a stall is missed.
	/// </summary>
	/// <returns>The token's source.</returns>
	private static CancellationTokenSource CreateGuard()
	{
		CancellationTokenSource guard = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		guard.CancelAfter(TimeSpan.FromSeconds(30));

		return guard;
	}

	/// <summary>
	/// Creates an adapter whose every request fails with the given exception.
	/// </summary>
	/// <param name="failure">The exception the HTTP handler throws.</param>
	/// <returns>The adapter. The caller disposes it.</returns>
	private static SharpIppClientAdapter CreateFailingClient(Exception failure)
	{
		HttpClient httpClient = new HttpClient(new FailingHttpMessageHandler(failure), disposeHandler: true);

		return new SharpIppClientAdapter(httpClient);
	}

	/// <summary>
	/// Asks the printer for its attributes through the adapter.
	/// </summary>
	/// <param name="client">The adapter.</param>
	/// <returns>The printer's attributes, if the request succeeds.</returns>
	private static Task<PrinterDescriptionAttributes?> GetAttributesAsync(SharpIppClientAdapter client)
	{
		return SharpIppClientAdapterTests.GetAttributesCoreAsync(client);
	}

	/// <summary>
	/// Creates the security a CUPS print system has with Kerberos: TLS, and a token with every request, for the
	/// server <see cref="PrinterUri"/> is on, whose principal is named as an IP address has none of its own.
	/// </summary>
	/// <param name="maker">Makes the tokens.</param>
	/// <returns>The security.</returns>
	private static Latiprimere.Ipp.Connections.IppConnectionSecurity CreateCupsKerberosSecurity(FakeKerberosTokenMaker maker)
	{
		return new Latiprimere.Ipp.Connections.IppConnectionSecurity
		{
			UseTls             = true,
			Kerberos           = new Latiprimere.Ipp.Connections.KerberosAuthentication("HTTP/cups.example.com", credentials: null, maker),
			KerberosOptionName = "CupsOptions.Kerberos"
		};
	}

	/// <summary>
	/// Asks for the printer's name, as a lookup does.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <returns>A task that completes with the attributes.</returns>
	private static Task<PrinterDescriptionAttributes?> GetAttributesCoreAsync(SharpIppClientAdapter client)
	{
		IppPrintContext context = new IppPrintContextBuilder().WithClient(client).Build();

		return IppPrinterQueries.GetAttributesAsync
		(
			context,
			SharpIppClientAdapterTests.PrinterUri,
			new[] { "printer-name" },
			TestContext.Current.CancellationToken
		);
	}
}
