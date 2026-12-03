using Microsoft.Extensions.Logging;

namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// A log entry, as the Diagnostics page shows it.
/// </summary>
/// <param name="Time">When it was logged.</param>
/// <param name="Level">Its level.</param>
/// <param name="Category">Its category: the type that logged it, such as <c>Latiprimere.Ipp.IppPrintSystem</c>.</param>
/// <param name="Message">The message.</param>
/// <param name="ExceptionType">The type of the exception logged with it, or null.</param>
/// <param name="ExceptionMessage">That exception's message, or null.</param>
internal sealed record LogEntry(
	DateTimeOffset Time,
	LogLevel Level,
	string Category,
	string Message,
	string? ExceptionType,
	string? ExceptionMessage)
{
	/// <summary>Gets when it was logged, as the page shows it.</summary>
	public string TimeText
	{
		get
		{
			return DiagnosticsText.FormatTime(this.Time);
		}
	}

	/// <summary>Gets the exception's type and message, or null when none was logged.</summary>
	public string? ExceptionText
	{
		get
		{
			return this.ExceptionType == null ? null : $"{this.ExceptionType}: {this.ExceptionMessage}";
		}
	}

	/// <summary>
	/// Gives the entry as text, to copy.
	/// </summary>
	/// <returns>The text: one line, and a second for an exception.</returns>
	public string ToText()
	{
		string line = $"{this.TimeText} {this.Level} {this.Category}: {this.Message}";

		return this.ExceptionText == null ? line : line + Environment.NewLine + "    " + this.ExceptionText;
	}
}
