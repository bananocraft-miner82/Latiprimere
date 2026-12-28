using System.Net.Security;

namespace Latiprimere;

/// <summary>
/// Creates the handler that carries HTTP requests to a device over TCP.
/// </summary>
internal static class TcpHttpHandler
{
	/// <summary>
	/// The default longest wait for a TCP connection. Without one, .NET waits for the operating system, which on
	/// Windows gives up on an address with nothing behind it after about 21 seconds.
	/// </summary>
	internal static readonly TimeSpan DefaultConnectTimeout = TimeSpan.FromSeconds(10);

	/// <summary>
	/// The longest connect timeout <see cref="SocketsHttpHandler"/> accepts.
	/// </summary>
	private static readonly TimeSpan MaxConnectTimeout = TimeSpan.FromMilliseconds(int.MaxValue);

	/// <summary>
	/// Creates a handler that connects over TCP to the host named in each request URI, trying its IPv6 and IPv4
	/// addresses together (see <see cref="HappyEyeballsConnector"/>), and doesn't follow redirects.
	/// </summary>
	/// <param name="connectTimeout">The longest wait for each connection to open, across all of the host's
	/// addresses.</param>
	/// <param name="certificateCallback">The check of the device's TLS certificate, or <see langword="null"/> for the
	/// standard check against the trusted certificate authorities and the host name.</param>
	/// <returns>The handler. The caller owns it.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="connectTimeout"/> is not positive, or is longer
	/// than about 24 days.</exception>
	internal static SocketsHttpHandler Create(TimeSpan connectTimeout, RemoteCertificateValidationCallback? certificateCallback)
	{
		TcpHttpHandler.ValidateConnectTimeout(connectTimeout);

		// The handler cancels the callback's token when the connect timeout runs out
		HappyEyeballsConnector connector = HappyEyeballsConnector.CreateDefault();

		// A redirect is refused with its HTTP status, rather than the request going on to an address nobody
		// configured, as a GET once a POST is redirected
		SocketsHttpHandler handler = new SocketsHttpHandler
		{
			AllowAutoRedirect = false,
			ConnectTimeout    = connectTimeout,
			ConnectCallback   = (context, cancellationToken) =>
			{
				return connector.ConnectAsync(context.DnsEndPoint, cancellationToken);
			}
		};

		// TLS runs over the stream the connect callback returns
		handler.SslOptions.RemoteCertificateValidationCallback = certificateCallback;

		return handler;
	}

	/// <summary>
	/// Checks a connect timeout is one the HTTP handler accepts.
	/// </summary>
	/// <param name="connectTimeout">The timeout to check.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="connectTimeout"/> is not positive, or is longer
	/// than about 24 days.</exception>
	internal static void ValidateConnectTimeout(TimeSpan connectTimeout)
	{
		ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(connectTimeout, TimeSpan.Zero);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(connectTimeout, TcpHttpHandler.MaxConnectTimeout);
	}
}
