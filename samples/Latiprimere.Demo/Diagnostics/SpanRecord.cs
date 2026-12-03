using System.Globalization;
using System.Text;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// A span of Latiprimere's that has ended, copied from its <see cref="System.Diagnostics.Activity"/> as the
/// Diagnostics page shows it.
/// </summary>
/// <param name="Name">The span's name, such as <c>latiprimere.job.submit</c>.</param>
/// <param name="Start">When it started.</param>
/// <param name="Duration">How long it took.</param>
/// <param name="Outcome">How it ended.</param>
/// <param name="PrintSystem">The print system it was about (<c>latiprimere.print_system</c>), or null.</param>
/// <param name="PrinterId">The printer it was about (<c>latiprimere.printer.id</c>), or null.</param>
/// <param name="Tags">Every tag, in the order set.</param>
/// <param name="Events">Its events, in order.</param>
internal sealed record SpanRecord(
	string Name,
	DateTimeOffset Start,
	TimeSpan Duration,
	SpanOutcome Outcome,
	string? PrintSystem,
	string? PrinterId,
	IReadOnlyList<TelemetryTag> Tags,
	IReadOnlyList<SpanEventRecord> Events)
{
	/// <summary>Gets when it started, as the page shows it.</summary>
	public string StartText
	{
		get
		{
			return DiagnosticsText.FormatTime(this.Start);
		}
	}

	/// <summary>Gets how long it took, as the page shows it.</summary>
	public string DurationText
	{
		get
		{
			return DiagnosticsText.FormatDuration(this.Duration);
		}
	}

	/// <summary>Gets how it ended, in words.</summary>
	public string OutcomeText
	{
		get
		{
			return this.Outcome switch
			{
				SpanOutcome.Failed => DemoStrings.SpanFailed,
				SpanOutcome.CanceledByCaller => DemoStrings.SpanCanceledByCaller,
				_ => DemoStrings.SpanSucceeded,
			};
		}
	}

	/// <summary>Gets a value indicating whether it failed.</summary>
	public bool IsFailed
	{
		get
		{
			return this.Outcome == SpanOutcome.Failed;
		}
	}

	/// <summary>Gets the print system and printer it was about, as one line, or empty when neither is known.</summary>
	public string Subject
	{
		get
		{
			return string.Join(" · ", new[] { this.PrintSystem, this.PrinterId }.Where(part => !string.IsNullOrEmpty(part)));
		}
	}

	/// <summary>
	/// Gives the span as text, to copy: a line for it, then its tags and events.
	/// </summary>
	/// <returns>The text.</returns>
	public string ToText()
	{
		StringBuilder text = new StringBuilder();

		text.Append(CultureInfo.CurrentCulture, $"{this.StartText} {this.Name} {this.DurationText} {this.OutcomeText}");

		foreach (TelemetryTag tag in this.Tags)
		{
			text.AppendLine().Append(CultureInfo.CurrentCulture, $"    {tag.Key}={tag.Value}");
		}

		foreach (SpanEventRecord spanEvent in this.Events)
		{
			text.AppendLine().Append(CultureInfo.CurrentCulture, $"    event {spanEvent.Text}");
		}

		return text.ToString();
	}

	/// <summary>
	/// Checks whether the span has some text: in its name, outcome, a tag's name or value, or an event.
	/// </summary>
	/// <param name="text">The text to find.</param>
	/// <returns>Whether it is there, ignoring case.</returns>
	public bool Contains(string text)
	{
		return this.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
			|| this.OutcomeText.Contains(text, StringComparison.OrdinalIgnoreCase)
			|| this.Tags.Any(tag => tag.Key.Contains(text, StringComparison.OrdinalIgnoreCase) || tag.Value.Contains(text, StringComparison.OrdinalIgnoreCase))
			|| this.Events.Any(spanEvent => spanEvent.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
	}
}
