using System.Net.Http.Headers;
using System.Xml;
using System.Xml.Linq;
using Latiprimere.Scanning.Escl.Protocol;
using Latiprimere.Scanning.Escl.Resources;

namespace Latiprimere.Scanning.Escl;

/// <summary>
/// Sends eSCL's requests to scanners, and turns how they fail into <see cref="ScanException"/>s.
/// </summary>
/// <remarks>
/// <para>
/// Pages are timed by lack of progress (<see cref="EsclTimings.PageTimeout"/>), as a slow scanner may take minutes for
/// one; every other answer as a whole (<see cref="EsclTimings.ResponseTimeout"/>).
/// </para>
/// <para>
/// Redirects aren't followed, and an answer other than a page is read up to <see cref="MaxAnswerBytes"/>.
/// </para>
/// </remarks>
internal sealed class EsclClient : IDisposable
{
	/// <summary>The most read of an answer other than a page: 1 MiB. The largest captured is under 20 KiB.</summary>
	internal const int MaxAnswerBytes = 1024 * 1024;

	private readonly EsclAccess access;         // Certificates, encryption and passwords
	private readonly HttpClient http;           // Owned
	private readonly TimeProvider timeProvider; // The clock for the limits

	/// <summary>
	/// Initialises a new instance of the <see cref="EsclClient"/> class.
	/// </summary>
	/// <param name="access">How scanners may be reached.</param>
	/// <param name="connectTimeout">The longest wait for a connection to open.</param>
	/// <param name="timings">The other limits.</param>
	/// <param name="timeProvider">The clock.</param>
	internal EsclClient(EsclAccess access, TimeSpan connectTimeout, EsclTimings timings, TimeProvider timeProvider)
	{
		this.access = access;
		this.Timings = timings;
		this.timeProvider = timeProvider;

		// No limit of its own: HttpClient's 100 seconds would hold a page's start to it too
		this.http = new HttpClient(TcpHttpHandler.Create(connectTimeout, access.Trust.Validate), disposeHandler: true)
		{
			Timeout = Timeout.InfiniteTimeSpan
		};
	}

	/// <summary>Gets the limits.</summary>
	internal EsclTimings Timings { get; }

	/// <inheritdoc/>
	public void Dispose()
	{
		this.http.Dispose();
	}

	/// <summary>
	/// Asks what a scanner can do.
	/// </summary>
	/// <param name="scannerUri">The scanner's address.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>What it says.</returns>
	/// <exception cref="ScanException">It didn't say.</exception>
	internal Task<EsclCapabilities> GetCapabilitiesAsync(Uri scannerUri, CancellationToken cancellationToken)
	{
		return this.GetAsync(scannerUri, EsclCapabilities.RootName, EsclCapabilities.Read, cancellationToken);
	}

	/// <summary>
	/// Asks what a scanner is doing.
	/// </summary>
	/// <param name="scannerUri">The scanner's address.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>What it says.</returns>
	/// <exception cref="ScanException">It didn't say.</exception>
	internal Task<EsclStatus> GetStatusAsync(Uri scannerUri, CancellationToken cancellationToken)
	{
		return this.GetAsync(scannerUri, EsclStatus.RootName, EsclStatus.Read, cancellationToken);
	}

	/// <summary>
	/// Asks for a scan.
	/// </summary>
	/// <param name="scannerUri">The scanner's address.</param>
	/// <param name="settings">How to scan, from <see cref="ScanSettingsWriter"/>.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>The HTTP status, and the scan's address as the scanner gives it, if it does.</returns>
	/// <exception cref="ScanException">It didn't answer, or needs a password.</exception>
	internal Task<(int Status, string? Location)> StartScanAsync(Uri scannerUri, byte[] settings, CancellationToken cancellationToken)
	{
		HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, EsclAddress.Append(scannerUri, "ScanJobs"))
		{
			Content = new ByteArrayContent(settings)
		};

		request.Content.Headers.ContentType = new MediaTypeHeaderValue("text/xml");

