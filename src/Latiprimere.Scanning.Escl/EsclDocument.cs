namespace Latiprimere.Scanning.Escl;

/// <summary>
/// The answer to asking for a scan's next page: the page, or why there is none.
/// </summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Length">How many bytes the page has, if the scanner says.</param>
/// <param name="Content">The page as it comes, or <see langword="null"/> unless the status is 200. The receiver disposes
/// it, which ends the answer.</param>
internal sealed record EsclDocument(int Status, long? Length, Stream? Content);
