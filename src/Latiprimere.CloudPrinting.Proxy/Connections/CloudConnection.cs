using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Latiprimere.CloudPrinting.Proxy.Resources;
using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Proxy.Connections;

/// <summary>
/// The connection to the cloud end, shared by the office's printers: signs in, checks its certificate, and sends IPP
/// requests.
/// </summary>
internal sealed class CloudConnection : IDisposable
{
	private const int MaxExplanation = 255;                                        // The most bytes logged of what the cloud end says
	private static readonly TimeSpan ConnectWithin = TimeSpan.FromSeconds(15);     // How long connecting may take
	private static readonly TimeSpan ReadWithin = TimeSpan.FromSeconds(60);        // How long a document may stall
	private static readonly byte[] NoValueTag = [0x13];                            // IPP's no-value

	private readonly Uri server;                                                   // The cloud end's address
	private readonly AuthenticationHeaderValue? signIn;                            // The office and its secret
	private readonly Func<CloudPrintAccessTokenRequest, CancellationToken, ValueTask<string?>>? tokens;  // Or where tokens come from
	private readonly CertificateTrust trust;                                       // The certificates trusted
	private readonly HttpClient client;                                            // What sends
	private readonly long maxDocumentBytes;                                        // The largest document to take
	private int lastRequestId;                                                     // The last request's number

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudConnection"/> class.
	/// </summary>
	/// <param name="options">The options, checked.</param>
	internal CloudConnection(CloudPrintProxyOptions options)
	{
		this.server = options.Server!;
		this.tokens = options.AccessTokenProvider;
		this.maxDocumentBytes = options.MaxDocumentBytes;
		this.trust = new CertificateTrust(options.TrustedCertificateFingerprints, callback: null);

		if (this.tokens is null)
		{
			string pair = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.OfficeId}:{options.Secret}"));
			this.signIn = new AuthenticationHeaderValue("Basic", pair);
		}

