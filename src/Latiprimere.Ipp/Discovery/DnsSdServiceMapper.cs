namespace Latiprimere.Ipp.Discovery;

/// <summary>
/// Turns DNS-SD announcements of IPP printers into printer URIs and details, following the IPP Everywhere and
/// Bonjour Printing conventions for TXT keys.
/// </summary>
internal static class DnsSdServiceMapper
{
	/// <summary>The DNS-SD service type for plain IPP.</summary>
	internal const string IppServiceType = "_ipp._tcp";

	/// <summary>The DNS-SD service type for IPP over TLS.</summary>
	internal const string IppsServiceType = "_ipps._tcp";

	/// <summary>The resource path used when a printer doesn't announce <c>rp</c>.</summary>
	internal const string DefaultResourcePath = "ipp/print";

	/// <summary>TXT key: resource path.</summary>
	private const string ResourcePathKey = "rp";

	/// <summary>TXT key: make and model.</summary>
	private const string MakeAndModelKey = "ty";

	/// <summary>TXT key: location.</summary>
	private const string LocationKey = "note";

	/// <summary>TXT key: comma-separated document formats.</summary>
	private const string DocumentFormatsKey = "pdl";

	/// <summary>TXT key: the printer's UUID, the same value as its <c>printer-uuid</c> attribute.</summary>
	private const string UuidKey = "UUID";

	/// <summary>
	/// Builds a discovered printer from an announcement.
	/// </summary>
	/// <param name="service">The announcement.</param>
	/// <returns>The printer, or <see langword="null"/> if the announcement has no usable address, port or
	/// resource path.</returns>
	/// <remarks>
	/// Announcements come from anyone on the local network, so one that doesn't make a valid URI is skipped rather
	/// than thrown about. This also runs on the mDNS browser's own thread, where an exception could end the process.
	/// </remarks>
	internal static DiscoveredIppPrinter? ToDiscoveredPrinter(DnsSdService service)
	{
		ArgumentNullException.ThrowIfNull(service);

		Dictionary<string, string> txt = DnsSdText.Parse(service.Txt);
		string resourcePath = txt.GetValueOrDefault(DnsSdServiceMapper.ResourcePathKey, DnsSdServiceMapper.DefaultResourcePath);
		bool isSecure = service.ServiceType.StartsWith(DnsSdServiceMapper.IppsServiceType, StringComparison.OrdinalIgnoreCase);
		string scheme = isSecure ? "ipps" : "ipp";
		Uri? printerUri = DnsSdAddress.TryCreateUri(service, scheme, resourcePath);

		if (printerUri is null)
		{
			return null;
		}

		return new DiscoveredIppPrinter
		{
			InstanceName    = service.Instance,
			PrinterUri      = printerUri,
			MakeAndModel    = DnsSdText.NullIfBlank(txt.GetValueOrDefault(DnsSdServiceMapper.MakeAndModelKey)),
			Location        = DnsSdText.NullIfBlank(txt.GetValueOrDefault(DnsSdServiceMapper.LocationKey)),
			DocumentFormats = DnsSdText.SplitList(txt.GetValueOrDefault(DnsSdServiceMapper.DocumentFormatsKey)),
			Uuid            = DnsSdText.NormalizeUuid(txt.GetValueOrDefault(DnsSdServiceMapper.UuidKey))
		};
	}
}
