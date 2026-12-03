using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Diagnostics;

/// <summary>
/// A row of the Metrics tab: what an instrument measured with one set of tags, or the instrument alone, before it has
/// measured anything.
/// </summary>
/// <param name="Instrument">The instrument.</param>
/// <param name="Series">What it measured with one set of tags, or null.</param>
internal sealed record MetricRow(MetricInstrument Instrument, MetricSeries? Series)
{
	/// <summary>Gets what tells the row apart from the others: the instrument's name and the tags.</summary>
	public string Key
	{
		get
		{
			return this.Instrument.Name + "\n" + this.TagsText;
		}
	}

	/// <summary>Gets the instrument's name and unit.</summary>
	public string Title
	{
		get
		{
			return string.IsNullOrEmpty(this.Instrument.Unit)
				? this.Instrument.Name
				: DemoStrings.FormatMetricTitle(this.Instrument.Name, this.Instrument.Unit);
		}
	}

	/// <summary>Gets what the instrument measures, in the library's words.</summary>
	public string Description
	{
		get
		{
			return this.Instrument.Description ?? string.Empty;
		}
	}

	/// <summary>Gets the tags, or "no tags".</summary>
	public string TagsText
	{
		get
		{
			if (this.Series == null)
			{
				return string.Empty;
			}

			return this.Series.Tags.Count == 0 ? DemoStrings.MetricNoTags : TelemetryTag.Join(this.Series.Tags);
		}
	}

	/// <summary>Gets the figures: a counter's total, or a histogram's count, latest, average and largest.</summary>
	public string ValuesText
	{
		get
		{
			if (this.Series is not MetricSeries series)
			{
				return DemoStrings.MetricNothingMeasured;
			}

			if (this.Instrument.Kind == InstrumentKind.Counter)
			{
				return DemoStrings.FormatMetricTotal(DiagnosticsText.FormatNumber(series.Sum));
			}

			return DemoStrings.FormatMetricSummary(
				series.Count,
				this.WithUnit(series.Last),
				this.WithUnit(series.Average),
				this.WithUnit(series.Max));
		}
	}

	/// <summary>
	/// Checks whether the row has a text: in the instrument's name or description, a tag or a figure.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>Whether it is there, ignoring case.</returns>
	public bool Contains(string text)
	{
		return this.Title.Contains(text, StringComparison.OrdinalIgnoreCase)
			|| this.Description.Contains(text, StringComparison.OrdinalIgnoreCase)
			|| this.TagsText.Contains(text, StringComparison.OrdinalIgnoreCase)
			|| this.ValuesText.Contains(text, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Gives the row as text, to copy.
	/// </summary>
	/// <returns>The text.</returns>
	public string ToText()
	{
		return this.TagsText.Length == 0
			? $"{this.Title}: {this.ValuesText}"
			: $"{this.Title} [{this.TagsText}]: {this.ValuesText}";
	}

	/// <summary>
	/// Writes a figure with the instrument's unit, unless the unit is only an annotation such as <c>{job}</c>.
	/// </summary>
	/// <param name="value">The figure.</param>
	/// <returns>The text.</returns>
	private string WithUnit(double value)
	{
		string number = DiagnosticsText.FormatNumber(value);
		string? unit = this.Instrument.Unit;

		return string.IsNullOrEmpty(unit) || unit.StartsWith('{') ? number : $"{number} {unit}";
	}
}