		this.client = new HttpClient(TcpHttpHandler.Create(CloudConnection.ConnectWithin, this.trust.Validate), disposeHandler: true)
		{
			Timeout = Timeout.InfiniteTimeSpan
		};
	}

	/// <summary>
	/// Gets a printer's address, as HTTP requests go to.
	/// </summary>
	/// <param name="name">The printer's name in the cloud.</param>
	/// <returns>The address.</returns>
	internal Uri GetAddress(string name)
	{
		return new Uri($"{this.server.GetLeftPart(UriPartial.Path).TrimEnd('/')}/{name}");
	}

	/// <summary>
	/// Gets a printer's address as IPP names it. The port is always given, as IPP's own differ from HTTP's.
	/// </summary>
	/// <param name="name">The printer's name in the cloud.</param>
	/// <returns>The address.</returns>
	internal string GetPrinterUri(string name)
	{
		Uri address = this.GetAddress(name);
		string scheme = address.Scheme == Uri.UriSchemeHttps ? "ipps" : "ipp";

		return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{scheme}://{address.IdnHost}:{address.Port}{address.AbsolutePath}");
	}

	/// <summary>
	/// Sends a request, and reads the answer up to its document.
	/// </summary>
	/// <param name="name">The printer's name in the cloud.</param>
	/// <param name="deviceId">The printer's identifier as a device.</param>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The answer, to dispose.</returns>
	/// <exception cref="CloudException">There is no answer, or it is an error.</exception>
	internal async Task<CloudReply> SendAsync(string name, string deviceId, CloudRequest request, CancellationToken cancellationToken)
	{
		int requestId = Interlocked.Increment(ref this.lastRequestId) & int.MaxValue;
		byte[] bytes = await this.ToBytesAsync(name, deviceId, request, Math.Max(requestId, 1)).ConfigureAwait(false);

		using CancellationTokenSource late = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		late.CancelAfter(request.AnswerWithin);
		HttpResponseMessage? response = null;

		try
		{
			response = await this.PostAsync(this.GetAddress(name), bytes, late.Token).ConfigureAwait(false);
			CloudReply reply = await this.ReadAsync(response, late.Token).ConfigureAwait(false);

			if ((int)reply.Status >= 0x0400)
			{
				string explanation = IppText.Clean(reply.OperationAttributes.GetText("status-message"), CloudConnection.MaxExplanation) ?? reply.Status.ToString();

				throw new CloudException(reply.Status, ExceptionMessages.FormatServerAnsweredError(request.Operation, explanation));
			}

			response = null;

			return reply;
		}
		catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
		{
			throw new CloudException(CloudFailure.Late, ExceptionMessages.FormatServerNotAnswering(this.server.Host), exception);
		}
		catch (HttpRequestException exception)
		{
			throw this.Explain(exception);
		}
		catch (IOException exception)
		{
			throw new CloudException(CloudFailure.Unreachable, ExceptionMessages.ConnectionLost, exception);
		}
		finally
		{
			response?.Dispose();
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.client.Dispose();
	}

	/// <summary>
	/// Marks attributes as removed: SharpIppNext can't write the value that removes one, so each is written with another
	/// out-of-band value, whose tag is then changed.
	/// </summary>
	/// <param name="message">The message, with each attribute without a value.</param>
	/// <param name="names">The attributes' names.</param>
	internal static void MarkRemoved(byte[] message, IReadOnlyCollection<string> names)
	{
		foreach (string name in names)
		{
			byte[] text = Encoding.UTF8.GetBytes(name);
			byte[] written = [.. CloudConnection.NoValueTag, (byte)(text.Length >> 8), (byte)text.Length, .. text, 0, 0];
			int index = message.AsSpan().LastIndexOf(written);

			if (index >= 0)
			{
				message[index] = 0x16;
			}
		}
	}

	/// <summary>
	/// Writes a request.
	/// </summary>
	/// <param name="name">The printer's name in the cloud.</param>
	/// <param name="deviceId">The printer's identifier as a device.</param>
	/// <param name="request">The request.</param>
	/// <param name="requestId">Its number.</param>
	/// <returns>Its bytes.</returns>
	private async Task<byte[]> ToBytesAsync(string name, string deviceId, CloudRequest request, int requestId)
	{
		IppAttributeSet operation = IppRawProtocol.CreateOperationAttributes()
			.Add(Tag.Uri, "printer-uri", this.GetPrinterUri(name))
			.Add(Tag.Uri, "output-device-uuid", deviceId)
			.Add(Tag.NameWithoutLanguage, "requesting-user-name", "latiprimere");

		foreach (string attribute in request.OperationAttributes.Names)
		{
			operation.Copy(request.OperationAttributes, attribute);
		}

		IppAttributeSet printer = request.PrinterAttributes.Where(_ => true);

		foreach (string removed in request.RemovedPrinterAttributes)
		{
			printer.AddNoValue(removed);
		}

		IppRequestMessage message = new IppRequestMessage { Version = IppRawProtocol.Version, IppOperation = request.Operation, RequestId = requestId };
		message.OperationAttributes.AddRange(operation.ToList());
		message.JobAttributes.AddRange(request.JobAttributes.ToList());
		message.PrinterAttributes.AddRange(printer.ToList());
		message.SubscriptionAttributes.AddRange(request.SubscriptionAttributes.ToList());
		byte[] bytes = await IppRawProtocol.ToBytesAsync(message).ConfigureAwait(false);
		CloudConnection.MarkRemoved(bytes, request.RemovedPrinterAttributes);

		return bytes;
	}

	/// <summary>
	/// Sends bytes, signed in, with a new token if the last was refused.
	/// </summary>
	/// <param name="address">Where to.</param>
	/// <param name="bytes">The bytes.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The answer, once its headers are in.</returns>
	/// <exception cref="CloudException">The answer isn't one of IPP.</exception>
	private async Task<HttpResponseMessage> PostAsync(Uri address, byte[] bytes, CancellationToken cancellationToken)
	{
		HttpResponseMessage response = await this.PostOnceAsync(address, bytes, isPreviousTokenRefused: false, cancellationToken).ConfigureAwait(false);

		if (response.StatusCode == HttpStatusCode.Unauthorized && this.tokens is not null)
		{
			response.Dispose();
			response = await this.PostOnceAsync(address, bytes, isPreviousTokenRefused: true, cancellationToken).ConfigureAwait(false);
		}

		if (response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType == IppRawProtocol.ContentType)
		{
			return response;
		}

		HttpStatusCode status = response.StatusCode;
		response.Dispose();

		throw status switch
		{
			HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new CloudException(CloudFailure.Refused, ExceptionMessages.FormatSignInRefused(this.server.Host)),
			HttpStatusCode.NotFound                                => new CloudException(CloudFailure.Refused, ExceptionMessages.FormatServerNotFound(address)),
			HttpStatusCode.OK or HttpStatusCode.MethodNotAllowed   => new CloudException(CloudFailure.Refused, ExceptionMessages.FormatServerNotIpp(address)),
			HttpStatusCode.GatewayTimeout or HttpStatusCode.RequestTimeout => new CloudException(CloudFailure.Late, ExceptionMessages.FormatServerNotAnswering(this.server.Host)),
			_                                                      => new CloudException(CloudFailure.Unreachable, ExceptionMessages.FormatServerHttpError(this.server.Host, (int)status))
		};
	}

	/// <summary>
	/// Sends bytes once, signed in.
	/// </summary>
	/// <param name="address">Where to.</param>
	/// <param name="bytes">The bytes.</param>
	/// <param name="isPreviousTokenRefused">Whether the last token was refused.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The answer, once its headers are in.</returns>
	private async Task<HttpResponseMessage> PostOnceAsync(Uri address, byte[] bytes, bool isPreviousTokenRefused, CancellationToken cancellationToken)
	{
		using HttpRequestMessage message = new HttpRequestMessage(HttpMethod.Post, address);
		message.Content = new ByteArrayContent(bytes);
		message.Content.Headers.ContentType = new MediaTypeHeaderValue(IppRawProtocol.ContentType);
		message.Headers.Authorization = this.tokens is null ? this.signIn : await this.GetTokenAsync(isPreviousTokenRefused, cancellationToken).ConfigureAwait(false);

		return await this.client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Gets an access token from the application.
	/// </summary>
	/// <param name="isPreviousTokenRefused">Whether the last was refused.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The header.</returns>
	/// <exception cref="CloudException">The application gave none, or failed.</exception>
	[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The function is the application's, and can throw anything.")]
	private async Task<AuthenticationHeaderValue> GetTokenAsync(bool isPreviousTokenRefused, CancellationToken cancellationToken)
	{
		string? token;

		try
		{
			token = await this.tokens!(new CloudPrintAccessTokenRequest(this.server, isPreviousTokenRefused), cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
		{
			throw new CloudException(CloudFailure.Refused, ExceptionMessages.TokenFailed, exception);
		}

		// Never with the token in the message
		return string.IsNullOrWhiteSpace(token) || token.Any(character => character is <= ' ' or > '~')
			? throw new CloudException(CloudFailure.Refused, ExceptionMessages.TokenMissing)
			: new AuthenticationHeaderValue("Bearer", token);
	}

	/// <summary>
	/// Reads an answer up to its document.
	/// </summary>
	/// <param name="response">The answer.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The answer, read.</returns>
	/// <exception cref="CloudException">It can't be read.</exception>
	[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The bytes come from the internet, and SharpIppNext doesn't say what it throws for ones it can't read.")]
	private async Task<CloudReply> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
	{
		Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			SharpIpp.Protocol.IIppResponseMessage message = await IppRawProtocol.Create().ReadIppResponseAsync(stream, cancellationToken).ConfigureAwait(false);

			return new CloudReply(response)
			{
				Status                 = message.StatusCode,
				OperationAttributes    = message.OperationAttributes.Count > 0 ? IppAttributeSet.Read(message.OperationAttributes[0]) : new IppAttributeSet(),
				UnsupportedAttributes  = message.UnsupportedAttributes.Select(IppAttributeSet.Read).ToList(),
				JobAttributes          = message.JobAttributes.Select(IppAttributeSet.Read).ToList(),
				DocumentAttributes     = message.DocumentAttributes.Select(IppAttributeSet.Read).ToList(),
				SubscriptionAttributes = message.SubscriptionAttributes.Select(IppAttributeSet.Read).ToList(),
				EventAttributes        = message.EventNotificationAttributes.Select(IppAttributeSet.Read).ToList(),
				Document               = new DocumentStream(stream, this.maxDocumentBytes, CloudConnection.ReadWithin)
			};
		}
		catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
		{
			throw new CloudException(CloudFailure.Unreachable, ExceptionMessages.FormatServerUnreadable(this.server.Host), exception);
		}
	}

	/// <summary>
	/// Says why a connection failed.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns>The exception to throw.</returns>
	private CloudException Explain(HttpRequestException exception)
	{
		if (exception.HttpRequestError != HttpRequestError.SecureConnectionError)
		{
			return new CloudException(CloudFailure.Unreachable, ExceptionMessages.FormatServerUnreachable(this.server.Host), exception);
		}

		return this.trust.FindRefusal(this.server.IdnHost) is { } refused
			? new CloudException(CloudFailure.Refused, ExceptionMessages.FormatCertificateNotTrusted(this.server.Host, refused.Fingerprint), exception)
			: new CloudException(CloudFailure.Unreachable, ExceptionMessages.FormatSecureConnectionFailed(this.server.Host), exception);
	}
}
