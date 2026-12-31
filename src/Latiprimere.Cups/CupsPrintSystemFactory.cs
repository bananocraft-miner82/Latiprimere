using System.Diagnostics.CodeAnalysis;
using System.Net;
using Latiprimere.Cups.Resources;
using Latiprimere.Ipp;
using Latiprimere.Ipp.Connections;
using Latiprimere.Ipp.Mapping;
using Latiprimere.Rendering;
using Microsoft.Extensions.Logging;

namespace Latiprimere.Cups;

/// <summary>
/// Creates the CUPS print system, for applications that don't use dependency injection.
/// </summary>
public static class CupsPrintSystemFactory
{
	/// <summary>
	/// The option that turns Kerberos on, as messages name it.
	/// </summary>
	private const string KerberosOptionName = "CupsOptions.Kerberos";

	/// <summary>
	/// Creates a CUPS print system.
	/// </summary>
	/// <param name="options">How to connect to CUPS, or <see langword="null"/> for the defaults.</param>
	/// <returns>
	/// The print system. It holds a connection to the scheduler, so dispose it, for example with
	/// <c>using</c>, when it is no longer needed. It reports itself as unsupported on platforms without CUPS unless a server is set.
	/// </returns>
	/// <exception cref="ArgumentException">The configured server is not valid; or the credentials have no user name,
	/// or one containing a colon; or <see cref="CupsOptions.Kerberos"/> is set without a principal for a server given
	/// by IP address or <c>.local</c> name in <see cref="CupsOptions.Server"/>. An invalid <c>CUPS_SERVER</c>, or one
	/// Kerberos can't name a principal for, doesn't throw here: each request of the print system fails with a
	/// <see cref="PrintException"/> that says why.</exception>
	[SuppressMessage
	(
		"ApiDesign",
		"RS0027:API with optional parameter(s) should have the most parameters amongst its public overloads",
		Justification = "Shipped before the overload with a logger factory, whose parameters are both required so that Create(null) stays unambiguous."
	)]
	public static IPrintSystem Create(CupsOptions? options = null)
	{
		return CupsPrintSystemFactory.Create(options, loggerFactory: null);
	}

	/// <summary>
	/// Creates a CUPS print system that logs what it carries on without, such as vendor options it couldn't read.
	/// </summary>
	/// <param name="options">How to connect to CUPS, or <see langword="null"/> for the defaults.</param>
	/// <param name="loggerFactory">
	/// The application's logger factory, or <see langword="null"/> to log nothing. The print system logs under the
	/// category <c>Latiprimere.Ipp</c>.
	/// </param>
	/// <returns>
	/// The print system. It holds a connection to the scheduler, so dispose it, for example with
	/// <c>using</c>, when it is no longer needed. It reports itself as unsupported on platforms without CUPS unless a server is set.
	/// </returns>
	/// <exception cref="ArgumentException">The configured server is not valid; or the credentials have no user name,
	/// or one containing a colon; or <see cref="CupsOptions.Kerberos"/> is set without a principal for a server given
	/// by IP address or <c>.local</c> name in <see cref="CupsOptions.Server"/>. An invalid <c>CUPS_SERVER</c>, or one
	/// Kerberos can't name a principal for, doesn't throw here: each request of the print system fails with a
	/// <see cref="PrintException"/> that says why.</exception>
	public static IPrintSystem Create(CupsOptions? options, ILoggerFactory? loggerFactory)
	{
		return CupsPrintSystemFactory.Create(options, pdfCombiner: null, loggerFactory);
	}

