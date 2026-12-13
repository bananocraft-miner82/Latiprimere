using System.Runtime.CompilerServices;
using System.Text;
using Latiprimere.Documents.Commands;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Barcodes;

/// <summary>
/// Checks a barcode's data as Latiprimere.Documents.Commands does, then encodes it, once for each element (ADR 0078,
/// D8).
/// </summary>
internal static class BarcodeEncoder
{
	/// <summary>The argument the data came from, for messages.</summary>
	private const string Parameter = "data";

	/// <summary>Each element's symbol, encoded once however often it is laid out.</summary>
	private static readonly ConditionalWeakTable<BarcodeElement, BarcodeSymbol> Symbols = new ConditionalWeakTable<BarcodeElement, BarcodeSymbol>();

	/// <summary>
	/// Encodes a barcode.
	/// </summary>
	/// <param name="barcode">The barcode.</param>
	/// <returns>Its symbol.</returns>
	/// <exception cref="ArgumentException">Its data can't be encoded in its symbology: a character it lacks, the
	/// wrong length, a wrong check digit, or too much.</exception>
	public static BarcodeSymbol Encode(BarcodeElement barcode)
	{
		return BarcodeEncoder.Symbols.GetValue(barcode, BarcodeEncoder.Make);
	}

	/// <summary>
	/// Gets a symbology's name, for messages.
	/// </summary>
	/// <param name="kind">The symbology.</param>
	/// <returns>Its name.</returns>
	public static string Name(BarcodeKind kind)
	{
		return kind switch
		{
			BarcodeKind.Code128         => "Code 128",
			BarcodeKind.Code39          => "Code 39",
			BarcodeKind.Ean13           => "EAN-13",
			BarcodeKind.Ean8            => "EAN-8",
			BarcodeKind.UpcA            => "UPC-A",
			BarcodeKind.Interleaved2Of5 => "Interleaved 2 of 5",
			BarcodeKind.QrCode          => "QR code",
			BarcodeKind.DataMatrix      => "Data Matrix",
			_                           => "PDF417",
		};
	}

	/// <summary>
	/// Checks and encodes a barcode.
	/// </summary>
	private static BarcodeSymbol Make(BarcodeElement barcode)
	{
		string data = barcode.Data;

		switch (barcode.Kind)
		{
			case BarcodeKind.Code128:
				return LinearEncoder.Code128(BarcodeData.Code128(data, BarcodeEncoder.Parameter));

			case BarcodeKind.Code39:
				return LinearEncoder.Code39(BarcodeData.Code39(data, BarcodeEncoder.Parameter));

			case BarcodeKind.Ean13:
				return LinearEncoder.Ean13(BarcodeData.Ean13(data, BarcodeEncoder.Parameter));

			case BarcodeKind.Ean8:
				return LinearEncoder.Ean8(BarcodeData.Ean8(data, BarcodeEncoder.Parameter));

			case BarcodeKind.UpcA:
				return LinearEncoder.UpcA(BarcodeData.UpcA(data, BarcodeEncoder.Parameter));

			case BarcodeKind.Interleaved2Of5:
				return LinearEncoder.Interleaved2Of5(BarcodeData.Interleaved2Of5(data, BarcodeEncoder.Parameter));

			case BarcodeKind.QrCode:
				BarcodeData.TwoDimensional(data, BarcodeData.QrCapacity[(int)barcode.QrErrorCorrection], "QR", BarcodeEncoder.Parameter);

				return QrEncoder.Encode(data, barcode.QrErrorCorrection)
					?? throw BarcodeEncoder.TooLarge(barcode, BarcodeEncoder.Parameter, (QrEncoder.BitsNeeded(data, 40) + 7) / 8, QrEncoder.DataCodewords(40, (int)barcode.QrErrorCorrection));

			case BarcodeKind.DataMatrix:
				BarcodeData.TwoDimensional(data, BarcodeData.DataMatrixCapacity, "Data Matrix", BarcodeEncoder.Parameter);

				return DataMatrixEncoder.Encode(data) ?? throw BarcodeEncoder.TooLarge(barcode, BarcodeEncoder.Parameter, DataMatrixEncoder.Codewords(data).Count, DataMatrixEncoder.MaxCodewords);

			default:
				// Checked against the most the symbol could hold before its codewords are built, so data of any length
				// costs no more than counting its bytes; then again at the level chosen
				BarcodeData.CheckCapacity(Encoding.UTF8.GetByteCount(data), BarcodeData.Pdf417Capacity(barcode.Pdf417ErrorCorrectionLevel ?? 0, barcode.Pdf417Columns ?? 0), "PDF417", BarcodeEncoder.Parameter);

				int codewords = Pdf417Encoder.Codewords(data).Count + 1;
				int level = barcode.Pdf417ErrorCorrectionLevel ?? Pdf417Encoder.RecommendedLevel(codewords);
				BarcodeData.TwoDimensional(data, BarcodeData.Pdf417Capacity(level, barcode.Pdf417Columns ?? 0), "PDF417", BarcodeEncoder.Parameter);

				return Pdf417Encoder.Encode(data, level, barcode.Pdf417Columns) ?? throw BarcodeEncoder.TooLarge(barcode, BarcodeEncoder.Parameter, codewords + (2 << level), Math.Min(Pdf417Encoder.MaxCodewords, 90 * (barcode.Pdf417Columns ?? 30)));
		}
	}

	/// <summary>
	/// Makes the exception for data a symbol can't hold, once it is encoded.
	/// </summary>
	private static ArgumentException TooLarge(BarcodeElement barcode, string parameter, int codewords, int capacity)
	{
		return new ArgumentException(ExceptionMessages.FormatBarcodeDataTooLarge(BarcodeEncoder.Name(barcode.Kind), codewords, capacity), parameter);
	}
}
