namespace Latiprimere.Outbox.Storage;

/// <summary>
/// A document of a job in the outbox: what it is. Its data is in the job's folder, named by its place in the job.
/// </summary>
/// <param name="Format">The document's format.</param>
/// <param name="TextEncoding">The web name of a text document's encoding, such as <c>utf-8</c>; otherwise
/// <see langword="null"/>.</param>
internal sealed record OutboxDocumentRecord(DocumentFormat Format, string? TextEncoding);
