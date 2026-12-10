namespace Latiprimere.Documents.Elements;

/// <summary>
/// A barcode's symbology (ADR 0078, D8): the same as Latiprimere.Documents.Commands' builders print.
/// </summary>
public enum BarcodeKind
{
	/// <summary>Code 128: printable ASCII, digits packed in pairs where that is shorter.</summary>
	Code128 = 0,

	/// <summary>Code 39: digits, capital letters, space and <c>- . $ / + %</c>.</summary>
	Code39 = 1,

	/// <summary>EAN-13: 12 digits, or 13 with the check digit, which is added when left out.</summary>
	Ean13 = 2,

	/// <summary>EAN-8: 7 digits, or 8 with the check digit.</summary>
	Ean8 = 3,

	/// <summary>UPC-A: 11 digits, or 12 with the check digit.</summary>
	UpcA = 4,

	/// <summary>Interleaved 2 of 5: an even number of digits.</summary>
	Interleaved2Of5 = 5,

	/// <summary>A QR code, model 2: any text, as UTF-8 where it isn't digits or QR's alphanumeric characters.</summary>
	QrCode = 6,

	/// <summary>Data Matrix, ECC 200, square: any text, as UTF-8.</summary>
	DataMatrix = 7,

	/// <summary>PDF417: any text, as UTF-8.</summary>
	Pdf417 = 8,
}
