using System.Globalization;
using System.Text.RegularExpressions;
using Latiprimere.Ipp.Resources;
using SharpIpp.Models.Requests;
using SharpIpp.Protocol.Models;

namespace Latiprimere.Ipp.Mapping;

/// <summary>
/// Turns <see cref="PrintOptions.VendorOptions"/> into IPP attributes (ADR 0026).
/// </summary>
/// <remarks>
/// The name after the prefix is the attribute name. Values separated by commas are several values. Each value's type
/// is inferred: an integer is an <c>integer</c>, or an <c>enum</c> for attributes IPP defines as enums; <c>true</c>
/// and <c>false</c> are a <c>boolean</c>; <c>600dpi</c>, <c>600x1200dpi</c> or <c>118dpcm</c> is a
/// <c>resolution</c> for an attribute whose name ends in <c>-resolution</c>; keyword syntax is a <c>keyword</c>;
/// anything else is a <c>name</c>.
/// </remarks>
internal static partial class IppVendorAttributeMapper
{
	/// <summary>The prefix every IPP print system reads.</summary>
	internal const string IppPrefix = PrintSystemPrefixes.Ipp;

	/// <summary>The prefix only CUPS reads.</summary>
	internal const string CupsPrefix = PrintSystemPrefixes.Cups;

	/// <summary>The PIN that releases a job at the printer (PWG 5100.11), sent only over protected connections.</summary>
	internal const string JobPassword = "job-password";

	/// <summary>The keys a direct IPP printer reads.</summary>
	internal static readonly IReadOnlyList<string> NetworkPrefixes = [IppVendorAttributeMapper.IppPrefix];

	/// <summary>The keys CUPS reads.</summary>
	internal static readonly IReadOnlyList<string> CupsPrefixes = [IppVendorAttributeMapper.IppPrefix, IppVendorAttributeMapper.CupsPrefix];

	/// <summary>Job attributes IPP defines as enums, whose integer values must be sent with the enum tag.</summary>
	private static readonly HashSet<string> EnumAttributes = new HashSet<string>(StringComparer.Ordinal)
	{
		"finishings",
		"image-orientation",
		"input-orientation-requested",
		"media-source-feed-orientation",
		"orientation-requested",
		"print-quality",
	};

	/// <summary>Print-Job operation attributes a caller may add (RFC 8011, PWG 5100.7 and PWG 5100.11); the rest go
	/// with the job.</summary>
	private static readonly HashSet<string> OperationAttributes = new HashSet<string>(StringComparer.Ordinal)
	{
		"compression",
		"document-name",
		"document-natural-language",
		"ipp-attribute-fidelity",
		"job-impressions",
		"job-k-octets",
		"job-mandatory-attributes",
		"job-media-sheets",
		IppVendorAttributeMapper.JobPassword,
		"job-password-encryption",
	};

	/// <summary>Options that collate copies or not: IPP's, and CUPS's own.</summary>
	private static readonly HashSet<string> CollationOptions = new HashSet<string>(StringComparer.Ordinal)
	{
		"collate",
		"multiple-document-handling",
	};

	/// <summary>Options that turn the pages or place several on a sheet: IPP's, and CUPS's own.</summary>
	private static readonly HashSet<string> LayoutOptions = new HashSet<string>(StringComparer.Ordinal)
	{
		"imposition-template",
		"landscape",
		"number-up",
		"orientation-requested",
	};

	/// <summary>Options that size the pages: IPP's, and CUPS's own, which CUPS reads in place of IPP's.</summary>
	private static readonly HashSet<string> ScalingOptions = new HashSet<string>(StringComparer.Ordinal)
	{
		"fit-to-page",
		"fitplot",
		"natural-scaling",
		"print-scaling",
		"scaling",
	};

	/// <summary>
	/// The prefixes that give a value's type, as in <c>text:0012</c>, for a value that would otherwise be read as
	/// another: <c>integer</c>, <c>enum</c>, <c>boolean</c>, <c>keyword</c>, <c>name</c>, <c>text</c> and
	/// <c>octetString</c>, IPP's names for them (RFC 8011, 5.1).
	/// </summary>
	private static readonly Dictionary<string, Tag> TypePrefixes = new Dictionary<string, Tag>(StringComparer.Ordinal)
	{
		["integer"]     = Tag.Integer,
		["enum"]        = Tag.Enum,
		["boolean"]     = Tag.Boolean,
		["keyword"]     = Tag.Keyword,
		["name"]        = Tag.NameWithoutLanguage,
		["text"]        = Tag.TextWithoutLanguage,
		["octetString"] = Tag.OctetStringWithAnUnspecifiedFormat,
	};

