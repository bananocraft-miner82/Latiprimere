using System.Net;
using Latiprimere.Ipp.Connections;
using Latiprimere.Ipp.Tests.Fakes;
using SharpIpp.Models.Requests;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Ipp.Tests.Connections;

/// <summary>
/// Access tokens from the options to the request (ADR 0094): who is sent one, what happens when it's refused, and that
/// it never shows.
/// </summary>
public sealed class AccessTokenTests
{
	private static readonly Uri Printer = new Uri("ipps://print.example.com/ipp/print"); // The one the application names

	[Fact]
	public async Task GivenAProviderWhenRequestSentToANamedPrinterThenSendsItsTokenAsBearer()
	{
		// Arrange
		List<IppAccessTokenRequest> asked = [];
		using TokenCheckingHandler printer = new TokenCheckingHandler("good");
		using SharpIppClientAdapter client = AccessTokenTests.CreateClient(printer, AccessTokenTests.CreateOptions(asked, "good"));

		// Act
		await AccessTokenTests.GetAttributesAsync(client, AccessTokenTests.Printer);

		// Assert
		IppAccessTokenRequest request = Assert.Single(asked);
		Assert.Equal(AccessTokenTests.Printer, request.PrinterUri);
		Assert.False(request.IsPreviousTokenRefused);
		Assert.Equal("Bearer good", Assert.Single(printer.Authorizations)?.ToString());
	}

