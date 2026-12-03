using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Diagnostics;

/// <summary>
/// The Diagnostics page's Metrics tab: a row for each of Latiprimere's instruments and set of tags, with a counter's
/// total and a histogram's count, latest, average and largest; filtered by text, and reset by Clear (ADR 0068,
/// "DA-6 in detail", decision 4).
/// </summary>
internal sealed partial class MetricsViewModel : ObservableObject
{
	private readonly MetricCollector collector;  // What the instruments measured
	private readonly IClipboardWriter clipboard; // Where Copy puts the text
	private List<MetricRow> rows = [];           // Every row, before the filter
	private long readVersion = -1;               // The collector's version last read

	/// <summary>
	/// Initialises a new instance of the <see cref="MetricsViewModel"/> class.
	/// </summary>
	/// <param name="collector">What the instruments measured.</param>
	/// <param name="clipboard">Where Copy puts the text.</param>
	public MetricsViewModel(MetricCollector collector, IClipboardWriter clipboard)
	{
		ArgumentNullException.ThrowIfNull(collector);
		ArgumentNullException.ThrowIfNull(clipboard);

		this.collector = collector;
		this.clipboard = clipboard;
		this.FilterText = string.Empty;

		this.Rows.CollectionChanged += (_, _) =>
		{
			this.OnPropertyChanged(nameof(this.EmptyText));
			this.CopyAllCommand.NotifyCanExecuteChanged();
		};
	}

	/// <summary>Gets the rows shown, in the order the instruments were published and first measured.</summary>
	public ObservableCollection<MetricRow> Rows { get; } = [];

	/// <summary>Gets or sets the text filter.</summary>
	[ObservableProperty]
	public partial string FilterText { get; set; }

	/// <summary>Gets or sets the row chosen, or null.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(CopySelectedCommand))]
	public partial MetricRow? SelectedRow { get; set; }

	/// <summary>Gets what the tab says when it shows nothing, or null when it shows something.</summary>
	public string? EmptyText
	{
		get
		{
			if (this.Rows.Count > 0)
			{
				return null;
			}

			return this.rows.Count == 0 ? DemoStrings.MetricsNothingYet : DemoStrings.DiagnosticsNothingMatches;
		}
	}

	/// <summary>
	/// Reads the instruments again, if anything has changed since the last read.
	/// </summary>
	public void Refresh()
	{
		if (this.collector.Version == this.readVersion)
		{
			return;
		}

		MetricsSnapshot snapshot = this.collector.Read();
		List<MetricRow> read = [];

		// Each instrument's series, or the instrument alone until it measures something
		foreach (MetricInstrument instrument in snapshot.Instruments)
		{
			List<MetricSeries> series = [.. snapshot.Series.Where(candidate => candidate.Instrument.Name == instrument.Name)];

			if (series.Count == 0)
			{
				read.Add(new MetricRow(instrument, null));
			}
			else
			{
				read.AddRange(series.Select(candidate => new MetricRow(instrument, candidate)));
			}
		}

		this.readVersion = snapshot.Version;
		this.rows = read;
		this.Show();
	}

	/// <summary>
	/// Shows the rows the filter lets through.
	/// </summary>
	partial void OnFilterTextChanged(string value)
	{
		this.Show();
	}

	/// <summary>
	/// Shows the rows the filter lets through, keeping the row chosen.
	/// </summary>
	private void Show()
	{
		string? selectedKey = this.SelectedRow?.Key;
		string text = (this.FilterText ?? string.Empty).Trim();

		this.Rows.Clear();

		foreach (MetricRow row in this.rows.Where(row => text.Length == 0 || row.Contains(text)))
		{
			this.Rows.Add(row);
		}

		this.SelectedRow = this.Rows.FirstOrDefault(row => row.Key == selectedKey);
		this.OnPropertyChanged(nameof(this.EmptyText));
	}

	/// <summary>
	/// Forgets what the instruments have measured, keeping the instruments.
	/// </summary>
	[RelayCommand]
	private void Clear()
	{
		this.collector.Clear();
		this.Refresh();
	}

	/// <summary>
	/// Copies the row chosen.
	/// </summary>
	/// <returns>A task that completes once it is copied.</returns>
	[RelayCommand(CanExecute = nameof(CanCopySelected))]
	private async Task CopySelectedAsync()
	{
		if (this.SelectedRow is MetricRow row)
		{
			await this.clipboard.SetTextAsync(row.ToText());
		}
	}

	/// <summary>
	/// Copies every row shown.
	/// </summary>
	/// <returns>A task that completes once they are copied.</returns>
	[RelayCommand(CanExecute = nameof(CanCopyAll))]
	private async Task CopyAllAsync()
	{
		await this.clipboard.SetTextAsync(string.Join(Environment.NewLine, this.Rows.Select(row => row.ToText())));
	}

	/// <summary>
	/// Checks whether a row is chosen, to copy.
	/// </summary>
	/// <returns>Whether one is.</returns>
	private bool CanCopySelected()
	{
		return this.SelectedRow != null;
	}

	/// <summary>
	/// Checks whether any row is shown, to copy.
	/// </summary>
	/// <returns>Whether one is.</returns>
	private bool CanCopyAll()
	{
		return this.Rows.Count > 0;
	}
}