	/// <summary>
	/// Creates a CUPS print system that combines a job's documents into one PDF with <paramref name="pdfCombiner"/>,
	/// so several print as one set (ADR 0087), and logs through <paramref name="loggerFactory"/>.
	/// </summary>
	/// <param name="options">How to connect to CUPS, or <see langword="null"/> for the defaults.</param>
	/// <param name="pdfCombiner">
	/// Combines a job's PDFs, images and text into one PDF, such as the Latiprimere.Rendering.Pdfium package's
	/// <c>PdfiumRasterizer</c>; or <see langword="null"/> to refuse jobs of several such documents. CUPS renders the
	/// pages itself either way, but on macOS <c>PdfiumRasterizer</c> also turns the pages of a PDF printed landscape or in
	/// a reverse orientation, and shrinks them to fit, where CUPS would cut off their ends. Raw documents go in one job
	/// without it.
	/// </param>
	/// <param name="loggerFactory">
	/// The application's logger factory, or <see langword="null"/> to log nothing. The print system logs under the
	/// category <c>Latiprimere.Ipp</c>.
	/// </param>
	/// <returns>
	/// The print system. It holds a connection to the scheduler, so dispose it, for example with
	/// <c>using</c>, when it is no longer needed. It reports itself as unsupported on platforms without CUPS unless a server is set.
	/// </returns>
	/// <exception cref="ArgumentException">The configured server is not valid; or the credentials have no user name,
	/// or one containing a colon; or <see cref="CupsOptions.Kerberos"/> is set without a principal for a server given
	/// by IP address or <c>.local</c> name in <see cref="CupsOptions.Server"/>. An invalid <c>CUPS_SERVER</c>, or one
	/// Kerberos can't name a principal for, doesn't throw here: each request of the print system fails with a
	/// <see cref="PrintException"/> that says why.</exception>
	public static IPrintSystem Create(CupsOptions? options, IPdfCombiner? pdfCombiner, ILoggerFactory? loggerFactory)
	{
		return CupsPrintSystemFactory.CreateForEnvironment
		(
			options ?? new CupsOptions(),
			Environment.GetEnvironmentVariable(CupsEndpoint.ServerEnvironmentVariable),
			loggerFactory,
			pdfCombiner
		);
	}

	/// <summary>
	/// Creates a CUPS print system, given the value of <c>CUPS_SERVER</c>.
	/// </summary>
	/// <param name="options">How to connect to CUPS.</param>
	/// <param name="environmentServer">The value of <c>CUPS_SERVER</c>, if set.</param>
	/// <param name="loggerFactory">The application's logger factory, or <see langword="null"/> to log nothing.</param>
	/// <param name="pdfCombiner">Combines a job's documents into one PDF, or <see langword="null"/> to refuse jobs of
	/// several documents other than raw data (ADR 0087).</param>
	/// <returns>The print system.</returns>
	/// <exception cref="ArgumentException">The configured server is not valid; or the credentials have no user name,
	/// or one containing a colon; or Kerberos is set without a principal for a server given by IP address or
	/// <c>.local</c> name in <see cref="CupsOptions.Server"/>.</exception>
	/// <remarks>Tests pass the environment value in, as setting the variable would affect every test in the process.</remarks>
	internal static IPrintSystem CreateForEnvironment(CupsOptions options, string? environmentServer, ILoggerFactory? loggerFactory = null, IPdfCombiner? pdfCombiner = null)
	{
		ILogger logger = IppLog.CreateLogger(loggerFactory);

		// Work out where CUPS is, as libcups would
		CupsPlatform platform = CupsPrintSystemFactory.GetCurrentPlatform();
		CupsEndpoint endpoint = CupsEndpoint.Resolve(options.Server, environmentServer, File.Exists, platform);

		// An invalid CUPS_SERVER fails each request, saying why, so the catalog can still offer the other print
		// systems' printers instead of the application failing to start
		if (endpoint.InvalidEnvironmentServer is not null)
		{
			return CupsPrintSystemFactory.CreateFailing(options, endpoint, new InvalidServerIppClient(endpoint.InvalidEnvironmentServer), logger);
		}

		// So does one Kerberos can't name a principal for, an IP address or a .local name. CupsOptions.Server is
		// checked when CUPS is registered, and is refused here (ADR 0086)
		if (string.IsNullOrWhiteSpace(options.Server) && CupsPrintSystemFactory.FindKerberosProblem(options, endpoint) is { } problem)
		{
			return CupsPrintSystemFactory.CreateFailing(options, endpoint, new InvalidServerIppClient(endpoint.ServerUri.ToString(), problem), logger);
		}

		IppConnectionSecurity security = CupsPrintSystemFactory.CreateConnectionSecurity(options, endpoint);

		// Connect through the scheduler's socket when there is one, otherwise over TCP
		HttpClient httpClient = endpoint.SocketPath is null
			? IppHttpClientFactory.CreateForTcp(options.ConnectTimeout, security)
			: IppHttpClientFactory.CreateForUnixSocket(endpoint.SocketPath, security.Credentials);

		SharpIppClientAdapter client = new SharpIppClientAdapter(httpClient, sendsCredentials: security.Credentials is not null)
		{
			Security = security
		};

		if (security.Kerberos is not null)
		{
			string principal = security.Kerberos.GetServicePrincipalName(endpoint.ServerUri);

			IppLog.KerberosOn(logger, endpoint.ServerUri, principal);
		}

		IppPrintContext context = new IppPrintContext
		{
			Client                             = client,
			RequestingUserName                 = CupsPrintSystemFactory.GetRequestingUserName(options),
			DocumentFormats                    = IppDocumentFormats.Cups,
			VendorOptionPrefixes               = IppVendorAttributeMapper.CupsPrefixes,
			// The scheduler's socket never leaves the machine; TCP is protected only when encrypted
			ProtectsEveryRequest               = endpoint.SocketPath is not null || security.UseTls,
			AllowsDocumentPasswordOverPlainIpp = options.AllowDocumentPasswordOverPlainIpp,
			AllowsJobPasswordOverPlainIpp      = options.AllowJobPasswordOverPlainIpp,
			IsCups                             = true,
			UsesMacOSFilters                   = platform == CupsPlatform.MacOS && endpoint.IsThisMachine,
			Security                           = security,
			// CUPS renders for itself, so takes no rasteriser: a combiner only, as CUPS would copy and staple each of a
			// job's documents on its own (ADR 0087)
			PdfCombiner                        = pdfCombiner,
			Logger                             = logger
		};

		bool isSupported = endpoint.IsExplicit || platform != CupsPlatform.Other;

		return new CupsPrintSystem(context, endpoint, isSupported, client);
	}

