namespace Latiprimere.Demo.Printing;

/// <summary>
/// A job printed in this session, as the Jobs page lists it.
/// </summary>
/// <param name="Job">The job, as the printer gave it.</param>
/// <param name="PrinterName">The printer it went to.</param>
/// <param name="ContentName">What was printed, such as the file's name or "Test page".</param>
/// <param name="SubmittedAt">When it was submitted.</param>
internal sealed record SessionJob(IPrintJob Job, string PrinterName, string ContentName, DateTimeOffset SubmittedAt);