	/// <summary>The end of the names of IPP's resolution attributes, such as <c>printer-resolution</c> and
	/// <c>pclm-source-resolution</c>, whose values are resolutions.</summary>
	private const string ResolutionSuffix = "-resolution";

	/// <summary>Operation attributes every Print-Job request carries.</summary>
	private static readonly string[] AlwaysSent =
	[
		"attributes-charset",
		"attributes-natural-language",
		"printer-uri",
		"requesting-user-name",
		"document-format",
	];

	/// <summary>
	/// Creates the vendor attributes for a job.
	/// </summary>
	/// <param name="vendorOptions">The vendor options.</param>
	/// <param name="prefixes">The key prefixes this print system reads; other keys are ignored.</param>
	/// <param name="request">The typed request, whose attributes the vendor options mustn't repeat.</param>
	/// <param name="alsoSent">Attributes Latiprimere sends beside the typed request, which they mustn't repeat
	/// either, such as a PIN's (ADR 0084).</param>
	/// <returns>The attributes, or <see cref="IppVendorAttributes.None"/> if no key applies.</returns>
	/// <exception cref="ArgumentException">A name isn't an IPP keyword, a value is empty, or an attribute is set twice:
	/// by two keys, or by a key and a typed option.</exception>
	internal static IppVendorAttributes ToAttributes
	(
		IReadOnlyDictionary<string, string> vendorOptions,
		IReadOnlyList<string> prefixes,
		PrintJobRequest request,
		IReadOnlyCollection<string>? alsoSent = null
	)
	{
		ArgumentNullException.ThrowIfNull(vendorOptions);
		ArgumentNullException.ThrowIfNull(prefixes);
		ArgumentNullException.ThrowIfNull(request);

		HashSet<string> sent = IppVendorAttributeMapper.GetSentNames(request);
		sent.UnionWith(alsoSent ?? []);
		Dictionary<string, string> keysByName = new Dictionary<string, string>(StringComparer.Ordinal);
		List<IppAttribute> operation = [];
		List<IppAttribute> job = [];

		// Sorted, so the attributes go out in the same order whatever order the caller's dictionary has
		foreach (KeyValuePair<string, string> option in vendorOptions.OrderBy(option => option.Key, StringComparer.Ordinal))
		{
			string? prefix = prefixes.FirstOrDefault(prefix => option.Key.StartsWith(prefix, StringComparison.Ordinal));

			if (prefix is null)
			{
				continue;
			}

			string name = option.Key[prefix.Length..];
			IppVendorAttributeMapper.CheckName(option.Key, name, sent, keysByName);
			keysByName[name] = option.Key;

			List<IppAttribute> group = IppVendorAttributeMapper.OperationAttributes.Contains(name) ? operation : job;
			group.AddRange(IppVendorAttributeMapper.ToValues(option.Key, name, option.Value));
		}

		return operation.Count == 0 && job.Count == 0
			? IppVendorAttributes.None
			: new IppVendorAttributes { Operation = operation, Job = job };
	}

	/// <summary>
	/// Finds whether the vendor options size the pages themselves, with IPP's <c>print-scaling</c> or one of CUPS's
	/// own options such as <c>fit-to-page</c>.
	/// </summary>
	/// <param name="vendorOptions">The vendor options.</param>
	/// <param name="prefixes">The key prefixes this print system reads; other keys are ignored.</param>
	/// <returns>Whether one of them sizes the pages.</returns>
	internal static bool SetsScaling(IReadOnlyDictionary<string, string> vendorOptions, IReadOnlyList<string> prefixes)
	{
		return IppVendorAttributeMapper.SetsAny(IppVendorAttributeMapper.ScalingOptions, vendorOptions, prefixes);
	}

	/// <summary>
	/// Finds whether the vendor options turn the pages themselves, or place several on a sheet, with IPP's
	/// <c>orientation-requested</c>, <c>number-up</c> or <c>imposition-template</c>, or CUPS's own <c>landscape</c>.
	/// </summary>
	/// <param name="vendorOptions">The vendor options.</param>
	/// <param name="prefixes">The key prefixes this print system reads; other keys are ignored.</param>
	/// <returns>Whether one of them does.</returns>
	internal static bool SetsLayout(IReadOnlyDictionary<string, string> vendorOptions, IReadOnlyList<string> prefixes)
	{
		return IppVendorAttributeMapper.SetsAny(IppVendorAttributeMapper.LayoutOptions, vendorOptions, prefixes);
	}

