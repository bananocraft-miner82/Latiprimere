namespace Latiprimere.EndToEnd.Support;

/// <summary>
/// The hashes of the secrets that <see cref="CloudEnd"/>'s office and client sign in with.
/// </summary>
/// <param name="OfficeHash">The office's.</param>
/// <param name="ClientHash">The client's.</param>
internal sealed record CloudAccounts(string OfficeHash, string ClientHash);
