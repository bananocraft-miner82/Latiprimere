namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// A job the fake printer was given: its document, read while the stream was open, and its options.
/// </summary>
/// <param name="Format">The document's format.</param>
/// <param name="Document">The document's bytes.</param>
/// <param name="Password">The PDF's password, or null.</param>
/// <param name="Options">The options.</param>
internal sealed record SubmittedJob(DocumentFormat Format, byte[] Document, string? Password, PrintOptions Options);