	/// <summary>
	/// Finds whether the vendor options say themselves how copies are collated, with IPP's
	/// <c>multiple-document-handling</c> or CUPS's own <c>collate</c>.
	/// </summary>
	/// <param name="vendorOptions">The vendor options.</param>
	/// <param name="prefixes">The key prefixes this print system reads; other keys are ignored.</param>
	/// <returns>Whether one of them does.</returns>
	internal static bool SetsCollation(IReadOnlyDictionary<string, string> vendorOptions, IReadOnlyList<string> prefixes)
	{
		return IppVendorAttributeMapper.SetsAny(IppVendorAttributeMapper.CollationOptions, vendorOptions, prefixes);
	}

	/// <summary>
	/// Finds whether the vendor options set any of some options.
	/// </summary>
	/// <param name="names">The options' names, without a prefix.</param>
	/// <param name="vendorOptions">The vendor options.</param>
	/// <param name="prefixes">The key prefixes this print system reads; other keys are ignored.</param>
	/// <returns>Whether one of them is set.</returns>
	private static bool SetsAny(HashSet<string> names, IReadOnlyDictionary<string, string> vendorOptions, IReadOnlyList<string> prefixes)
	{
		ArgumentNullException.ThrowIfNull(vendorOptions);
		ArgumentNullException.ThrowIfNull(prefixes);

		return vendorOptions.Keys.Any(key => prefixes.Any(prefix =>
			key.StartsWith(prefix, StringComparison.Ordinal)
			&& names.Contains(key[prefix.Length..])));
	}

	/// <summary>
	/// Finds the vendor option that sets an attribute, such as <c>ipp:job-hold-until</c>, with its value as sent: any
	/// type prefix, such as <c>keyword:</c>, taken off.
	/// </summary>
	/// <param name="vendorOptions">The vendor options.</param>
	/// <param name="prefixes">The key prefixes this print system reads; other keys are ignored.</param>
	/// <param name="name">The attribute's name.</param>
	/// <returns>The option's key and value, or <see langword="null"/> if none sets the attribute.</returns>
	internal static (string Key, string Value)? FindOption(IReadOnlyDictionary<string, string> vendorOptions, IReadOnlyList<string> prefixes, string name)
	{
		ArgumentNullException.ThrowIfNull(vendorOptions);
		ArgumentNullException.ThrowIfNull(prefixes);

		// Sorted, as the attributes are sent, so two keys for one attribute give the same answer each time; the
		// mapping then refuses them
		foreach (KeyValuePair<string, string> option in vendorOptions.OrderBy(option => option.Key, StringComparer.Ordinal))
		{
			string? prefix = prefixes.FirstOrDefault(prefix => option.Key.StartsWith(prefix, StringComparison.Ordinal));

			if (prefix is null || !string.Equals(option.Key[prefix.Length..], name, StringComparison.Ordinal))
			{
				continue;
			}

			string value = option.Value;
			int colon = value.IndexOf(':', StringComparison.Ordinal);

			return colon > 0 && IppVendorAttributeMapper.TypePrefixes.ContainsKey(value[..colon])
				? (option.Key, value[(colon + 1)..])
				: (option.Key, value);
		}

		return null;
	}

	/// <summary>
	/// Encodes one option's values, inferring each one's type.
	/// </summary>
	/// <param name="key">The option's key, for messages.</param>
	/// <param name="name">The attribute name.</param>
	/// <param name="value">The value, with several values separated by commas.</param>
	/// <returns>One attribute per value, all with the attribute's name, as SharpIppNext expects for a set.</returns>
	/// <exception cref="ArgumentException">The value, or one of several, is empty.</exception>
	internal static IEnumerable<IppAttribute> ToValues(string key, string name, string value)
	{
		string[] parts = value.Split(',');

		if (parts.Any(string.IsNullOrEmpty))
		{
			string message = ExceptionMessages.FormatVendorOptionValueEmpty(key);

			throw new ArgumentException(message);
		}

		return parts.Select(part => IppVendorAttributeMapper.ToValue(key, name, part)).ToList();
	}

