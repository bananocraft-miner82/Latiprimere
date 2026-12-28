namespace Latiprimere.Scanning;

/// <summary>
/// Something scanned: one side of paper as an image, or a PDF, which may have several pages.
/// </summary>
public sealed class ScannedDocument
{
	/// <summary>
	/// Gets its place in the scan, from 1.
	/// </summary>
	public required int Number { get; init; }

	/// <summary>
	/// Gets its format, as the scanner sent it.
	/// </summary>
	public required ScanFormat Format { get; init; }

	/// <summary>
	/// Gets its bytes, read from the scanner as you read them. The stream can only be read forwards, once, and is
	/// closed when the next document is asked for or the scan is disposed; you needn't dispose it.
	/// </summary>
	/// <remarks>
	/// Reading it throws <see cref="ScanException"/> if the scanner stops sending, or sends more than
	/// <see cref="ScanOptions.MaxDocumentBytes"/>.
	/// </remarks>
	public required Stream Content { get; init; }
}
