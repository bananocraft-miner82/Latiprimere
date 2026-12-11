using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Diagnostics;

/// <summary>
/// The Diagnostics page's Traces tab: Latiprimere's spans as each ended, newest first, filtered by text; the span
/// chosen with every tag and event (ADR 0068, "DA-6 in detail").
/// </summary>
internal sealed class TracesViewModel : CollectedListViewModel<SpanRecord>
{
	/// <summary>
	/// Initialises a new instance of the <see cref="TracesViewModel"/> class.
	/// </summary>
	/// <param name="collector">The spans collected.</param>
	/// <param name="clipboard">Where Copy puts the text.</param>
	public TracesViewModel(SpanCollector collector, IClipboardWriter clipboard)
		: base((collector ?? throw new ArgumentNullException(nameof(collector))).Spans, clipboard)
	{
	}

	/// <summary>Gets what the tab shows, which operations are traced, and how many spans it keeps.</summary>
	public static string IntroText
	{
		get
		{
			return DemoStrings.FormatTracesIntro(SpanCollector.Capacity);
		}
	}

	/// <inheritdoc/>
	protected override string NothingCollectedText
	{
		get
		{
			return DemoStrings.TracesNothingYet;
		}
	}

	/// <inheritdoc/>
	protected override bool HasText(SpanRecord entry, string text)
	{
		return entry.Contains(text);
	}

	/// <inheritdoc/>
	protected override string ToText(SpanRecord entry)
	{
		return entry.ToText();
	}
}
