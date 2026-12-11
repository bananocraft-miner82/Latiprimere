using Microsoft.Extensions.Logging;

namespace Latiprimere.Demo.ViewModels.Diagnostics;

/// <summary>
/// A lowest level the Logs tab can show from.
/// </summary>
/// <param name="Level">The level.</param>
/// <param name="Text">How the list names it, such as "Warning and up".</param>
internal sealed record LogLevelChoice(LogLevel Level, string Text);
