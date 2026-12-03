namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// What a <see cref="CappedLog{T}"/> gave when read.
/// </summary>
/// <typeparam name="T">The kind of entry.</typeparam>
/// <param name="Entries">The entries added since the last read, oldest first.</param>
/// <param name="LastSequence">The number of the last entry added, to read after next time.</param>
/// <param name="Dropped">How many entries have been dropped, as it was full, since it was last cleared.</param>
internal sealed record CappedLogRead<T>(IReadOnlyList<T> Entries, long LastSequence, long Dropped);
