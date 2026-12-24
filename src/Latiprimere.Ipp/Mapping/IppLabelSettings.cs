using Latiprimere.Ipp.Resources;
using SharpIpp.Protocol.Models;
using IppRange = SharpIpp.Protocol.Models.Range;

namespace Latiprimere.Ipp.Mapping;

/// <summary>
/// What a label printer lists for darkness, print speed and media tracking (ADR 0084), none of which SharpIppNext
/// models, so they are read from the attributes as they were encoded and sent beside the typed request.
/// </summary>
internal sealed record IppLabelSettings
{
	/// <summary>A printer that lists none of them.</summary>
	internal static readonly IppLabelSettings None = new IppLabelSettings();

	/// <summary>The attributes read for these settings.</summary>
	internal static readonly string[] Attributes =
	[
		IppLabelSettings.PrintDarknessSupported,
		IppLabelSettings.PrintSpeedSupported,
		IppLabelSettings.MediaTrackingSupported,
	];

	/// <summary>The darkness steps the printer has, across the whole range (PWG 5100.13).</summary>
	internal const string PrintDarknessSupported = "print-darkness-supported";

	/// <summary>The speeds the printer takes, in hundredths of a millimetre per second, single and in ranges
	/// (PWG 5100.13).</summary>
	internal const string PrintSpeedSupported = "print-speed-supported";

	/// <summary>How the printer finds where each label starts (PWG 5100.13).</summary>
	internal const string MediaTrackingSupported = "media-tracking-supported";

	/// <summary>The darkness's attribute, from -100 to 100 against the printer's setting.</summary>
	internal const string PrintDarkness = "print-darkness";

	/// <summary>The speed's attribute, in hundredths of a millimetre per second.</summary>
	internal const string PrintSpeed = "print-speed";

	/// <summary>The tracking's member of <c>media-col</c>.</summary>
	internal const string MediaTrackingMember = "media-tracking";

	/// <summary>Hundredths of a millimetre in a millimetre, as <c>print-speed</c> counts.</summary>
	private const double HundredthsPerMillimetre = 100;

	/// <summary>Gets the darkness steps the printer has; <see langword="null"/> or 0 where it takes no darkness.</summary>
	public int? DarknessLevels { get; init; }

	/// <summary>Gets the speeds the printer lists, in hundredths of a millimetre per second, lowest and highest.</summary>
	public IReadOnlyList<(int Lower, int Upper)> SpeedsListed { get; init; } = Array.Empty<(int, int)>();

	/// <summary>Gets the printer's <c>media-tracking-supported</c> values.</summary>
	public IReadOnlyCollection<string> TrackingsListed { get; init; } = Array.Empty<string>();

	/// <summary>
	/// Tells whether a job sets any of these settings.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <returns>Whether it does.</returns>
	internal static bool AnySet(PrintOptions options)
	{
		return options.Darkness is not null
			   || options.PrintSpeed is not null
			   || options.MediaTracking != MediaTracking.PrinterDefault;
	}

	/// <summary>
	/// Reads what a printer lists from its attributes as they were encoded.
	/// </summary>
	/// <param name="byName">The top-level attributes, by name.</param>
	/// <returns>What it lists.</returns>
	internal static IppLabelSettings FromAttributes(Dictionary<string, List<IppAttribute>> byName)
	{
		ArgumentNullException.ThrowIfNull(byName);

		List<IppAttribute> darkness = byName.GetValueOrDefault(IppLabelSettings.PrintDarknessSupported) ?? [];
		List<IppAttribute> speeds = byName.GetValueOrDefault(IppLabelSettings.PrintSpeedSupported) ?? [];
		List<IppAttribute> trackings = byName.GetValueOrDefault(IppLabelSettings.MediaTrackingSupported) ?? [];

		return new IppLabelSettings
		{
			DarknessLevels  = darkness.Count > 0 ? darkness[0].Value as int? : null,
			SpeedsListed    = speeds
				.Select(attribute => attribute.Value switch
				{
					int speed      => ((int Lower, int Upper)?)(speed, speed),
					IppRange range => ((int Lower, int Upper)?)(range.Lower, range.Upper),
					_              => null,
				})
				.OfType<(int Lower, int Upper)>()

				// A range from standstill holds every speed Latiprimere can send above it, from one hundredth; one with
				// no speed above zero holds none
				.Where(range => range.Upper >= 1 && range.Lower <= range.Upper)
				.Select(range => (Lower: Math.Max(range.Lower, 1), range.Upper))
				.ToList(),
			TrackingsListed = trackings.Select(attribute => attribute.Value).OfType<string>().ToList()
		};
	}

	/// <summary>
	/// Maps a media tracking to its IPP keyword.
	/// </summary>
	/// <param name="tracking">The tracking.</param>
	/// <returns>The keyword, or <see langword="null"/> for the printer's default.</returns>
	internal static string? ToKeyword(MediaTracking tracking)
	{
		return tracking switch
		{
			MediaTracking.Continuous => "continuous",
			MediaTracking.Gap        => "gap",
			MediaTracking.Mark       => "mark",
			MediaTracking.Web        => "web",
			_                        => null,
		};
	}

