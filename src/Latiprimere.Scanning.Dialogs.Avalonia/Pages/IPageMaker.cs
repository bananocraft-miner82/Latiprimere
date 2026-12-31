namespace Latiprimere.Scanning.Dialogs.Avalonia.Pages;

/// <summary>
/// Makes a page again as it was adjusted. Each user interface framework decodes and saves JPEGs its own way, so this is what
/// a dialog for another one brings (ADR 0103, D6).
/// </summary>
internal interface IPageMaker
{
	/// <summary>
	/// Makes a page again, off the UI thread.
	/// </summary>
	/// <param name="jpeg">The page, as the scanner sent it.</param>
	/// <param name="resolution">The resolution it was scanned at, or <see langword="null"/>.</param>
	/// <param name="adjustments">What is done to it.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A new JPEG, stored upright, with nothing in it of what was cut off or of what else the scanner's had.</returns>
	/// <exception cref="ScanException">It can't be made: it has too many pixels or is damaged, or nothing is left of it.</exception>
	/// <exception cref="OperationCanceledException">It was stopped.</exception>
	Task<byte[]> MakeAsync(byte[] jpeg, int? resolution, PageAdjustments adjustments, CancellationToken cancellationToken);
}
