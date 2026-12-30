namespace Latiprimere;

/// <summary>
/// What a dialog tells the user went wrong, in plain words, and in the detail its exception gives.
/// </summary>
/// <param name="Title">What went wrong.</param>
/// <param name="Detail">More about it, or <see langword="null"/>.</param>
internal sealed record DialogMessage(string Title, string? Detail = null);
