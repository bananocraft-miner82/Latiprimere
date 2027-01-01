using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// The pages to print, typed as people write them.
/// </summary>
internal sealed partial class PagesOption : FormOption
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PagesOption"/> class.
	/// </summary>
	/// <param name="placement">What becomes of it on this printer.</param>
	/// <param name="ranges">The pages it starts at; empty for all.</param>
	public PagesOption(OptionPlacement placement, IReadOnlyList<PageRange> ranges)
		: base(PrintOptionKinds.PageRanges, placement)
	{
		this.Text = PageRangeText.Write(ranges);
	}

	/// <summary>Gets or sets the pages, such as <c>1-3, 7</c>; empty for all.</summary>
	[ObservableProperty]
	public partial string Text { get; set; }

	/// <summary>Gets the pages as they go into the job; empty for all, or when they can't be read.</summary>
	public IReadOnlyList<PageRange> Ranges
	{
		get
		{
			return this.IsUsed ? PageRangeText.Read(this.Text).Ranges : [];
		}
	}

	/// <inheritdoc/>
	public override bool IsSet
	{
		get
		{
			return this.Ranges.Count > 0;
		}
	}

	/// <inheritdoc/>
	public override string? FindProblem()
	{
		(_, PageRangeFault fault, string part) = PageRangeText.Read(this.Text);

		return fault switch
		{
			PageRangeFault.None => null,
			PageRangeFault.OutOfOrder => DialogStrings.FormatProblemPagesOrder(part),
			_ => DialogStrings.FormatProblemPagesInvalid(part)
		};
	}
}
