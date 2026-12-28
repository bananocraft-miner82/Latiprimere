using System.ComponentModel;
using System.Net.Sockets;
using Latiprimere.Scanning.Escl.Discovery;
using Latiprimere.Scanning.Escl.Protocol;
using Latiprimere.Scanning.Escl.Resources;

namespace Latiprimere.Scanning.Escl;

/// <summary>
/// Scanners on the network that speak eSCL.
/// </summary>
/// <remarks>
/// Scanners found on the network are identified by the name they announce (<c>escl:dnssd:</c>), as their address may
/// change; configured ones by their URI (<c>escl:http://...</c>).
/// </remarks>
internal sealed class EsclScanSystem : IScanSystem
{
	/// <summary>The start of every scanner's identifier, followed by its URI.</summary>
	internal const string UriIdPrefix = "escl:";

	/// <summary>The start of the identifier of a scanner found on the network, followed by its name.</summary>
	internal const string NameIdPrefix = "escl:dnssd:";

	private readonly EsclContext context;             // The client and the rest
	private readonly EsclAccess access;               // Certificates, encryption and passwords
	private readonly IScannerDiscovery discovery;     // Finds scanners on the network
	private readonly bool isDiscoveryEnabled;         // Whether listing searches the network
	private readonly TimeSpan discoveryDuration;      // The longest each search takes
	private readonly List<Uri> configuredUris;        // Scanners listed even if they aren't found, normalised
	private readonly bool allowsAnyScannerUri;        // Whether a lookup may name any URI
	private readonly bool allowsPlainHttpAfterHttps;  // Whether a scanner reached over HTTPS may fall back
	private readonly KnownScanners known = new KnownScanners(); // Those seen on the network

	/// <summary>
	/// Initialises a new instance of the <see cref="EsclScanSystem"/> class.
	/// </summary>
	/// <param name="context">The client, disposed with this scan system, and the rest.</param>
	/// <param name="access">Certificates, encryption and passwords.</param>
	/// <param name="discovery">Finds scanners on the network.</param>
	/// <param name="options">The application's options, copied.</param>
	internal EsclScanSystem(EsclContext context, EsclAccess access, IScannerDiscovery discovery, EsclOptions options)
	{
		this.context = context;
		this.access = access;
		this.discovery = discovery;
		this.isDiscoveryEnabled = options.EnableDiscovery;
		this.discoveryDuration = options.DiscoveryDuration;
		this.configuredUris = options.ScannerUris.Select(EsclAddress.Normalize).Distinct().ToList();
		this.allowsAnyScannerUri = options.AllowAnyScannerUri;
		this.allowsPlainHttpAfterHttps = options.AllowPlainHttpAfterHttps;
	}

	/// <inheritdoc/>
	public string Name
	{
		get
		{
			return "eSCL";
		}
	}

	/// <inheritdoc/>
	public bool IsSupported
	{
		get
		{
			return true;
		}
	}

	/// <inheritdoc/>
	/// <remarks>Scanners aren't asked anything: what is known of each is what it announces.</remarks>
	public async Task<IReadOnlyList<ScannerInfo>> GetScannersAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<DiscoveredScanner> discovered = [];

		if (this.isDiscoveryEnabled)
		{
			try
			{
				discovered = await this.discovery.DiscoverAsync(this.discoveryDuration, cancellationToken).ConfigureAwait(false);
			}
			catch (Exception exception) when (EsclScanSystem.IsSearchFailure(exception))
			{
				// A machine whose network can't take multicast, for one: the configured scanners are still listed
				EsclLog.DiscoveryFailed(this.context.Logger, exception);
			}
		}

		foreach (DiscoveredScanner scanner in discovered)
		{
			this.known.Remember(scanner);
		}

		// A scanner both found and configured keeps the identifier the application chose
		IEnumerable<ScannerInfo> found = discovered
			.Where(scanner => !this.configuredUris.Exists(uri => EsclScanSystem.IsAt(scanner, uri)))
			.Select(scanner => EsclScanSystem.CreateInfo(EsclScanSystem.NameIdPrefix + scanner.InstanceName, scanner.InstanceName, scanner));

		IEnumerable<ScannerInfo> configured = this.configuredUris.Select
		(
			uri =>
			{
				DiscoveredScanner? announced = discovered.FirstOrDefault(scanner => EsclScanSystem.IsAt(scanner, uri));

				return EsclScanSystem.CreateInfo(EsclScanSystem.UriIdPrefix + uri.AbsoluteUri, announced?.InstanceName ?? uri.Host, announced);
			}
		);