	/// <summary>
	/// Creates a print system whose every request fails, saying why, so the catalog can still offer the other print
	/// systems' printers.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <param name="endpoint">Where the server is.</param>
	/// <param name="client">The client that fails each request.</param>
	/// <param name="logger">The logger.</param>
	/// <returns>The print system.</returns>
	private static CupsPrintSystem CreateFailing(CupsOptions options, CupsEndpoint endpoint, InvalidServerIppClient client, ILogger logger)
	{
		IppPrintContext failingContext = new IppPrintContext
		{
			Client               = client,
			RequestingUserName   = CupsPrintSystemFactory.GetRequestingUserName(options),
			DocumentFormats      = IppDocumentFormats.Cups,
			VendorOptionPrefixes = IppVendorAttributeMapper.CupsPrefixes,
			IsCups               = true,
			Logger               = logger
		};

		return new CupsPrintSystem(failingContext, endpoint, isSupported: true, ownedClient: null);
	}

	/// <summary>
	/// Says why Kerberos can't name the server's principal, if it can't: it's on, the server is reached over TCP at
	/// an IP address or a <c>.local</c> name, and no principal is given.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <param name="endpoint">Where the server is.</param>
	/// <returns>The message, or <see langword="null"/> when Kerberos is off or can name it.</returns>
	private static string? FindKerberosProblem(CupsOptions options, CupsEndpoint endpoint)
	{
		return options.Kerberos is null || endpoint.SocketPath is not null
			? null
			: KerberosAuthentication.FindTargetProblem(options.Kerberos.ServicePrincipalName, endpoint.ServerUri);
	}