	/// <summary>
	/// Encodes one value: as the type its prefix names, such as <c>text:0012</c>, or otherwise as the value reads.
	/// </summary>
	/// <param name="key">The option's key, for messages.</param>
	/// <param name="name">The attribute name.</param>
	/// <param name="value">The value.</param>
	/// <returns>The attribute.</returns>
	/// <exception cref="ArgumentException">The value has a type prefix, and isn't a value of that type.</exception>
	private static IppAttribute ToValue(string key, string name, string value)
	{
		int colon = value.IndexOf(':', StringComparison.Ordinal);

		if (colon > 0 && IppVendorAttributeMapper.TypePrefixes.TryGetValue(value[..colon], out Tag typed))
		{
			return IppVendorAttributeMapper.ToTypedValue(key, name, typed, value[(colon + 1)..]);
		}

		// Digits with a leading zero, as a PIN or account number, are text: an integer would lose the zeros
		if (!IppVendorAttributeMapper.HasLeadingZero(value)
			&& int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number))
		{
			Tag tag = IppVendorAttributeMapper.EnumAttributes.Contains(name) ? Tag.Enum : Tag.Integer;

			return new IppAttribute(tag, name, number);
		}

		if (value is "true" or "false")
		{
			return new IppAttribute(Tag.Boolean, name, value == "true");
		}

		// A resolution, as printer-resolution takes: 600dpi, 600x1200dpi or 118dpcm (ADR 0032). Only for IPP's
		// resolution attributes: elsewhere, such as CUPS's resolution option, "600dpi" is a name.
		Match resolution = name.EndsWith(IppVendorAttributeMapper.ResolutionSuffix, StringComparison.Ordinal)
			? IppVendorAttributeMapper.ResolutionPattern().Match(value)
			: Match.Empty;

		if (resolution.Success
			&& int.TryParse(resolution.Groups["width"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int width)
			&& int.TryParse(resolution.Groups["height"].Success ? resolution.Groups["height"].Value : resolution.Groups["width"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int height))
		{
			ResolutionUnit units = resolution.Groups["units"].Value == "dpcm" ? ResolutionUnit.DotsPerCm : ResolutionUnit.DotsPerInch;

			return new IppAttribute(Tag.Resolution, name, new Resolution(width, height, units));
		}

		return IppVendorAttributeMapper.KeywordPattern().IsMatch(value)
			? new IppAttribute(Tag.Keyword, name, value)
			: new IppAttribute(Tag.NameWithoutLanguage, name, value);
	}

	/// <summary>
	/// Encodes a value as the type its prefix named.
	/// </summary>
	/// <param name="key">The option's key, for messages.</param>
	/// <param name="name">The attribute name.</param>
	/// <param name="tag">The type.</param>
	/// <param name="value">The value, without its prefix.</param>
	/// <returns>The attribute.</returns>
	/// <exception cref="ArgumentException">The value isn't one of that type.</exception>
	private static IppAttribute ToTypedValue(string key, string name, Tag tag, string value)
	{
		IppAttribute? attribute = tag switch
		{
			Tag.Integer or Tag.Enum when int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number)
				=> new IppAttribute(tag, name, number),
			Tag.Boolean when value is "true" or "false"
				=> new IppAttribute(tag, name, value == "true"),
			Tag.Keyword when IppVendorAttributeMapper.KeywordPattern().IsMatch(value)
				=> new IppAttribute(tag, name, value),
			// As bytes: SharpIppNext writes a string value as ASCII, which would turn other characters into question marks
			Tag.OctetStringWithAnUnspecifiedFormat
				=> new IppAttribute(tag, name, System.Text.Encoding.UTF8.GetBytes(value)),
			Tag.NameWithoutLanguage or Tag.TextWithoutLanguage
				=> new IppAttribute(tag, name, value),
			_ => null,
		};

		if (attribute is null)
		{
			string prefix = IppVendorAttributeMapper.TypePrefixes.First(entry => entry.Value == tag).Key;

			throw new ArgumentException(ExceptionMessages.FormatVendorOptionValueNotOfType(key, value, prefix));
		}

		return attribute.Value;
	}

	/// <summary>
	/// Checks whether a value is digits with a leading zero, after any sign, such as <c>0012</c>: text, not a number.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <returns>Whether it is.</returns>
	private static bool HasLeadingZero(string value)
	{
		string digits = value.TrimStart('+', '-');

		return digits.Length > 1 && digits[0] == '0';
	}