	[Theory]
	[InlineData("ipps://announced.example.com/ipp/print")]
	[InlineData("ipps://print.example.com:8631/ipp/print")]
	[InlineData("ipp://print.example.com/ipp/print")]
	public async Task GivenAProviderWhenRequestSentElsewhereOrInClearThenIsNotAskedAndSendsNothing(string uri)
	{
		// Arrange — uri is another host, another port, or the same printer over plain IPP (provided by InlineData above)
		List<IppAccessTokenRequest> asked = [];
		using TokenCheckingHandler printer = new TokenCheckingHandler("good");
		using SharpIppClientAdapter client = AccessTokenTests.CreateClient(printer, AccessTokenTests.CreateOptions(asked, "good"));

		// Act
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(() => AccessTokenTests.GetAttributesAsync(client, new Uri(uri)));

		// Assert
		Assert.Empty(asked);
		Assert.Null(Assert.Single(printer.Authorizations));
		Assert.Equal(uri.StartsWith("ipp:", StringComparison.Ordinal), exception.Message.Contains("only over an encrypted connection", StringComparison.Ordinal));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenAnExpiredTokenWhenRefusedThenAsksForANewOneAndSendsTheRequestAgain(bool refusesWithIpp)
	{
		// Arrange — refusesWithIpp is how the printer says so (provided by InlineData above)
		List<IppAccessTokenRequest> asked = [];
		using TokenCheckingHandler printer = new TokenCheckingHandler("fresh", refusesWithIpp);
		using SharpIppClientAdapter client = AccessTokenTests.CreateClient(printer, AccessTokenTests.CreateOptions(asked, "expired", "fresh", "fresh"));

		// Act
		await AccessTokenTests.GetAttributesAsync(client, AccessTokenTests.Printer);
		await AccessTokenTests.GetAttributesAsync(client, AccessTokenTests.Printer);

		// Assert — told once that the last was refused, and not again once one was taken
		Assert.Equal([false, true, false], asked.Select(request => request.IsPreviousTokenRefused));
		Assert.Equal(["Bearer expired", "Bearer fresh", "Bearer fresh"], printer.Authorizations.Select(authorization => authorization?.ToString()));
	}

	[Fact]
	public async Task GivenATokenRefusedTwiceWhenRequestSentThenThrowsWithoutShowingIt()
	{
		// Arrange
		List<IppAccessTokenRequest> asked = [];
		using TokenCheckingHandler printer = new TokenCheckingHandler("good");
		using SharpIppClientAdapter client = AccessTokenTests.CreateClient(printer, AccessTokenTests.CreateOptions(asked, "s3cret-1", "s3cret-2"));

		// Act
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(() => AccessTokenTests.GetAttributesAsync(client, AccessTokenTests.Printer));

		// Assert
		Assert.Equal(2, printer.Authorizations.Count);
		Assert.Equal(401, exception.NativeErrorCode);
		Assert.Contains("did not accept the access token", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("s3cret", exception.ToString(), StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAnExpiredTokenWhenADocumentIsRefusedThenDoesNotSendItAgainButAsksForANewTokenNextTime()
	{
		// Arrange
		List<IppAccessTokenRequest> asked = [];
		using TokenCheckingHandler printer = new TokenCheckingHandler("fresh");
		using SharpIppClientAdapter client = AccessTokenTests.CreateClient(printer, AccessTokenTests.CreateOptions(asked, "expired", "fresh"));
		using MemoryStream document = new MemoryStream([1, 2, 3]);

		PrintJobRequest job = new PrintJobRequest
		{
			Document            = document,
			OperationAttributes = new PrintJobOperationAttributes { PrinterUri = new IppValue<Uri>(AccessTokenTests.Printer) }
		};

		// Act
		await Assert.ThrowsAsync<PrintAuthenticationException>(() => client.PrintJobAsync(job, IppVendorAttributes.None, TestContext.Current.CancellationToken));
		int sentForTheJob = printer.Authorizations.Count;
		await AccessTokenTests.GetAttributesAsync(client, AccessTokenTests.Printer);

		// Assert
		Assert.Equal(1, sentForTheJob);
		Assert.Equal([false, true], asked.Select(request => request.IsPreviousTokenRefused));
	}

	[Fact]
	public async Task GivenAProviderThatThrowsWhenRequestSentThenThrowsPrintAuthenticationExceptionWithItsFailureAndSendsNothing()
	{
		// Arrange
		InvalidOperationException failure = new InvalidOperationException("The sign-in service is down.");
		using TokenCheckingHandler printer = new TokenCheckingHandler("good");
		IppNetworkOptions options = AccessTokenTests.CreateOptions([]);
		options.AccessTokenProvider = (_, _) => throw failure;
		using SharpIppClientAdapter client = AccessTokenTests.CreateClient(printer, options);

		// Act
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(() => AccessTokenTests.GetAttributesAsync(client, AccessTokenTests.Printer));

		// Assert
		Assert.Same(failure, exception.InnerException);
		Assert.True(exception.IsCredentialUnavailable);
		Assert.Contains("AccessTokenProvider failed", exception.Message, StringComparison.Ordinal);
		Assert.Contains("ipps://print.example.com", exception.Message, StringComparison.Ordinal);
		Assert.Empty(printer.Authorizations);
	}

	[Theory]
	[InlineData("")]
	[InlineData("Bearer s3cret")]
	[InlineData("s3cret\r\nX-Extra: 1")]
	[InlineData("s3crét")]
	public async Task GivenATokenThatCantBeSentWhenRequestSentThenThrowsWithoutShowingItAndSendsNothing(string token)
	{
		// Arrange (provided by InlineData above)
		using TokenCheckingHandler printer = new TokenCheckingHandler("good");
		using SharpIppClientAdapter client = AccessTokenTests.CreateClient(printer, AccessTokenTests.CreateOptions([], token));

		// Act
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(() => AccessTokenTests.GetAttributesAsync(client, AccessTokenTests.Printer));

		// Assert
		Assert.False(exception.IsCredentialUnavailable);
		Assert.Contains("a bearer token can't have", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("s3cr", exception.ToString(), StringComparison.Ordinal);
		Assert.Empty(printer.Authorizations);
	}

	[Fact]
	public async Task GivenACancelledRequestWhenTheProviderIsWaitingThenThrowsOperationCanceledException()
	{
		// Arrange
		using CancellationTokenSource cancellation = new CancellationTokenSource();
		using TokenCheckingHandler printer = new TokenCheckingHandler("good");
		IppNetworkOptions options = AccessTokenTests.CreateOptions([]);

		options.AccessTokenProvider = async (_, token) =>
		{
			await cancellation.CancelAsync();
			await Task.Delay(Timeout.Infinite, token);

			return "good";
		};

		using SharpIppClientAdapter client = AccessTokenTests.CreateClient(printer, options);

		// Act and assert
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AccessTokenTests.GetAttributesUntilCancelledAsync(client, AccessTokenTests.Printer, cancellation.Token));
		Assert.Empty(printer.Authorizations);
	}

	[Theory]
	[InlineData(false, false, "gave no access token")]
	[InlineData(true, false, "gave no access token")]
	[InlineData(true, true, "did not accept the user name and password")]
	public async Task GivenNoTokenWhenRequestSentThenSendsTheSharedPasswordOnceIfThereIsOne(bool hasPassword, bool refusesWithIpp, string expected)
	{
		// Arrange — a printer that refuses over HTTP says it takes only a token (provided by InlineData above)
		List<IppAccessTokenRequest> asked = [];
		using TokenCheckingHandler printer = new TokenCheckingHandler("good", refusesWithIpp);
		IppNetworkOptions options = AccessTokenTests.CreateOptions(asked, [null]);
		options.Credentials = hasPassword ? new NetworkCredential("ann", "test-only") : null;
		using SharpIppClientAdapter client = AccessTokenTests.CreateClient(printer, options);

		// Act
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(() => AccessTokenTests.GetAttributesAsync(client, AccessTokenTests.Printer));

		// Assert — refused for what was sent, and not tried again, as no token was refused
		Assert.Single(asked);
		Assert.Equal(hasPassword ? "Basic" : null, Assert.Single(printer.Authorizations)?.Scheme);
		Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAPrinterWithItsOwnPasswordWhenRequestSentThenSendsThatAndDoesNotAskForAToken()
	{
		// Arrange
		List<IppAccessTokenRequest> asked = [];
		using TokenCheckingHandler printer = new TokenCheckingHandler("good");
		IppNetworkOptions options = AccessTokenTests.CreateOptions(asked, "good");
		options.PrinterCredentials[AccessTokenTests.Printer] = new NetworkCredential("ann", "test-only");
		using SharpIppClientAdapter client = AccessTokenTests.CreateClient(printer, options);

		// Act
		await Assert.ThrowsAsync<PrintAuthenticationException>(() => AccessTokenTests.GetAttributesAsync(client, AccessTokenTests.Printer));

		// Assert
		Assert.Empty(asked);
		Assert.Equal("Basic", Assert.Single(printer.Authorizations)?.Scheme);
	}

	[Fact]
	public async Task GivenNoProviderWhenAPrinterAsksOnlyForATokenThenNamesTheOptionAndNotAPassword()
	{
		// Arrange
		using TokenCheckingHandler printer = new TokenCheckingHandler("good");
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false };
		using SharpIppClientAdapter client = AccessTokenTests.CreateClient(printer, options);

		// Act
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(() => AccessTokenTests.GetAttributesAsync(client, AccessTokenTests.Printer));

		// Assert
		Assert.Contains("Set IppNetworkOptions.AccessTokenProvider", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("user name and password", exception.Message, StringComparison.Ordinal);
		Assert.Equal(401, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenTwoPrintersOnOneServerWhenRequestsSentThenEachTokenIsAskedForItsOwnPrinter()
	{
		// Arrange
		Uri labels = new Uri("ipps://print.example.com/printers/Labels");
		List<IppAccessTokenRequest> asked = [];
		using TokenCheckingHandler printer = new TokenCheckingHandler("good");
		IppNetworkOptions options = AccessTokenTests.CreateOptions(asked, "good", "good");
		options.PrinterUris.Add(labels);
		using SharpIppClientAdapter client = AccessTokenTests.CreateClient(printer, options);

		// Act
		await AccessTokenTests.GetAttributesAsync(client, labels);
		await AccessTokenTests.GetAttributesAsync(client, AccessTokenTests.Printer);

		// Assert
		Assert.Equal([labels, AccessTokenTests.Printer], asked.Select(request => request.PrinterUri));
	}

	/// <summary>
	/// Creates options naming <see cref="Printer"/>, whose provider gives the tokens in turn.
	/// </summary>
	/// <param name="asked">Where each request to the provider goes.</param>
	/// <param name="tokens">The tokens, in order.</param>
	/// <returns>The options.</returns>
	private static IppNetworkOptions CreateOptions(List<IppAccessTokenRequest> asked, params string?[] tokens)
	{
		Queue<string?> queue = new Queue<string?>(tokens);

		IppNetworkOptions options = new IppNetworkOptions
		{
			EnableDiscovery     = false,
			AccessTokenProvider = (request, _) =>
			{
				asked.Add(request);

				return ValueTask.FromResult(queue.Dequeue());
			}
		};

		options.PrinterUris.Add(AccessTokenTests.Printer);

		return options;
	}

	/// <summary>
	/// Creates the IPP client a print system with these options has, sending to a handler rather than the network.
	/// </summary>
	/// <param name="printer">What answers.</param>
	/// <param name="options">The options.</param>
	/// <returns>The client.</returns>
	private static SharpIppClientAdapter CreateClient(TokenCheckingHandler printer, IppNetworkOptions options)
	{
		IppConnectionSecurity security = IppNetworkPrintSystemFactory.CreateConnectionSecurity(options, IppNetworkPrintSystemFactory.CreateCertificateTrust(options));

		return new SharpIppClientAdapter(new HttpClient(new IppConnectionHandler(security, printer), disposeHandler: true)) { Security = security };
	}

	/// <summary>
	/// Asks a printer for its attributes, as a lookup does.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <param name="printerUri">The printer.</param>
	/// <returns>A task that completes when it has answered.</returns>
	private static Task GetAttributesAsync(SharpIppClientAdapter client, Uri printerUri)
	{
		return AccessTokenTests.GetAttributesUntilCancelledAsync(client, printerUri, TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Asks a printer for its attributes, as a lookup does.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>A task that completes when it has answered.</returns>
	private static async Task GetAttributesUntilCancelledAsync(SharpIppClientAdapter client, Uri printerUri, CancellationToken cancellationToken)
	{
		GetPrinterAttributesRequest request = new GetPrinterAttributesRequest
		{
			OperationAttributes = new GetPrinterAttributesOperationAttributes { PrinterUri = new IppValue<Uri>(printerUri) }
		};

		await client.GetPrinterAttributesAsync(request, cancellationToken);
	}
}
