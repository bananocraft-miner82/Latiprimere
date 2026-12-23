using System.Text;
using Latiprimere.Ipp.Resources;
using SharpIpp.Protocol.Models;

namespace Latiprimere.Ipp.Mapping;

/// <summary>
/// What a printer lists for a PIN, accounting, banner pages and what the pages hold (ADR 0084), read before a job
/// that sets one, so a job is refused rather than printed at once for anyone to collect, or charged to no one.
/// </summary>
internal sealed record IppOfficeSettings
{
	/// <summary>The attributes read for these settings.</summary>
	internal static readonly string[] Attributes =
	[
		IppOfficeSettings.JobPasswordSupported,
		IppOfficeSettings.JobPasswordRepertoireConfigured,
		IppOfficeSettings.JobAccountIdSupported,
		IppOfficeSettings.JobAccountingUserIdSupported,
		IppOfficeSettings.JobSheetsSupported,
		IppOfficeSettings.PrintContentOptimizeSupported,
		IppOfficeSettings.PrinterType,
		.. IppLabelSettings.Attributes
	];

	/// <summary>The longest PIN the printer takes, 0 for none (PWG 5100.11).</summary>
	internal const string JobPasswordSupported = "job-password-supported";

	/// <summary>The characters the printer's PIN takes, which SharpIppNext doesn't model (IPP WG, 2016).</summary>
	internal const string JobPasswordRepertoireConfigured = "job-password-repertoire-configured";

	/// <summary>Whether the printer takes an account (PWG 5100.7).</summary>
	internal const string JobAccountIdSupported = "job-account-id-supported";

	/// <summary>Whether the printer takes the person charged (PWG 5100.7).</summary>
	internal const string JobAccountingUserIdSupported = "job-accounting-user-id-supported";

	/// <summary>The banner pages the printer prints (RFC 8011, PWG 5100.3 and 5100.7).</summary>
	internal const string JobSheetsSupported = "job-sheets-supported";

	/// <summary>What the printer renders pages to suit (PWG 5100.7).</summary>
	internal const string PrintContentOptimizeSupported = "print-content-optimize-supported";

	/// <summary>The PIN's attribute, an operation attribute (PWG 5100.11), which SharpIppNext's typed request
	/// would put in the job group.</summary>
	internal const string JobPassword = "job-password";

	/// <summary>How the PIN is sent: as it is (D2).</summary>
	internal const string JobPasswordEncryption = "job-password-encryption";

	/// <summary>The account's attribute.</summary>
	internal const string JobAccountId = "job-account-id";

	/// <summary>The person charged's attribute.</summary>
	internal const string JobAccountingUserId = "job-accounting-user-id";

	/// <summary>The banner pages' attribute.</summary>
	internal const string JobSheets = "job-sheets";

	/// <summary>What the pages hold's attribute.</summary>
	internal const string PrintContentOptimize = "print-content-optimize";

	/// <summary>
	/// CUPS's own <c>printer-type</c>, which only a CUPS queue lists, so a CUPS queue reached as a plain IPP printer is
	/// still sent CUPS's banners (S-03 of the ADR 0084 audit). Banner names alone don't tell: ippeveprinter lists them
	/// as names too. SharpIppNext reads it only raw.
	/// </summary>
	internal const string PrinterType = "printer-type";

	/// <summary>CUPS's banner that names the job, at the start or the end.</summary>
	private const string Standard = "standard";

	/// <summary>No banner.</summary>
	private const string NoBanner = "none";

	/// <summary>
	/// The options of ADR 0084 that the IPP printer applies, and a Windows queue's IPP printer, as
	/// <see cref="IPrinter.AppliedOptions"/> lists them.
	/// </summary>
	internal const PrintOptionKinds AppliedOptions = PrintOptionKinds.ReleasePin
													 | PrintOptionKinds.AccountId
													 | PrintOptionKinds.AccountingUserId
													 | PrintOptionKinds.BannerPages
													 | PrintOptionKinds.OptimizeFor
													 | PrintOptionKinds.Booklet
													 | PrintOptionKinds.Darkness
													 | PrintOptionKinds.PrintSpeed
													 | PrintOptionKinds.MediaTracking;

