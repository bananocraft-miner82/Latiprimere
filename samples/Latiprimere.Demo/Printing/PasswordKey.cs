namespace Latiprimere.Demo.Printing;

/// <summary>
/// Which password held for the session: one for a whole print system, or for one printer by its URI.
/// </summary>
/// <param name="Scope">What it is for.</param>
/// <param name="PrinterUri">The printer's URI, or null for every printer the scope covers.</param>
internal sealed record PasswordKey(PrintSystemScope Scope, string? PrinterUri = null);
