using System.Diagnostics.CodeAnalysis;
using Latiprimere.CloudPrinting.Server.Resources;
using Latiprimere.Ipp.Raw;

namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// The names offices and their printers can have, which go into addresses, printer IDs and paths.
/// </summary>
internal static class CloudNames
{
	/// <summary>
	/// What goes before the office in a printer's ID.
	/// </summary>
	internal const string PrinterIdPrefix = "cloud:";

	private const int MaxLength = 64;         // The longest name
	private const int MaxClientLength = 255;  // The longest name of a client, which is IPP's limit for a job's user

	/// <summary>
	/// Checks a name: 1 to 64 lower-case letters, digits, hyphens, underscores and full stops, beginning and ending with a
	/// letter or digit.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>Whether it is valid.</returns>
	internal static bool IsValid([NotNullWhen(true)] string? name)
	{
		return name is { Length: > 0 and <= CloudNames.MaxLength }
			&& name.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) || character is '-' or '_' or '.')
			&& char.IsAsciiLetterOrDigit(name[0])
			&& char.IsAsciiLetterOrDigit(name[^1]);
	}

	/// <summary>
	/// Puts a name in lower case, as names are the same in either, and checks it.
	/// </summary>
	/// <param name="name">The name as given.</param>
	/// <returns>The name, or <see langword="null"/> if it isn't valid.</returns>
	[SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Names are shown, and stored, in lower case.")]
	internal static string? Normalize(string? name)
	{
		// Only ASCII, as a few other letters become ASCII ones in lower case, such as the kelvin sign
		if (name is null || !System.Text.Ascii.IsValid(name))
		{
			return null;
		}

		string lower = name.ToLowerInvariant();

		return CloudNames.IsValid(lower) ? lower : null;
	}

	/// <summary>
	/// Checks a client's name. It is no part of an address or path, so it can be almost anything, such as an email address.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>Whether it can be logged and shown as it is, and isn't too long.</returns>
	internal static bool IsClientName([NotNullWhen(true)] string? name)
	{
		return name is not null && IppText.Clean(name, CloudNames.MaxClientLength) == name;
	}

	/// <summary>
	/// Refuses a name that isn't valid.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <param name="parameterName">The parameter it came from.</param>
	/// <exception cref="ArgumentException">It isn't valid.</exception>
	internal static void ThrowIfInvalid(string name, string parameterName)
	{
		if (!CloudNames.IsValid(name))
		{
			throw new ArgumentException(ExceptionMessages.NameNotValid, parameterName);
		}
	}

	/// <summary>
	/// Makes a printer's ID, such as <c>cloud:amsterdam/labels</c>.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer.</param>
	/// <returns>The ID.</returns>
	internal static string ToPrinterId(string officeId, string printerName)
	{
		return $"{CloudNames.PrinterIdPrefix}{officeId}/{printerName}";
	}

	/// <summary>
	/// Reads a printer's ID.
	/// </summary>
	/// <param name="printerId">The ID.</param>
	/// <param name="officeId">The office, if it is one of the cloud's.</param>
	/// <param name="printerName">The printer, if it is.</param>
	/// <returns>Whether it is one of the cloud's.</returns>
	internal static bool TryParsePrinterId(string printerId, [NotNullWhen(true)] out string? officeId, [NotNullWhen(true)] out string? printerName)
	{
		officeId = null;
		printerName = null;

		if (!printerId.StartsWith(CloudNames.PrinterIdPrefix, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		string[] names = printerId[CloudNames.PrinterIdPrefix.Length..].Split('/');

		if (names.Length != 2)
		{
			return false;
		}

		officeId = CloudNames.Normalize(names[0]);
		printerName = CloudNames.Normalize(names[1]);

		return officeId is not null && printerName is not null;
	}

	/// <summary>
	/// Reads what a client may use: a printer, as <c>amsterdam/labels</c> or as its ID, or all of an office's, as
	/// <c>amsterdam</c>.
	/// </summary>
	/// <param name="text">What the application wrote.</param>
	/// <param name="officeId">The office's name, in lower case.</param>
	/// <param name="printerName">The printer's name, in lower case, or <see langword="null"/> for all of the office's.</param>
	/// <returns>Whether it can be one.</returns>
	internal static bool TryParseAllowed(string text, [NotNullWhen(true)] out string? officeId, out string? printerName)
	{
		string names = text.StartsWith(CloudNames.PrinterIdPrefix, StringComparison.OrdinalIgnoreCase) ? text[CloudNames.PrinterIdPrefix.Length..] : text;

		if (names.Contains('/', StringComparison.Ordinal))
		{
			return CloudNames.TryParsePrinterId(CloudNames.PrinterIdPrefix + names, out officeId, out printerName);
		}

		officeId = CloudNames.Normalize(names);
		printerName = null;

		return officeId is not null;
	}
}