	/// <summary>Gets the longest PIN the printer takes, in bytes; <see langword="null"/> or 0 where it takes none.</summary>
	public int? MaxPinLength { get; init; }

	/// <summary>Gets the characters the printer's PIN takes, such as <c>iana_us-ascii_digits</c>, if it says.</summary>
	public string? PinRepertoire { get; init; }

	/// <summary>Gets whether the printer takes an account, if it says.</summary>
	public bool? TakesAccountId { get; init; }

	/// <summary>Gets whether the printer takes the person charged, if it says.</summary>
	public bool? TakesAccountingUserId { get; init; }

	/// <summary>Gets the printer's <c>job-sheets-supported</c> values.</summary>
	public IReadOnlyCollection<string> JobSheetsListed { get; init; } = Array.Empty<string>();

	/// <summary>Gets the printer's <c>print-content-optimize-supported</c> values.</summary>
	public IReadOnlyCollection<string> ContentOptimizationsListed { get; init; } = Array.Empty<string>();

	/// <summary>Gets a value indicating whether the printer is a CUPS queue, which names its banners.</summary>
	public bool IsCups { get; init; }

	/// <summary>Gets what the printer lists for a label printer's settings; none when read from typed attributes,
	/// which can't carry them.</summary>
	public IppLabelSettings Label { get; init; } = IppLabelSettings.None;

	/// <summary>
	/// Tells whether a job sets any of these settings.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <returns>Whether it does.</returns>
	internal static bool AnySet(PrintOptions options)
	{
		return options.ReleasePin is not null
			   || options.AccountId is not null
			   || options.AccountingUserId is not null
			   || options.BannerPages != BannerPages.PrinterDefault
			   || options.OptimizeFor != ContentOptimization.PrinterDefault
			   || IppLabelSettings.AnySet(options);
	}

	/// <summary>
	/// Reads what a printer lists from its attributes as they were encoded.
	/// </summary>
	/// <param name="attributes">The attributes, read with <see cref="Attributes"/>.</param>
	/// <param name="isCups">Whether the printer is a CUPS queue, as its print system knows; one that lists
	/// <see cref="PrinterType"/> is taken as one too.</param>
	/// <returns>What it lists.</returns>
	internal static IppOfficeSettings FromAttributeList(IReadOnlyList<IppAttribute> attributes, bool isCups)
	{
		ArgumentNullException.ThrowIfNull(attributes);

		Dictionary<string, List<IppAttribute>> byName = IppVendorOptionMapper.GroupTopLevel(attributes);

		return new IppOfficeSettings
		{
			MaxPinLength               = IppOfficeSettings.ReadFirst(byName, IppOfficeSettings.JobPasswordSupported) as int?,
			PinRepertoire              = IppOfficeSettings.ReadStrings(byName, IppOfficeSettings.JobPasswordRepertoireConfigured).FirstOrDefault(),
			TakesAccountId             = IppOfficeSettings.ReadFirst(byName, IppOfficeSettings.JobAccountIdSupported) as bool?,
			TakesAccountingUserId      = IppOfficeSettings.ReadFirst(byName, IppOfficeSettings.JobAccountingUserIdSupported) as bool?,
			JobSheetsListed            = IppOfficeSettings.ReadStrings(byName, IppOfficeSettings.JobSheetsSupported),
			ContentOptimizationsListed = IppOfficeSettings.ReadStrings(byName, IppOfficeSettings.PrintContentOptimizeSupported),
			IsCups                     = isCups || byName.ContainsKey(IppOfficeSettings.PrinterType),
			Label                      = IppLabelSettings.FromAttributes(byName)
		};
	}

	/// <summary>
	/// Checks whether raw attributes list CUPS's <see cref="PrinterType"/>, which typed attributes can't carry.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <returns>Whether the printer is a CUPS queue.</returns>
	internal static bool ListsCupsPrinterType(IReadOnlyList<IppAttribute> attributes)
	{
		ArgumentNullException.ThrowIfNull(attributes);

		return attributes.Any(attribute => attribute.Name == IppOfficeSettings.PrinterType);
	}

