using System.Text;
using Latiprimere.Documents.Commands.Resources;

namespace Latiprimere.Documents.Commands;

/// <summary>
/// Checks barcode data before it reaches a printer, which would print nothing, or a barcode that doesn't scan, and
/// say nothing (ADR 0072, D5). Both builders use it, so ZPL and ESC/POS take the same data, and Latiprimere.Documents
/// compiles it in, so its barcodes take the same data with the same messages (ADR 0078, D8).
/// </summary>
internal static class BarcodeData
{
	/// <summary>The most bytes a QR code holds, version 40 in byte mode, at each error correction level.</summary>
	internal static readonly int[] QrCapacity = [2953, 2331, 1663, 1273];

	/// <summary>The most bytes a Data Matrix symbol holds (ECC 200, 144 × 144).</summary>
	internal const int DataMatrixCapacity = 1556;

	/// <summary>The most codewords a PDF417 symbol has, its error correction included.</summary>
	internal const int Pdf417MaxCodewords = 928;

	/// <summary>The most rows a PDF417 symbol has, which with a fixed number of columns limits its codewords.</summary>
	internal const int Pdf417MaxRows = 90;

	/// <summary>
	/// The most characters a Code 128 or Code 39 barcode may have: 256, far more than fits across a page or a label, so a
	/// template's data can't make one of millions of bars.
	/// </summary>
	internal const int MaxLinearLength = 256;

	/// <summary>The characters Code 39 encodes.</summary>
	private const string Code39Characters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ -.$/+%";

	/// <summary>
	/// Checks Code 128 data: printable ASCII, space to tilde.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <returns>The data.</returns>
	/// <exception cref="ArgumentException">It is empty, longer than <see cref="MaxLinearLength"/>, or has another
	/// character.</exception>
	internal static string Code128(string data, string paramName)
	{
		BarcodeData.CheckNotEmpty(data, paramName);
		BarcodeData.CheckLinearLength(data, "Code 128", paramName);

		foreach (char character in data)
		{
			if (character is < ' ' or > '~')
			{
				throw new ArgumentException(BarcodeMessages.FormatBarcodeCharacter(CharacterNames.Describe(character), "Code 128"), paramName);
			}
		}

		return data;
	}

	/// <summary>
	/// Checks Code 39 data: digits, capital letters, space and <c>- . $ / + %</c>.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <returns>The data.</returns>
	/// <exception cref="ArgumentException">It is empty, longer than <see cref="MaxLinearLength"/>, or has another
	/// character, such as a small letter.</exception>
	internal static string Code39(string data, string paramName)
	{
		BarcodeData.CheckNotEmpty(data, paramName);
		BarcodeData.CheckLinearLength(data, "Code 39", paramName);

		foreach (char character in data)
		{
			if (!BarcodeData.Code39Characters.Contains(character, StringComparison.Ordinal))
			{
				throw new ArgumentException(BarcodeMessages.FormatBarcodeCharacter(CharacterNames.Describe(character), "Code 39"), paramName);
			}
		}

		return data;
	}

	/// <summary>
	/// Checks EAN-13 data and gives it without its check digit, which printers add.
	/// </summary>
	/// <param name="data">12 digits, or 13 with a correct check digit.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <returns>The 12 digits.</returns>
	/// <exception cref="ArgumentException">It isn't 12 or 13 digits, or the check digit is wrong.</exception>
	internal static string Ean13(string data, string paramName)
	{
		return BarcodeData.WithoutCheckDigit(data, 12, "EAN-13", paramName);
	}

	/// <summary>
	/// Checks EAN-8 data and gives it without its check digit, which printers add.
	/// </summary>
	/// <param name="data">7 digits, or 8 with a correct check digit.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <returns>The 7 digits.</returns>
	/// <exception cref="ArgumentException">It isn't 7 or 8 digits, or the check digit is wrong.</exception>
	internal static string Ean8(string data, string paramName)
	{
		return BarcodeData.WithoutCheckDigit(data, 7, "EAN-8", paramName);
	}

	/// <summary>
	/// Checks UPC-A data and gives it without its check digit, which printers add.
	/// </summary>
	/// <param name="data">11 digits, or 12 with a correct check digit.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <returns>The 11 digits.</returns>
	/// <exception cref="ArgumentException">It isn't 11 or 12 digits, or the check digit is wrong.</exception>
	internal static string UpcA(string data, string paramName)
	{
		return BarcodeData.WithoutCheckDigit(data, 11, "UPC-A", paramName);
	}

	/// <summary>
	/// Checks interleaved 2 of 5 data: digits, an even number of them, as they are encoded in pairs.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <returns>The data.</returns>
	/// <exception cref="ArgumentException">It is empty, has something other than digits, or an odd number.</exception>
	internal static string Interleaved2Of5(string data, string paramName)
	{
		BarcodeData.CheckDigits(data, "ITF", paramName);

		if (data.Length % 2 != 0)
		{
			throw new ArgumentException(BarcodeMessages.FormatBarcodeOddLength(data.Length), paramName);
		}

		return data;
	}

