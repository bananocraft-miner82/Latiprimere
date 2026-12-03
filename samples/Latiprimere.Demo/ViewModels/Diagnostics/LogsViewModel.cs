using System.Collections.ObjectModel;
using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;
using Microsoft.Extensions.Logging;

namespace Latiprimere.Demo.ViewModels.Diagnostics;

/// <summary>
/// The Diagnostics page's Logs tab: the log entries collected since the demo started, newest first, filtered by the
/// lowest level, the category and text (ADR 0068, "DA-6 in detail").
/// </summary>
internal sealed class LogsViewModel : CollectedListViewModel<LogEntry>
{
	private LogLevelChoice minimumLevel;     // The lowest level shown
	private CategoryChoice selectedCategory; // The category shown, or every one

	/// <summary>
	/// Initialises a new instance of the <see cref="LogsViewModel"/> class.
	/// </summary>
	/// <param name="collector">The log entries collected.</param>
	/// <param name="clipboard">Where Copy puts the text.</param>
	public LogsViewModel(LogCollector collector, IClipboardWriter clipboard)
		: base((collector ?? throw new ArgumentNullException(nameof(collector))).Entries, clipboard)
	{
		// From Debug, the lowest level collected, so the first shows everything
		this.Levels =
		[
			.. new[] { LogLevel.Debug, LogLevel.Information, LogLevel.Warning, LogLevel.Error, LogLevel.Critical }
				.Select(level => new LogLevelChoice(level, DemoStrings.FormatLogLevelAndUp(level))),
		];

		this.minimumLevel = this.Levels[0];
		this.selectedCategory = new CategoryChoice(null, DemoStrings.LogAllCategories);
		this.Categories.Add(this.selectedCategory);
	}

	/// <summary>Gets what the tab shows, and how many entries it keeps.</summary>
	public static string IntroText
	{
		get
		{
			return DemoStrings.FormatLogsIntro(LogCollector.Capacity);
		}
	}

	/// <summary>Gets the levels to show from.</summary>
	public IReadOnlyList<LogLevelChoice> Levels { get; }

	/// <summary>Gets the categories seen so far, after "every category".</summary>
	public ObservableCollection<CategoryChoice> Categories { get; } = [];

	/// <summary>Gets or sets the lowest level shown.</summary>
	public LogLevelChoice MinimumLevel
	{
		get
		{
			return this.minimumLevel;
		}

		set
		{
			if (value != null && this.SetProperty(ref this.minimumLevel, value))
			{
				this.Refilter();
			}
		}
	}

	/// <summary>Gets or sets the category shown, or "every category".</summary>
	public CategoryChoice SelectedCategory
	{
		get
		{
			return this.selectedCategory;
		}

		set
		{
			if (value != null && this.SetProperty(ref this.selectedCategory, value))
			{
				this.Refilter();
			}
		}
	}

	/// <inheritdoc/>
	protected override string NothingCollectedText
	{
		get
		{
			return DemoStrings.LogsNothingYet;
		}
	}

	/// <inheritdoc/>
	protected override bool IsShown(LogEntry entry)
	{
		return entry.Level >= this.MinimumLevel.Level
			&& (this.SelectedCategory.Category == null || entry.Category == this.SelectedCategory.Category)
			&& base.IsShown(entry);
	}

	/// <inheritdoc/>
	protected override bool HasText(LogEntry entry, string text)
	{
		return entry.Message.Contains(text, StringComparison.OrdinalIgnoreCase)
			|| entry.Category.Contains(text, StringComparison.OrdinalIgnoreCase)
			|| entry.Level.ToString().Contains(text, StringComparison.OrdinalIgnoreCase)
			|| (entry.ExceptionText?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false);
	}

	/// <inheritdoc/>
	protected override string ToText(LogEntry entry)
	{
		return entry.ToText();
	}

	/// <inheritdoc/>
	protected override void OnCollected(IReadOnlyList<LogEntry> entries)
	{
		// Each category seen goes into the list, in order of name, after "every category"
		foreach (string category in entries.Select(entry => entry.Category).Distinct(StringComparer.Ordinal))
		{
			if (this.Categories.Any(choice => choice.Category == category))
			{
				continue;
			}

			int index = 1;

			while (index < this.Categories.Count && string.CompareOrdinal(this.Categories[index].Category, category) < 0)
			{
				index++;
			}

			this.Categories.Insert(index, new CategoryChoice(category, category));
		}
	}
}