	/// <summary>
	/// Reads what a printer lists from its typed attributes, which carry everything but the PIN's characters.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <param name="isCups">Whether the printer is a CUPS queue.</param>
	/// <returns>What it lists.</returns>
	internal static IppOfficeSettings FromAttributes(PrinterDescriptionAttributes attributes, bool isCups)
	{
		ArgumentNullException.ThrowIfNull(attributes);

		return new IppOfficeSettings
		{
			MaxPinLength               = IppValueReader.ReadValue(attributes.JobPasswordSupported),
			TakesAccountId             = IppValueReader.ReadValue(attributes.JobAccountIdSupported),
			TakesAccountingUserId      = IppValueReader.ReadValue(attributes.JobAccountingUserIdSupported),
			JobSheetsListed            = (IppValueReader.ReadReference(attributes.JobSheetsSupported) ?? []).Select(sheets => sheets.Value).ToList(),
			ContentOptimizationsListed = (IppValueReader.ReadReference(attributes.PrintContentOptimizeSupported) ?? []).Select(content => content.Value).ToList(),
			IsCups                     = isCups
		};
	}

	/// <summary>
	/// Maps a setting of what the pages hold to its IPP keywords.
	/// </summary>
	/// <param name="optimization">The setting.</param>
	/// <returns>The keywords, PWG 5100.7's first, or none for the printer's default.</returns>
	/// <remarks>
	/// Printers spell two of them in the plural: an HP Envy 5640 lists <c>graphics</c> and <c>text-and-graphics</c>
	/// where PWG 5100.7 has <c>graphic</c> and <c>text-and-graphic</c>.
	/// </remarks>
	internal static IReadOnlyList<string> ToKeywords(ContentOptimization optimization)
	{
		return optimization switch
		{
			ContentOptimization.Auto            => ["auto"],
			ContentOptimization.Text            => ["text"],
			ContentOptimization.Graphics        => ["graphic", "graphics"],
			ContentOptimization.TextAndGraphics => ["text-and-graphic", "text-and-graphics"],
			ContentOptimization.Photo           => ["photo"],
			_                                   => [],
		};
	}

	/// <summary>
	/// Finds the keyword the printer lists for a setting of what the pages hold.
	/// </summary>
	/// <param name="optimization">The setting.</param>
	/// <returns>The keyword as the printer spells it, or <see langword="null"/> if it lists none, or the setting is
	/// the printer's default.</returns>
	internal string? FindListedKeyword(ContentOptimization optimization)
	{
		return IppOfficeSettings.ToKeywords(optimization).FirstOrDefault(keyword => this.ContentOptimizationsListed.Contains(keyword, StringComparer.Ordinal));
	}

	/// <summary>
	/// Finds the setting that carries a job's PIN, for a refusal to name: <see cref="PrintOptions.ReleasePin"/>, or the
	/// vendor option for <c>job-password</c>.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="vendorPrefixes">The prefixes the job's vendor options are read with.</param>
	/// <returns>The setting's name, or <see langword="null"/> where the job has no PIN.</returns>
	internal static string? FindPinSetting(PrintOptions options, IReadOnlyList<string> vendorPrefixes)
	{
		return options.ReleasePin is not null
			? $"{nameof(PrintOptions)}.{nameof(PrintOptions.ReleasePin)}"
			: IppVendorAttributeMapper.FindOption(options.VendorOptions, vendorPrefixes, IppVendorAttributeMapper.JobPassword)?.Key;
	}

	/// <summary>
	/// Copies what a printer lists for these settings, and for a label printer's, into its capabilities.
	/// </summary>
	/// <param name="capabilities">The capabilities.</param>
	/// <param name="office">What it lists, or <see langword="null"/> where no IPP printer applies them, as for a Windows
	/// queue without one: then none of them.</param>
	/// <returns>The capabilities with them.</returns>
	internal static PrinterCapabilities CopyTo(PrinterCapabilities capabilities, IppOfficeSettings? office)
	{
		IppLabelSettings label = office?.Label ?? IppLabelSettings.None;

		return capabilities with
		{
			MaxReleasePinLength      = office?.MaxPinLength is > 0 ? office.MaxPinLength : null,
			SupportsAccountId        = office is null ? false : office.TakesAccountId,
			SupportsAccountingUserId = office is null ? false : office.TakesAccountingUserId,
			BannerPages              = office?.ListBannerPages() ?? [],
			ContentOptimizations     = office?.ListContentOptimizations() ?? [],
			DarknessLevels           = label.DarknessLevels is > 0 ? label.DarknessLevels : null,
			PrintSpeeds              = label.ListPrintSpeeds(),
			MediaTrackings           = label.ListMediaTrackings()
		};
	}

