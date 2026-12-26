using System.Globalization;
using System.Resources;

namespace Latiprimere;

/// <summary>
/// The messages of the barcode checks, read from <c>BarcodeMessages.resx</c> beside it, which each library that links
/// this area embeds under the same name (ADR 0085, D5). Written by hand, as the source generator can't name a class
/// for a file outside the project.
/// </summary>
internal static class BarcodeMessages
{
	/// <summary>The embedded resources.</summary>
	private static readonly ResourceManager Resources = new ResourceManager("Latiprimere.Common.Barcodes.BarcodeMessages", typeof(BarcodeMessages).Assembly);

	/// <summary>Gets the message for empty data.</summary>
	internal static string BarcodeEmpty
	{
		get
		{
			return BarcodeMessages.Get(nameof(BarcodeMessages.BarcodeEmpty));
		}
	}

	/// <summary>Formats the message for a character a symbology can't encode.</summary>
	/// <param name="character">The character and its code.</param>
	/// <param name="symbology">The symbology.</param>
	/// <returns>The message.</returns>
	internal static string FormatBarcodeCharacter(object? character, object? symbology)
	{
		return string.Format(CultureInfo.CurrentCulture, BarcodeMessages.Get("BarcodeCharacter"), character, symbology);
	}

	/// <summary>Formats the message for a wrong check digit.</summary>
	/// <param name="symbology">The symbology.</param>
	/// <param name="given">The check digit given.</param>
	/// <param name="expected">The right one.</param>
	/// <returns>The message.</returns>
	internal static string FormatBarcodeCheckDigit(object? symbology, object? given, object? expected)
	{
		return string.Format(CultureInfo.CurrentCulture, BarcodeMessages.Get("BarcodeCheckDigit"), symbology, given, expected);
	}

	/// <summary>Formats the message for the wrong number of digits.</summary>
	/// <param name="symbology">The symbology.</param>
	/// <param name="length">The digits it takes.</param>
	/// <param name="withCheckDigit">The digits it takes with the check digit.</param>
	/// <param name="actual">The digits given.</param>
	/// <returns>The message.</returns>
	internal static string FormatBarcodeDigitCount(object? symbology, object? length, object? withCheckDigit, object? actual)
	{
		return string.Format(CultureInfo.CurrentCulture, BarcodeMessages.Get("BarcodeDigitCount"), symbology, length, withCheckDigit, actual);
	}

	/// <summary>Formats the message for an odd number of digits.</summary>
	/// <param name="length">The digits given.</param>
	/// <returns>The message.</returns>
	internal static string FormatBarcodeOddLength(object? length)
	{
		return string.Format(CultureInfo.CurrentCulture, BarcodeMessages.Get("BarcodeOddLength"), length);
	}

	/// <summary>Formats the message for data too long.</summary>
	/// <param name="symbology">The symbology.</param>
	/// <param name="length">The data's length in bytes.</param>
	/// <param name="capacity">The most it holds.</param>
	/// <returns>The message.</returns>
	internal static string FormatBarcodeTooLong(object? symbology, object? length, object? capacity)
	{
		return string.Format(CultureInfo.CurrentCulture, BarcodeMessages.Get("BarcodeTooLong"), symbology, length, capacity);
	}

	/// <summary>Reads one message.</summary>
	/// <param name="name">Its name.</param>
	/// <returns>The message.</returns>
	private static string Get(string name)
	{
		return BarcodeMessages.Resources.GetString(name, CultureInfo.CurrentUICulture) ?? name;
	}
}