	/// <summary>
	/// Works out the most bytes a PDF417 symbol holds, in byte compaction, at an error correction level and with a
	/// number of columns. Of its codewords, one gives the symbol's length, one switches to bytes, and
	/// 2<sup>level + 1</sup> correct errors, so level 8 leaves fewer than half of what level 0 does; five codewords
	/// hold six bytes, and a last part of fewer than six bytes takes a codeword each.
	/// </summary>
	/// <param name="errorCorrectionLevel">The error correction level, 0 to 8.</param>
	/// <param name="columns">The data columns, or 0 for the printer to choose as many as are needed.</param>
	/// <returns>The most bytes; 0 if even one doesn't fit.</returns>
	/// <remarks>
	/// Text and digits can be packed tighter than bytes, but a printer isn't bound to, so they are counted as bytes.
	/// </remarks>
	internal static int Pdf417Capacity(int errorCorrectionLevel, int columns)
	{
		int codewords = columns > 0
			? Math.Min(BarcodeData.Pdf417MaxCodewords, BarcodeData.Pdf417MaxRows * columns)
			: BarcodeData.Pdf417MaxCodewords;

		int data = codewords - 2 - (1 << (errorCorrectionLevel + 1));

		return data <= 0 ? 0 : ((data / 5) * 6) + (data % 5);
	}

	/// <summary>
	/// Checks the data of a two-dimensional symbol fits in it, as UTF-8.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <param name="capacity">The most bytes the symbol holds.</param>
	/// <param name="symbology">The symbology's name, for the exception.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <returns>The data as UTF-8.</returns>
	/// <exception cref="ArgumentException">It is empty or too long.</exception>
	internal static byte[] TwoDimensional(string data, int capacity, string symbology, string paramName)
	{
		BarcodeData.CheckNotEmpty(data, paramName);

		byte[] bytes = Encoding.UTF8.GetBytes(data);
		BarcodeData.CheckCapacity(bytes.Length, capacity, symbology, paramName);

		return bytes;
	}

	/// <summary>
	/// Checks a two-dimensional symbol's data, already encoded, fits in it.
	/// </summary>
	/// <param name="length">The data's length in bytes.</param>
	/// <param name="capacity">The most bytes the symbol holds.</param>
	/// <param name="symbology">The symbology's name, for the exception.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <exception cref="ArgumentException">It is empty or too long.</exception>
	internal static void CheckCapacity(int length, int capacity, string symbology, string paramName)
	{
		if (length == 0)
		{
			throw new ArgumentException(BarcodeMessages.BarcodeEmpty, paramName);
		}

		if (length > capacity)
		{
			throw new ArgumentException(BarcodeMessages.FormatBarcodeTooLong(symbology, length, capacity), paramName);
		}
	}

	/// <summary>
	/// Works out a GS1 check digit (EAN, UPC): weights of 3 and 1 alternating from the rightmost digit.
	/// </summary>
	/// <param name="digits">The digits before the check digit.</param>
	/// <returns>The check digit, 0 to 9.</returns>
	internal static int CheckDigit(ReadOnlySpan<char> digits)
	{
		int sum = 0;

		for (int index = 0; index < digits.Length; index++)
		{
			int weight = (digits.Length - index) % 2 == 1 ? 3 : 1;
			sum += (digits[index] - '0') * weight;
		}

		return (10 - (sum % 10)) % 10;
	}

	/// <summary>
	/// Checks digits with an optional check digit, and gives them without it.
	/// </summary>
	/// <param name="data">The digits.</param>
	/// <param name="length">The digits without the check digit.</param>
	/// <param name="symbology">The symbology's name, for the exception.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <returns>The digits without the check digit.</returns>
	/// <exception cref="ArgumentException">The data is the wrong length or kind, or the check digit is wrong.</exception>
	private static string WithoutCheckDigit(string data, int length, string symbology, string paramName)
	{
		BarcodeData.CheckDigits(data, symbology, paramName);

		if (data.Length != length && data.Length != length + 1)
		{
			throw new ArgumentException(BarcodeMessages.FormatBarcodeDigitCount(symbology, length, length + 1, data.Length), paramName);
		}

		if (data.Length == length + 1)
		{
			int expected = BarcodeData.CheckDigit(data.AsSpan(0, length));

			if (data[length] - '0' != expected)
			{
				throw new ArgumentException(BarcodeMessages.FormatBarcodeCheckDigit(symbology, data[length], expected), paramName);
			}
		}

		return data[..length];
	}

	/// <summary>
	/// Checks data is digits, 0 to 9, and not empty.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <param name="symbology">The symbology's name, for the exception.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <exception cref="ArgumentException">It isn't.</exception>
	private static void CheckDigits(string data, string symbology, string paramName)
	{
		BarcodeData.CheckNotEmpty(data, paramName);

		foreach (char character in data)
		{
			if (!char.IsAsciiDigit(character))
			{
				throw new ArgumentException(BarcodeMessages.FormatBarcodeCharacter(CharacterNames.Describe(character), symbology), paramName);
			}
		}
	}

	/// <summary>
	/// Checks a Code 128 or Code 39 barcode's data is no longer than <see cref="MaxLinearLength"/>.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <param name="symbology">The symbology's name, for the exception.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <exception cref="ArgumentException">It is longer.</exception>
	private static void CheckLinearLength(string data, string symbology, string paramName)
	{
		if (data.Length > BarcodeData.MaxLinearLength)
		{
			throw new ArgumentException(BarcodeMessages.FormatBarcodeTooLong(symbology, data.Length, BarcodeData.MaxLinearLength), paramName);
		}
	}

	/// <summary>
	/// Checks data isn't null or empty.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <exception cref="ArgumentNullException">It is null.</exception>
	/// <exception cref="ArgumentException">It is empty.</exception>
	private static void CheckNotEmpty(string data, string paramName)
	{
		ArgumentNullException.ThrowIfNull(data, paramName);

		if (data.Length == 0)
		{
			throw new ArgumentException(BarcodeMessages.BarcodeEmpty, paramName);
		}
	}
}