	/// <summary>
	/// Lists the banner pages the printer prints, as <see cref="PrinterCapabilities.BannerPages"/> gives them.
	/// </summary>
	/// <returns>Those of <see cref="Latiprimere.BannerPages.None"/> to <see cref="Latiprimere.BannerPages.Both"/> it can
	/// be sent, in that order.</returns>
	internal List<BannerPages> ListBannerPages()
	{
		return new[] { BannerPages.None, BannerPages.Start, BannerPages.End, BannerPages.Both }
			.Where(banner => this.ToJobSheets(banner) is not null)
			.ToList();
	}

	/// <summary>
	/// Lists what the printer renders pages to suit, as <see cref="PrinterCapabilities.ContentOptimizations"/> gives it.
	/// </summary>
	/// <returns>The settings, in the enum's order.</returns>
	internal List<ContentOptimization> ListContentOptimizations()
	{
		return Enum.GetValues<ContentOptimization>()
			.Where(optimization => this.FindListedKeyword(optimization) is not null)
			.ToList();
	}

	/// <summary>
	/// Finds why the printer can't take a job's settings, before anything is sent.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="printerAddress">The printer's address, without credentials, for the message.</param>
	/// <returns>The exception to refuse the job with, or <see langword="null"/> if the printer takes them all:
	/// <see cref="NotSupportedException"/> for a setting it doesn't take, and <see cref="ArgumentException"/> for a
	/// PIN of characters it can't take.</returns>
	internal Exception? FindRefusal(PrintOptions options, string printerAddress)
	{
		ArgumentNullException.ThrowIfNull(options);

		if (options.ReleasePin is { } pin && this.FindPinRefusal(pin, printerAddress) is { } refusal)
		{
			return refusal;
		}

		if (options.AccountId is not null && this.TakesAccountId != true)
		{
			return new OfficeSettingNotSupportedException(ExceptionMessages.FormatAccountIdNotSupported(printerAddress));
		}

		if (options.AccountingUserId is not null && this.TakesAccountingUserId != true)
		{
			return new OfficeSettingNotSupportedException(ExceptionMessages.FormatAccountingUserIdNotSupported(printerAddress));
		}

		if (options.BannerPages != BannerPages.PrinterDefault && this.ToJobSheets(options.BannerPages) is null)
		{
			return new OfficeSettingNotSupportedException(ExceptionMessages.FormatBannerPagesNotSupported(printerAddress, options.BannerPages));
		}

		if (options.OptimizeFor != ContentOptimization.PrinterDefault && this.FindListedKeyword(options.OptimizeFor) is null)
		{
			return new OfficeSettingNotSupportedException(ExceptionMessages.FormatOptimizeForNotSupported(printerAddress, options.OptimizeFor));
		}

		return this.Label.FindRefusal(options, printerAddress);
	}

	/// <summary>
	/// Creates the attributes for a job's settings, which <see cref="FindRefusal"/> has found the printer takes.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <returns>The attributes: the PIN in the operation group, and the rest in the job group.</returns>
	internal IppVendorAttributes ToAttributes(PrintOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		List<IppAttribute> operation = [];
		List<IppAttribute> job = [];

		// As bytes, as SharpIppNext writes a string as ASCII; as it is, as hashing a PIN of a few digits protects
		// nothing (D2)
		if (options.ReleasePin is { } pin)
		{
			operation.Add(new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, IppOfficeSettings.JobPassword, Encoding.UTF8.GetBytes(pin)));
			operation.Add(new IppAttribute(Tag.Keyword, IppOfficeSettings.JobPasswordEncryption, "none"));
		}