	/// <summary>
	/// Works out how requests to the server are protected.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <param name="endpoint">Where the server is.</param>
	/// <returns>Whether to use TLS, the credentials to send, and how to check the server's certificate.</returns>
	/// <exception cref="ArgumentException">The credentials have no user name, or one containing a colon; or Kerberos
	/// is set without a principal for a server given by IP address or <c>.local</c> name.</exception>
	internal static IppConnectionSecurity CreateConnectionSecurity(CupsOptions options, CupsEndpoint endpoint)
	{
		NetworkCredential? credentials = options.Credentials;

		if (credentials is not null)
		{
			CupsPrintSystemFactory.ValidateCredentials(credentials);
		}

		// Kerberos only over TCP: cupsd doesn't ask for authentication on its local socket (ADR 0086). With it, the
		// user name and password get a ticket, and are never sent as Basic
		KerberosAuthentication? kerberos = null;

		if (options.Kerberos is not null && endpoint.SocketPath is null)
		{
			KerberosAuthentication.ValidateTarget(options.Kerberos.ServicePrincipalName, endpoint.ServerUri, nameof(options));
			kerberos = new KerberosAuthentication(options.Kerberos, credentials);
		}

		// The local socket is never encrypted. Over TCP, Automatic keeps the password, or the token, from travelling
		// in clear text
		bool useTls = endpoint.SocketPath is null && options.Encryption switch
		{
			CupsEncryption.Always => true,
			CupsEncryption.Never => false,
			_ => credentials is not null || kerberos is not null,
		};

		return new IppConnectionSecurity
		{
			UseTls                              = useTls,
			// Not over the local socket, where no token is sent: the credentials go as Basic there, as without Kerberos
			Credentials                         = kerberos is null ? credentials : null,
			Kerberos                            = kerberos,
			// Over TCP, a server that asks for Kerberos is told apart, so the error can say to turn it on (ADR 0086)
			KerberosOptionName                  = endpoint.SocketPath is null ? CupsPrintSystemFactory.KerberosOptionName : null,
			ServerCertificateValidationCallback = options.ServerCertificateValidationCallback
		};
	}

	/// <summary>
	/// Checks the options as creating the print system does, without creating anything or looking for the scheduler;
	/// so dependency injection can report a mistake when it is registered rather than when the catalog is first
	/// resolved.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <exception cref="ArgumentException"><see cref="CupsOptions.Server"/> isn't a socket path or host[:port], or
	/// the credentials have no user name, or one containing a colon, or Kerberos is set without a principal for a
	/// server given by IP address or <c>.local</c> name.</exception>
	internal static void ValidateOptions(CupsOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		// Only the configured server is parsed: the environment's is reported per request, and no socket is looked for
		if (!string.IsNullOrWhiteSpace(options.Server))
		{
			_ = CupsEndpoint.Resolve(options.Server, environmentServer: null, socketExists: _ => false, CupsPlatform.Other);
		}

		if (options.Credentials is not null)
		{
			CupsPrintSystemFactory.ValidateCredentials(options.Credentials);
		}

		// A principal can't be named from an IP address. The environment's server is checked when the print system
		// is created, as it may name a socket
		if (options.Kerberos is not null && !string.IsNullOrWhiteSpace(options.Server))
		{
			CupsEndpoint endpoint = CupsEndpoint.Resolve(options.Server, environmentServer: null, socketExists: _ => false, CupsPlatform.Other);

			if (endpoint.SocketPath is null)
			{
				KerberosAuthentication.ValidateTarget(options.Kerberos.ServicePrincipalName, endpoint.ServerUri, nameof(options));
			}
		}
	}

	/// <summary>
	/// Works out the user name to send as <c>requesting-user-name</c>.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <returns><see cref="CupsOptions.UserName"/> if set, otherwise the credentials' user name, otherwise the
	/// operating-system user name.</returns>
	internal static string GetRequestingUserName(CupsOptions options)
	{
		// CUPS uses the authenticated user once a request is authenticated, so match it
		return options.UserName ?? options.Credentials?.UserName ?? Environment.UserName;
	}

	/// <summary>
	/// Checks the credentials can be sent with HTTP Basic authentication, with messages naming
	/// <see cref="CupsOptions"/>.
	/// </summary>
	/// <param name="credentials">The credentials.</param>
	/// <exception cref="ArgumentException">The user name is missing or contains a colon.</exception>
	private static void ValidateCredentials(NetworkCredential credentials)
	{
		BasicAuthentication.ValidateCredentials
		(
			credentials,
			ExceptionMessages.CredentialsWithoutUserName,
			ExceptionMessages.CredentialsUserNameHasColon
		);
	}

	/// <summary>
	/// Identifies the current operating system.
	/// </summary>
	/// <returns>The platform.</returns>
	private static CupsPlatform GetCurrentPlatform()
	{
		if (OperatingSystem.IsLinux())
		{
			return CupsPlatform.Linux;
		}

		return OperatingSystem.IsMacOS() ? CupsPlatform.MacOS : CupsPlatform.Other;
	}
}