	/// <summary>
	/// Checks an attribute name, and that nothing else sets the attribute.
	/// </summary>
	/// <param name="key">The option's key.</param>
	/// <param name="name">The attribute name.</param>
	/// <param name="sent">The attributes the typed request already sends.</param>
	/// <param name="keysByName">The keys already read, by attribute name.</param>
	/// <exception cref="ArgumentException">The name isn't an IPP keyword, or the attribute is already set.</exception>
	private static void CheckName(string key, string name, HashSet<string> sent, Dictionary<string, string> keysByName)
	{
		string? message = null;

		if (!IppVendorAttributeMapper.KeywordPattern().IsMatch(name))
		{
			message = ExceptionMessages.FormatVendorOptionNameInvalid(key);
		}
		else if (sent.Contains(name))
		{
			message = ExceptionMessages.FormatVendorOptionSetByLatiprimere(key, name);
		}
		else if (keysByName.TryGetValue(name, out string? otherKey))
		{
			message = ExceptionMessages.FormatVendorOptionSetTwice(otherKey, key, name);
		}

		if (message is not null)
		{
			throw new ArgumentException(message);
		}
	}

	/// <summary>
	/// Lists the attributes a typed request sends.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <returns>The attribute names.</returns>
	private static HashSet<string> GetSentNames(PrintJobRequest request)
	{
		HashSet<string> names = new HashSet<string>(IppVendorAttributeMapper.AlwaysSent, StringComparer.Ordinal);
		JobTemplateAttributes? job = request.JobTemplateAttributes;

		IppVendorAttributeMapper.AddIf(names, request.OperationAttributes?.JobName is not null, "job-name");
		// Gzip for a raster job: a second compression would contradict it, or misdescribe the body
		IppVendorAttributeMapper.AddIf(names, request.OperationAttributes?.Compression is not null, "compression");
		IppVendorAttributeMapper.AddIf(names, job?.Copies is not null, "copies");
		IppVendorAttributeMapper.AddIf(names, job?.Sides is not null, "sides");
		IppVendorAttributeMapper.AddIf(names, job?.OrientationRequested is not null, "orientation-requested");
		IppVendorAttributeMapper.AddIf(names, job?.PrintColorMode is not null, "print-color-mode");
		IppVendorAttributeMapper.AddIf(names, job?.Media is not null, "media");
		IppVendorAttributeMapper.AddIf(names, job?.MediaCol is not null, "media-col");
		IppVendorAttributeMapper.AddIf(names, job?.PageRanges is not null, "page-ranges");
		IppVendorAttributeMapper.AddIf(names, job?.MultipleDocumentHandling is not null, "multiple-document-handling");
		IppVendorAttributeMapper.AddIf(names, job?.PrintQuality is not null, "print-quality");
		IppVendorAttributeMapper.AddIf(names, job?.Finishings is not null, "finishings");
		IppVendorAttributeMapper.AddIf(names, job?.OutputBin is not null, "output-bin");
		IppVendorAttributeMapper.AddIf(names, job?.PrintScaling is not null, "print-scaling");
		IppVendorAttributeMapper.AddIf(names, job?.JobHoldUntil is not null, "job-hold-until");
		IppVendorAttributeMapper.AddIf(names, job?.JobPriority is not null, "job-priority");
		IppVendorAttributeMapper.AddIf(names, job?.PrinterResolution is not null, "printer-resolution");
		IppVendorAttributeMapper.AddIf(names, job?.NumberUp is not null, "number-up");
		IppVendorAttributeMapper.AddIf(names, job?.ImpositionTemplate is not null, "imposition-template");

		return names;
	}

	/// <summary>
	/// Adds a name when a condition holds.
	/// </summary>
	/// <param name="names">The names.</param>
	/// <param name="condition">Whether to add it.</param>
	/// <param name="name">The name.</param>
	private static void AddIf(HashSet<string> names, bool condition, string name)
	{
		if (condition)
		{
			names.Add(name);
		}
	}

	/// <summary>
	/// IPP keyword syntax (RFC 8011, section 5.1.4): a lower-case letter, then lower-case letters, digits, <c>-</c>,
	/// <c>_</c> and <c>.</c>.
	/// </summary>
	/// <returns>The pattern.</returns>
	[GeneratedRegex("^[a-z][a-z0-9._-]*$", RegexOptions.CultureInvariant)]
	private static partial Regex KeywordPattern();

	/// <summary>
	/// A resolution: dots across, optionally <c>x</c> and dots down, then <c>dpi</c> or <c>dpcm</c>.
	/// </summary>
	/// <returns>The pattern.</returns>
	[GeneratedRegex("^(?<width>[0-9]{1,6})(x(?<height>[0-9]{1,6}))?(?<units>dpi|dpcm)$", RegexOptions.CultureInvariant)]
	private static partial Regex ResolutionPattern();
}