	/// <summary>
	/// Converts a speed to <c>print-speed</c>'s hundredths of a millimetre per second.
	/// </summary>
	/// <param name="millimetresPerSecond">The speed, from <see cref="PrintOptions.MinimumPrintSpeed"/> to
	/// <see cref="PrintOptions.MaximumPrintSpeed"/>.</param>
	/// <returns>The hundredths, rounded.</returns>
	internal static int ToHundredths(double millimetresPerSecond)
	{
		return (int)Math.Round(millimetresPerSecond * IppLabelSettings.HundredthsPerMillimetre, MidpointRounding.AwayFromZero);
	}

	/// <summary>
	/// Lists the speeds the printer takes, as <see cref="PrinterCapabilities.PrintSpeeds"/> gives them.
	/// </summary>
	/// <returns>The ranges, in millimetres per second, in the printer's order.</returns>
	internal List<PrintSpeedRange> ListPrintSpeeds()
	{
		return this.SpeedsListed
			.Select(range => new PrintSpeedRange
			{
				MinMillimetersPerSecond = range.Lower / IppLabelSettings.HundredthsPerMillimetre,
				MaxMillimetersPerSecond = range.Upper / IppLabelSettings.HundredthsPerMillimetre
			})
			.ToList();
	}

	/// <summary>
	/// Lists how the printer can find where each label starts, as <see cref="PrinterCapabilities.MediaTrackings"/>
	/// gives them.
	/// </summary>
	/// <returns>Those it lists, in the enum's order.</returns>
	internal List<MediaTracking> ListMediaTrackings()
	{
		return Enum.GetValues<MediaTracking>()
			.Where(tracking => IppLabelSettings.ToKeyword(tracking) is { } keyword && this.TrackingsListed.Contains(keyword, StringComparer.Ordinal))
			.ToList();
	}

	/// <summary>
	/// Finds why the printer can't take a job's label settings, before anything is sent.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="printerAddress">The printer's address, without credentials, for the message.</param>
	/// <returns>The exception to refuse the job with, or <see langword="null"/> if the printer takes them all.</returns>
	internal Exception? FindRefusal(PrintOptions options, string printerAddress)
	{
		ArgumentNullException.ThrowIfNull(options);

		if (options.Darkness is not null && this.DarknessLevels is not > 0)
		{
			return new OfficeSettingNotSupportedException(ExceptionMessages.FormatDarknessNotSupported(printerAddress));
		}

		// Judged as PrinterCapabilities.PrintSpeeds judges it, so a caller who checked them first isn't refused
		if (options.PrintSpeed is { } speed)
		{
			if (!this.ListPrintSpeeds().Any(range => range.Contains(speed)))
			{
				return new OfficeSettingNotSupportedException(ExceptionMessages.FormatPrintSpeedNotSupported(printerAddress, speed));
			}
		}

		if (IppLabelSettings.ToKeyword(options.MediaTracking) is { } keyword && !this.TrackingsListed.Contains(keyword, StringComparer.Ordinal))
		{
			return new OfficeSettingNotSupportedException(ExceptionMessages.FormatMediaTrackingNotSupported(printerAddress, options.MediaTracking));
		}

		return null;
	}

	/// <summary>
	/// Creates the attributes for a job's label settings, which <see cref="FindRefusal"/> has found the printer takes.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <returns>Darkness and speed in the job group, and the tracking as a member of <c>media-col</c>.</returns>
	internal static IppVendorAttributes ToAttributes(PrintOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		List<IppAttribute> job = [];
		List<IppAttribute> mediaCol = [];

		if (options.Darkness is { } darkness)
		{
			job.Add(new IppAttribute(Tag.Integer, IppLabelSettings.PrintDarkness, darkness));
		}

		if (options.PrintSpeed is { } speed)
		{
			job.Add(new IppAttribute(Tag.Integer, IppLabelSettings.PrintSpeed, IppLabelSettings.ToHundredths(speed)));
		}

		// A member of media-col is its name, as memberAttrName with no name of its own, then its value (RFC 8010,
		// section 3.1.6), which the typed request's media-col doesn't model (OL-1)
		if (IppLabelSettings.ToKeyword(options.MediaTracking) is { } keyword)
		{
			mediaCol.Add(new IppAttribute(Tag.MemberAttrName, string.Empty, IppLabelSettings.MediaTrackingMember));
			mediaCol.Add(new IppAttribute(Tag.Keyword, string.Empty, keyword));
		}

		return new IppVendorAttributes { Job = job, MediaColMembers = mediaCol };
	}

	/// <summary>
	/// Lists the names of the attributes a job's label settings send, so a vendor option can't send them too. The
	/// tracking goes in <c>media-col</c>, which the typed request names when it sends it.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <returns>The names.</returns>
	internal static IEnumerable<string> SentNames(PrintOptions options)
	{
		if (options.Darkness is not null)
		{
			yield return IppLabelSettings.PrintDarkness;
		}

		if (options.PrintSpeed is not null)
		{
			yield return IppLabelSettings.PrintSpeed;
		}
	}
}