		return this.SendAsync
		(
			request,
			(response, token) => Task.FromResult
			(
				((int)response.StatusCode, response.Headers.TryGetValues("Location", out IEnumerable<string>? values) ? values.FirstOrDefault() : null)
			),
			cancellationToken
		);
	}

	/// <summary>
	/// Asks for a scan's next page, which waits until it has been scanned.
	/// </summary>
	/// <param name="jobUri">The scan's address.</param>
	/// <param name="cancellationToken">A token to stop waiting, and reading the page.</param>
	/// <returns>The page, or the status that says why there is none.</returns>
	/// <exception cref="ScanException">It didn't answer, or needs a password.</exception>
	internal async Task<EsclDocument> GetNextDocumentAsync(Uri jobUri, CancellationToken cancellationToken)
	{
		using HttpRequestMessage request = this.Prepare(new HttpRequestMessage(HttpMethod.Get, EsclAddress.Append(jobUri, "NextDocument")));
		StallWatch watch = new StallWatch(this.Timings.PageTimeout, cancellationToken, responseDeadline: null, this.timeProvider);
		HttpResponseMessage? response = null;

		try
		{
			watch.StartRead();
			response = await this.http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, watch.Token).ConfigureAwait(false);
			watch.EndRead();
			this.ThrowIfUnauthorized(jobUri, response);

			if (response.StatusCode == System.Net.HttpStatusCode.OK)
			{
				Stream body = await response.Content.ReadAsStreamAsync(watch.Token).ConfigureAwait(false);
				PageStream content = new PageStream(body, response, watch, (exception, token) => this.ThrowFailure(exception, jobUri, this.Timings.PageTimeout, token));
				EsclDocument document = new EsclDocument((int)response.StatusCode, response.Content.Headers.ContentLength, content);

				// The page's stream has them now
				response = null;

				return document;
			}

			EsclDocument none = new EsclDocument((int)response.StatusCode, null, null);
			watch.Dispose();

			return none;
		}
		catch (Exception exception)
		{
			watch.Dispose();
			this.ThrowFailure(exception, jobUri, this.Timings.PageTimeout, cancellationToken);

			throw;
		}
		finally
		{
			response?.Dispose();
		}
	}

	/// <summary>
	/// Ends a scan.
	/// </summary>
	/// <param name="jobUri">The scan's address.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>The HTTP status.</returns>
	/// <exception cref="ScanException">It didn't answer, or needs a password.</exception>
	internal Task<int> EndScanAsync(Uri jobUri, CancellationToken cancellationToken)
	{
		return this.SendAsync
		(
			new HttpRequestMessage(HttpMethod.Delete, jobUri),
			(response, token) => Task.FromResult((int)response.StatusCode),
			cancellationToken
		);
	}

	/// <summary>
	/// Reads one of a scanner's XML answers.
	/// </summary>
	/// <typeparam name="T">What it says.</typeparam>
	/// <param name="scannerUri">The scanner's address.</param>
	/// <param name="name">The answer's name, which is its root's too.</param>
	/// <param name="read">Reads it from its root.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>What it says.</returns>
	/// <exception cref="ScanException">It couldn't be read.</exception>
	private Task<T> GetAsync<T>(Uri scannerUri, string name, Func<XElement, T> read, CancellationToken cancellationToken)
	{
		return this.SendAsync
		(
			new HttpRequestMessage(HttpMethod.Get, EsclAddress.Append(scannerUri, name)),
			async (response, token) =>
			{
				int status = (int)response.StatusCode;

				if (status != 200)
				{
					throw new ScanException(ExceptionMessages.FormatAnswerRefused(scannerUri, status, name))
					{
						NativeErrorCode = status,
						Reason          = status == 503 ? ScanFailureReason.ScannerBusy : ScanFailureReason.Unknown
					};
				}

				using MemoryStream content = await EsclClient.ReadAnswerAsync(scannerUri, name, response, token).ConfigureAwait(false);

				try
				{
					return read(EsclXml.Read(content, name));
				}
				catch (XmlException exception)
				{
					throw new ScanException(ExceptionMessages.FormatAnswerUnreadable(scannerUri, name), exception);
				}
			},
			cancellationToken
		);
	}

	/// <summary>
	/// Reads an answer whole, up to <see cref="MaxAnswerBytes"/>.
	/// </summary>
	/// <param name="scannerUri">The scanner's address, for messages.</param>
	/// <param name="name">The answer's name, for messages.</param>
	/// <param name="response">The answer.</param>
	/// <param name="cancellationToken">A token to stop reading.</param>
	/// <returns>The answer, from its start.</returns>
	/// <exception cref="ScanException">It is larger.</exception>
	private static async Task<MemoryStream> ReadAnswerAsync(Uri scannerUri, string name, HttpResponseMessage response, CancellationToken cancellationToken)
	{
		MemoryStream content = new MemoryStream();
		Stream body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

		await using (body.ConfigureAwait(false))
		{
			byte[] buffer = new byte[16 * 1024];
			int read;

			while ((read = await body.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
			{
				if (content.Length + read > EsclClient.MaxAnswerBytes)
				{
					throw new ScanException(ExceptionMessages.FormatAnswerTooLarge(scannerUri, name, EsclClient.MaxAnswerBytes));
				}

				content.Write(buffer, 0, read);
			}
		}

		content.Position = 0;

		return content;
	}

	/// <summary>
	/// Sends a request whose whole answer is held to <see cref="EsclTimings.ResponseTimeout"/>.
	/// </summary>
	/// <typeparam name="T">What the answer says.</typeparam>
	/// <param name="request">The request, disposed here.</param>
	/// <param name="read">Reads the answer.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>What it says.</returns>
	/// <exception cref="ScanException">It failed.</exception>
	private async Task<T> SendAsync<T>(HttpRequestMessage request, Func<HttpResponseMessage, CancellationToken, Task<T>> read, CancellationToken cancellationToken)
	{
		Uri uri = request.RequestUri!;

		using (request)
		using (CancellationTokenSource timeout = new CancellationTokenSource(this.Timings.ResponseTimeout, this.timeProvider))
		using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token))
		{
			try
			{
				using HttpResponseMessage response = await this.http
					.SendAsync(this.Prepare(request), HttpCompletionOption.ResponseHeadersRead, linked.Token)
					.ConfigureAwait(false);

				this.ThrowIfUnauthorized(uri, response);

				return await read(response, linked.Token).ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				this.ThrowFailure(exception, uri, this.Timings.ResponseTimeout, cancellationToken);

				throw;
			}
		}
	}

	/// <summary>
	/// Refuses a request that must be encrypted and isn't, and adds the user name and password where they may go.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <returns>The same request.</returns>
	/// <exception cref="ScanException">It isn't encrypted, and must be.</exception>
	private HttpRequestMessage Prepare(HttpRequestMessage request)
	{
		Uri uri = request.RequestUri!;

		if (this.access.RequiresEncryption && uri.Scheme != "https")
		{
			throw new ScanException(ExceptionMessages.FormatPlainUriRefused(uri));
		}

		request.Headers.Authorization = this.access.CreateHeader(uri);

		return request;
	}

	/// <summary>
	/// Fails if the scanner needs a user name and password, saying what to do about it.
	/// </summary>
	/// <param name="uri">The request's address.</param>
	/// <param name="response">The answer.</param>
	/// <exception cref="ScanAuthenticationException">It does.</exception>
	private void ThrowIfUnauthorized(Uri uri, HttpResponseMessage response)
	{
		int status = (int)response.StatusCode;

		if (status is not (401 or 403))
		{
			return;
		}

		string message = !this.access.HasCredentials(uri) ? ExceptionMessages.FormatCredentialsNeeded(uri, status)
			: uri.Scheme == "https" ? ExceptionMessages.FormatCredentialsRejected(uri, status)
			: ExceptionMessages.FormatCredentialsNeedHttps(uri, status);

		throw new ScanAuthenticationException(message) { NativeErrorCode = status };
	}

	/// <summary>
	/// Throws what a request's failure means. Returns if it is already what to throw.
	/// </summary>
	/// <param name="exception">How it failed.</param>
	/// <param name="uri">The request's address.</param>
	/// <param name="limit">The limit it was held to.</param>
	/// <param name="cancellationToken">The caller's token.</param>
	/// <exception cref="ScanException">The scanner failed.</exception>
	/// <exception cref="OperationCanceledException">The caller cancelled it.</exception>
	private void ThrowFailure(Exception exception, Uri uri, TimeSpan limit, CancellationToken cancellationToken)
	{
		// A cancelled read can fail as a broken connection, which the caller mustn't take for the scanner's doing
		if (cancellationToken.IsCancellationRequested && exception is not OperationCanceledException)
		{
			throw new OperationCanceledException(exception.Message, exception, cancellationToken);
		}

		switch (exception)
		{
			case OperationCanceledException when cancellationToken.IsCancellationRequested:
				return;

			// The connect timeout; the other limits' cancellations have no inner exception, or another
			case OperationCanceledException { InnerException: TimeoutException }:
			case HttpRequestException { HttpRequestError: HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError }:
				throw new ScannerUnreachableException(ExceptionMessages.FormatScannerUnreachable(uri), exception);

			case HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError }:
				throw this.CreateSecureFailure(exception, uri);

			case OperationCanceledException or TransferStalledException:
				throw new ScanException(ExceptionMessages.FormatScannerStalled(uri, limit.TotalSeconds), exception);

			case HttpRequestException or IOException:
				throw new ScanException(ExceptionMessages.FormatConnectionFailed(uri), exception);

			default:
				return;
		}
	}

	/// <summary>
	/// Says why an encrypted connection couldn't be opened, with the certificate's fingerprint if that is why.
	/// </summary>
	/// <param name="exception">How it failed.</param>
	/// <param name="uri">The request's address.</param>
	/// <returns>What to throw.</returns>
	private ScanException CreateSecureFailure(Exception exception, Uri uri)
	{
		RefusedCertificate? refused = this.access.Trust.FindRefusal(uri.IdnHost);

		if (refused is null)
		{
			return new ScanException(ExceptionMessages.FormatSecureConnectionFailed(uri), exception);
		}

		string message = refused.IsTrustedBySystem
			? ExceptionMessages.FormatCertificateNotVouchedForCredentials(uri, refused.Fingerprint)
			: ExceptionMessages.FormatCertificateNotTrusted(uri, refused.Fingerprint);

		return new ScanCertificateException(message, exception)
		{
			CertificateFingerprint = refused.Fingerprint,
			ScannerUri             = uri
		};
	}
}