		return found.Concat(configured).ToList();
	}

	/// <inheritdoc/>
	public async Task<IScanner?> FindScannerAsync(string scannerId, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(scannerId);

		if (scannerId.StartsWith(EsclScanSystem.NameIdPrefix, StringComparison.Ordinal))
		{
			string name = scannerId[EsclScanSystem.NameIdPrefix.Length..];

			return name.Length == 0 ? null : await this.FindByNameAsync(scannerId, name, cancellationToken).ConfigureAwait(false);
		}

		if (!scannerId.StartsWith(EsclScanSystem.UriIdPrefix, StringComparison.Ordinal)
			|| !Uri.TryCreate(scannerId[EsclScanSystem.UriIdPrefix.Length..], UriKind.Absolute, out Uri? uri)
			|| !EsclAddress.IsScannerUri(uri)
			|| uri.UserInfo.Length > 0)
		{
			return null;
		}

		Uri scannerUri = EsclAddress.Normalize(uri);

		// Only known addresses are contacted, unless the application allows any: an identifier from outside it could
		// otherwise name an internal service
		if (!this.allowsAnyScannerUri && !this.configuredUris.Contains(scannerUri) && !this.known.HasAddress(scannerUri))
		{
			return null;
		}

		EsclCapabilities? capabilities = await this.ReadAsync(scannerUri, cancellationToken).ConfigureAwait(false);

		return capabilities is null ? null : this.CreateScanner(scannerId, scannerUri, capabilities.MakeAndModel ?? scannerUri.Host, capabilities, null);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.context.Client.Dispose();
	}

	/// <summary>
	/// Describes a scanner from what it announces.
	/// </summary>
	/// <param name="id">Its identifier.</param>
	/// <param name="name">Its name.</param>
	/// <param name="announced">What it announces, or <see langword="null"/>.</param>
	/// <returns>The description.</returns>
	private static ScannerInfo CreateInfo(string id, string name, DiscoveredScanner? announced)
	{
		return new ScannerInfo
		{
			Id           = id,
			Name         = name,
			Location     = announced?.Location,
			MakeAndModel = announced?.MakeAndModel
		};
	}

	/// <summary>
	/// Tells whether a scanner is at an address.
	/// </summary>
	/// <param name="scanner">The scanner.</param>
	/// <param name="uri">The normalised address.</param>
	/// <returns>Whether it announces it.</returns>
	private static bool IsAt(DiscoveredScanner scanner, Uri uri)
	{
		return scanner.ScannerUri == uri || scanner.SecureUri == uri;
	}

	/// <summary>
	/// Tells whether an exception is this machine's failing to search the network.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsSearchFailure(Exception exception)
	{
		return exception is SocketException or IOException or Win32Exception or UnauthorizedAccessException;
	}

	/// <summary>
	/// Tells whether an HTTPS address couldn't be opened, so nothing was sent to it.
	/// </summary>
	/// <param name="exception">How asking it failed.</param>
	/// <returns>Whether it is that, not the scanner's refusing something.</returns>
	private static bool IsNotOpened(ScanException exception)
	{
		return exception is ScannerUnreachableException or ScanCertificateException
			   || exception.InnerException is HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError };
	}

	/// <summary>
	/// Looks for a scanner by its name: where it was last seen, then by searching the network.
	/// </summary>
	/// <param name="scannerId">Its identifier.</param>
	/// <param name="name">Its name.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The scanner, or <see langword="null"/> if none announces the name.</returns>
	/// <exception cref="ScanException">It couldn't be reached as it must be, or the network couldn't be searched.</exception>
	private async Task<EsclScanner?> FindByNameAsync(string scannerId, string name, CancellationToken cancellationToken)
	{
		(DiscoveredScanner? before, bool reachedOverHttps) = this.known.Find(name);

		// Where it was, if the scanner there says it is the same one: another may have its address now. One that doesn't
		// say is searched for each time, as an HP ENVY 5540 is
		if (before?.Uuid is not null)
		{
			foreach (Uri address in this.GetAddresses(before, reachedOverHttps))
			{
				EsclCapabilities? found = await this.TryReadKnownAsync(address, cancellationToken).ConfigureAwait(false);

				if (found is not null && found.Uuid == before.Uuid)
				{
					return this.CreateFound(scannerId, address, found, before);
				}
			}
		}

		DiscoveredScanner? scanner;

		try
		{
			scanner = await this.discovery.ResolveAsync(name, this.access.PrefersHttps, this.discoveryDuration, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (EsclScanSystem.IsSearchFailure(exception))
		{
			throw new ScanException(ExceptionMessages.FormatNameSearchFailed(name), exception);
		}

		if (scanner is null)
		{
			return null;
		}

		this.known.Remember(scanner);

		return await this.ReadAnnouncedAsync(scannerId, scanner, reachedOverHttps, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Gives the addresses to try a scanner at, in order.
	/// </summary>
	/// <param name="scanner">The scanner.</param>
	/// <param name="reachedOverHttps">Whether it has been reached over HTTPS.</param>
	/// <returns>Its HTTPS address first where that is preferred, and only that where it is required; none if it is and
	/// there is none.</returns>
	private List<Uri> GetAddresses(DiscoveredScanner scanner, bool reachedOverHttps)
	{
		Uri? secure = scanner.SecureUri ?? (scanner.ScannerUri.Scheme == "https" ? scanner.ScannerUri : null);

		if (this.RequiresHttps(reachedOverHttps))
		{
			return secure is null ? [] : [secure];
		}

		return this.access.PrefersHttps && scanner.SecureUri is not null ? [scanner.SecureUri, scanner.ScannerUri] : [scanner.ScannerUri];
	}

	/// <summary>
	/// Tells whether a scanner may be reached only over HTTPS.
	/// </summary>
	/// <param name="reachedOverHttps">Whether it has been before.</param>
	/// <returns>Whether plain HTTP is refused for it.</returns>
	private bool RequiresHttps(bool reachedOverHttps)
	{
		return this.access.RequiresEncryption || (this.access.PrefersHttps && reachedOverHttps && !this.allowsPlainHttpAfterHttps);
	}

	/// <summary>
	/// Reads a scanner just found on the network, over plain HTTP only if it may be and its HTTPS address can't be opened.
	/// </summary>
	/// <param name="scannerId">Its identifier.</param>
	/// <param name="scanner">What it announces.</param>
	/// <param name="reachedOverHttps">Whether it has been reached over HTTPS.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The scanner, or <see langword="null"/> if what is there isn't one.</returns>
	/// <exception cref="ScanException">It couldn't be reached as it must be.</exception>
	private async Task<EsclScanner?> ReadAnnouncedAsync(string scannerId, DiscoveredScanner scanner, bool reachedOverHttps, CancellationToken cancellationToken)
	{
		List<Uri> addresses = this.GetAddresses(scanner, reachedOverHttps);

		if (addresses.Count == 0)
		{
			throw new ScanException
			(
				this.access.RequiresEncryption
					? ExceptionMessages.FormatAnnouncedWithoutHttps(scanner.InstanceName, scanner.ScannerUri)
					: ExceptionMessages.FormatNoLongerAnnouncedWithHttps(scanner.InstanceName, scanner.ScannerUri)
			);
		}

		EsclCapabilities? capabilities;
		Uri address = addresses[0];

		try
		{
			capabilities = await this.ReadAsync(address, cancellationToken).ConfigureAwait(false);
		}
		catch (ScanException exception) when (addresses.Count > 1 && EsclScanSystem.IsNotOpened(exception))
		{
			EsclLog.SecureAddressUnusable(this.context.Logger, address, addresses[1], exception);
			address = addresses[1];
			capabilities = await this.ReadAsync(address, cancellationToken).ConfigureAwait(false);
		}

		return capabilities is null ? null : this.CreateFound(scannerId, address, capabilities, scanner);
	}

	/// <summary>
	/// Makes a scanner found on the network, remembering it if it was reached over HTTPS.
	/// </summary>
	/// <param name="scannerId">Its identifier.</param>
	/// <param name="address">The address it answered at.</param>
	/// <param name="capabilities">What it can do.</param>
	/// <param name="announced">What it announces.</param>
	/// <returns>The scanner.</returns>
	private EsclScanner CreateFound(string scannerId, Uri address, EsclCapabilities capabilities, DiscoveredScanner announced)
	{
		if (address.Scheme == "https")
		{
			this.known.RememberReachedOverHttps(announced.InstanceName);
		}

		return this.CreateScanner(scannerId, address, announced.InstanceName, capabilities, announced.Location);
	}

	/// <summary>
	/// Makes a scanner.
	/// </summary>
	/// <param name="scannerId">Its identifier.</param>
	/// <param name="address">Its normalised address.</param>
	/// <param name="name">Its name.</param>
	/// <param name="capabilities">What it can do.</param>
	/// <param name="location">Where it is, if known.</param>
	/// <returns>The scanner.</returns>
	private EsclScanner CreateScanner(string scannerId, Uri address, string name, EsclCapabilities capabilities, string? location)
	{
		ScannerInfo info = new ScannerInfo
		{
			Id           = scannerId,
			Name         = name,
			Location     = location,
			MakeAndModel = capabilities.MakeAndModel
		};

		return new EsclScanner(this.context, address, info, capabilities);
	}

	/// <summary>
	/// Asks what is at an address for its capabilities.
	/// </summary>
	/// <param name="address">The normalised address.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The capabilities, or <see langword="null"/> if there is no scanner there, but something answers.</returns>
	/// <exception cref="ScanException">It didn't answer, or refused.</exception>
	private async Task<EsclCapabilities?> ReadAsync(Uri address, CancellationToken cancellationToken)
	{
		try
		{
			return await this.context.Client.GetCapabilitiesAsync(address, cancellationToken).ConfigureAwait(false);
		}
		catch (ScanException exception) when (exception.NativeErrorCode == 404)
		{
			return null;
		}
	}

	/// <summary>
	/// Asks a scanner where it was last seen, for a short time only.
	/// </summary>
	/// <param name="address">The normalised address.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The capabilities, or <see langword="null"/> if they couldn't be read, for whatever reason: the search says
	/// which.</returns>
	private async Task<EsclCapabilities?> TryReadKnownAsync(Uri address, CancellationToken cancellationToken)
	{
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeout.CancelAfter(this.context.Client.Timings.KnownAddressTimeout);

		try
		{
			return await this.context.Client.GetCapabilitiesAsync(address, timeout.Token).ConfigureAwait(false);
		}
		catch (ScanException)
		{
			return null;
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			return null;
		}
	}
}
