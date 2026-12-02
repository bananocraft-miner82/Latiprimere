namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Fetches printers' pictures over HTTP, guarded as ADR 0068's DA-2 decided: <c>http</c> and <c>https</c> only, no
/// redirects, at most 1 MB, at most 5 seconds, and the system's trust of certificates.
/// </summary>
/// <remarks>
/// <see cref="PrinterDetails"/> says a picture should be trusted no more than the printer that gave its address. A
/// printer with a self-signed certificate, which the system doesn't trust, gets no picture: trusting it is for the
/// print system's settings, not for pictures.
/// </remarks>
internal sealed class HttpIconLoader : IIconLoader, IDisposable
{
	/// <summary>The most a picture may be, in bytes.</summary>
	public const int MaxIconBytes = 1024 * 1024;

	/// <summary>The longest a picture may take to fetch.</summary>
	public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

	private const int BufferSize = 16 * 1024; // Read a picture in pieces this big

	private readonly HttpClient client; // Fetches the pictures; this owns it

	/// <summary>
	/// Initialises a new instance of the <see cref="HttpIconLoader"/> class.
	/// </summary>
	/// <param name="client">The client to fetch with, which this disposes. It should follow no redirects.</param>
	public HttpIconLoader(HttpClient client)
	{
		ArgumentNullException.ThrowIfNull(client);

		this.client = client;
	}

	/// <summary>
	/// Makes the client the demo fetches pictures with: no redirects, so a picture comes from the address the printer
	/// gave, and the limits above.
	/// </summary>
	/// <returns>The client.</returns>
	public static HttpClient CreateClient()
	{
		SocketsHttpHandler handler = new SocketsHttpHandler
		{
			AllowAutoRedirect = false,
			ConnectTimeout = HttpIconLoader.Timeout,
		};

		return new HttpClient(handler, disposeHandler: true)
		{
			Timeout = HttpIconLoader.Timeout,
			MaxResponseContentBufferSize = HttpIconLoader.MaxIconBytes,
		};
	}

	/// <inheritdoc/>
	public async Task<byte[]?> LoadAsync(Uri uri, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(uri);

		// Web addresses only
		if (!uri.IsAbsoluteUri || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
		{
			return null;
		}

		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

		timeout.CancelAfter(HttpIconLoader.Timeout);

		try
		{
			using HttpResponseMessage response = await this.client
				.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
				.ConfigureAwait(false);

			// Refused, redirected, or saying it's too big
			if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > HttpIconLoader.MaxIconBytes)
			{
				return null;
			}

			// Read no more than the limit, whatever the printer said the length was
			await using Stream content = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
			using MemoryStream picture = new MemoryStream();
			byte[] buffer = new byte[HttpIconLoader.BufferSize];
			int read;

			while ((read = await content.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
			{
				if (picture.Length + read > HttpIconLoader.MaxIconBytes)
				{
					return null;
				}

				picture.Write(buffer, 0, read);
			}

			return picture.ToArray();
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			// Took too long
			return null;
		}
		catch (Exception exception) when (exception is HttpRequestException or IOException)
		{
			// Unreachable, or a certificate the system doesn't trust
			return null;
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.client.Dispose();
	}
}