		if (options.AccountId is { } account)
		{
			job.Add(new IppAttribute(Tag.NameWithoutLanguage, IppOfficeSettings.JobAccountId, account));
		}

		if (options.AccountingUserId is { } user)
		{
			job.Add(new IppAttribute(Tag.NameWithoutLanguage, IppOfficeSettings.JobAccountingUserId, user));
		}

		// CUPS takes banner names, as names; IPP printers keywords
		if (this.ToJobSheets(options.BannerPages) is { } sheets)
		{
			Tag tag = this.IsCups ? Tag.NameWithoutLanguage : Tag.Keyword;
			job.AddRange(sheets.Select(sheet => new IppAttribute(tag, IppOfficeSettings.JobSheets, sheet)));
		}

		if (this.FindListedKeyword(options.OptimizeFor) is { } keyword)
		{
			job.Add(new IppAttribute(Tag.Keyword, IppOfficeSettings.PrintContentOptimize, keyword));
		}

		IppVendorAttributes label = IppLabelSettings.ToAttributes(options);
		job.AddRange(label.Job);

		return operation.Count == 0 && job.Count == 0 && label.MediaColMembers.Count == 0
			? IppVendorAttributes.None
			: new IppVendorAttributes { Operation = operation, Job = job, MediaColMembers = label.MediaColMembers };
	}

	/// <summary>
	/// Lists the names of the attributes a job's settings send, so a vendor option can't send them too.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <returns>The names.</returns>
	internal static IReadOnlyCollection<string> SentNames(PrintOptions options)
	{
		List<string> names = [];

		if (options.ReleasePin is not null)
		{
			names.Add(IppOfficeSettings.JobPassword);
			names.Add(IppOfficeSettings.JobPasswordEncryption);
		}

		IppOfficeSettings.AddIf(names, options.AccountId is not null, IppOfficeSettings.JobAccountId);
		IppOfficeSettings.AddIf(names, options.AccountingUserId is not null, IppOfficeSettings.JobAccountingUserId);
		IppOfficeSettings.AddIf(names, options.BannerPages != BannerPages.PrinterDefault, IppOfficeSettings.JobSheets);
		IppOfficeSettings.AddIf(names, options.OptimizeFor != ContentOptimization.PrinterDefault, IppOfficeSettings.PrintContentOptimize);
		names.AddRange(IppLabelSettings.SentNames(options));

		return names;
	}

	/// <summary>
	/// Chooses the <c>job-sheets</c> values for banner pages, as the printer lists them.
	/// </summary>
	/// <param name="banner">The banner pages asked for.</param>
	/// <returns>The values, or <see langword="null"/> for the printer's default or one it doesn't list.</returns>
	/// <remarks>
	/// CUPS takes two banner names, for the start and the end, and names its banner <c>standard</c>. An IPP printer
	/// takes one keyword: the both-ends banner has two spellings (PWG 5100.7's <c>job-both-sheets</c> and PWG
	/// 5100.3's <c>job-both-sheet</c>), and a printer that lists only <c>standard</c> prints that one before the job
	/// (RFC 8011).
	/// </remarks>
	internal IReadOnlyList<string>? ToJobSheets(BannerPages banner)
	{
		if (banner == BannerPages.PrinterDefault)
		{
			return null;
		}

		// CUPS takes the start's and the end's, so both are given as none, stating each. One none would do as well:
		// cupsd fills in the queue's default only when job-sheets is missing, and adds an end banner only for a second
		// value (scheduler/ipp.c's add_job and cupsdTimeoutJob)
		if (banner == BannerPages.None)
		{
			return !this.Lists(IppOfficeSettings.NoBanner) ? null
				: this.IsCups ? [IppOfficeSettings.NoBanner, IppOfficeSettings.NoBanner]
				: [IppOfficeSettings.NoBanner];
		}

		if (this.IsCups)
		{
			if (!this.Lists(IppOfficeSettings.Standard))
			{
				return null;
			}

			return banner switch
			{
				BannerPages.Start => [IppOfficeSettings.Standard, IppOfficeSettings.NoBanner],
				BannerPages.End   => [IppOfficeSettings.NoBanner, IppOfficeSettings.Standard],
				_                 => [IppOfficeSettings.Standard, IppOfficeSettings.Standard],
			};
		}

		string? keyword = banner switch
		{
			BannerPages.Start => this.FirstListed("job-start-sheet", IppOfficeSettings.Standard),
			BannerPages.End   => this.FirstListed("job-end-sheet"),
			_                 => this.FirstListed("job-both-sheets", "job-both-sheet"),
		};

		return keyword is null ? null : [keyword];
	}

	/// <summary>
	/// Finds why the printer can't take a PIN: none at all, one this long, or these characters.
	/// </summary>
	/// <param name="pin">The PIN.</param>
	/// <param name="printerAddress">The printer's address, for the message.</param>
	/// <returns>The exception, or <see langword="null"/> if it takes the PIN. The message never holds the PIN.</returns>
	private Exception? FindPinRefusal(string pin, string printerAddress)
	{
		if (this.MaxPinLength is not > 0)
		{
			return new OfficeSettingNotSupportedException(ExceptionMessages.FormatReleasePinNotSupported(printerAddress));
		}

		if (Encoding.UTF8.GetByteCount(pin) > this.MaxPinLength)
		{
			return new OfficeSettingNotSupportedException(ExceptionMessages.FormatReleasePinTooLong(printerAddress, this.MaxPinLength.Value));
		}

		// A PIN no one can type on the printer's panel would keep the job waiting for good
		bool fits = this.PinRepertoire switch
		{
			"iana_us-ascii_digits" or "iana_utf-8_digits" => pin.All(char.IsAsciiDigit),
			"iana_us-ascii_letters"                       => pin.All(char.IsAsciiLetter),
			"iana_utf-8_letters"                          => pin.All(char.IsLetter),
			"iana_us-ascii_any" or "iana_us-ascii_complex" => pin.All(char.IsAscii),
			_                                             => true,
		};

		return fits
			? null
			: new ArgumentException(ExceptionMessages.FormatReleasePinCharactersNotTaken(printerAddress, this.PinRepertoire));
	}

	/// <summary>
	/// Tells whether the printer lists a <c>job-sheets</c> value.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <returns>Whether it does.</returns>
	private bool Lists(string value)
	{
		return this.JobSheetsListed.Contains(value, StringComparer.Ordinal);
	}

	/// <summary>
	/// Finds the first of some <c>job-sheets</c> values the printer lists.
	/// </summary>
	/// <param name="values">The values, in the order they are preferred.</param>
	/// <returns>The value, or <see langword="null"/> if it lists none of them.</returns>
	private string? FirstListed(params string[] values)
	{
		return values.FirstOrDefault(this.Lists);
	}

	/// <summary>
	/// Reads an attribute's first value.
	/// </summary>
	/// <param name="byName">The attributes, by name.</param>
	/// <param name="name">The attribute's name.</param>
	/// <returns>The value, or <see langword="null"/> if it isn't there.</returns>
	private static object? ReadFirst(Dictionary<string, List<IppAttribute>> byName, string name)
	{
		return byName.TryGetValue(name, out List<IppAttribute>? values) && values.Count > 0 ? values[0].Value : null;
	}

	/// <summary>
	/// Reads an attribute's values that are keywords or names.
	/// </summary>
	/// <param name="byName">The attributes, by name.</param>
	/// <param name="name">The attribute's name.</param>
	/// <returns>The values, in the printer's order.</returns>
	private static List<string> ReadStrings(Dictionary<string, List<IppAttribute>> byName, string name)
	{
		if (!byName.TryGetValue(name, out List<IppAttribute>? values))
		{
			return [];
		}

		return values
			.Select(attribute => attribute.Value switch
			{
				string text                => text,
				StringWithLanguage written => written.Value,
				_                          => null,
			})
			.OfType<string>()
			.ToList();
	}

	/// <summary>
	/// Adds a name when a condition holds.
	/// </summary>
	/// <param name="names">The names.</param>
	/// <param name="condition">Whether to add it.</param>
	/// <param name="name">The name.</param>
	private static void AddIf(List<string> names, bool condition, string name)
	{
		if (condition)
		{
			names.Add(name);
		}
	}
}
