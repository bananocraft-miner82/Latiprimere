using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// The paper size: one from a list, or, where the printer takes custom sizes, one typed in.
/// </summary>
internal sealed partial class PaperOption : ListOption
{
	/// <summary>The value of the choice for a size typed in.</summary>
	public static readonly object CustomSize = new object();

	/// <summary>The custom sizes the printer takes.</summary>
	private readonly IReadOnlyList<MediaSizeRange> ranges;

	/// <summary>
	/// Initialises a new instance of the <see cref="PaperOption"/> class.
	/// </summary>
	/// <param name="placement">What becomes of it on this printer.</param>
	/// <param name="choices">The choices, the printer's default first.</param>
	/// <param name="selected">The one it starts at.</param>
	/// <param name="ranges">The custom sizes the printer takes.</param>
	/// <param name="typed">The custom size to start from, or <see langword="null"/>.</param>
	public PaperOption
	(
		OptionPlacement               placement,
		IReadOnlyList<Choice>         choices,
		Choice                        selected,
		IReadOnlyList<MediaSizeRange> ranges,
		MediaSize?                    typed
	)
		: base(PrintOptionKinds.MediaSize, placement, choices, selected)
	{
		ArgumentNullException.ThrowIfNull(ranges);

		this.ranges = ranges;
		this.CustomWidth = typed is null ? null : (decimal)typed.WidthMillimeters;
		this.CustomHeight = typed is null ? null : (decimal)typed.HeightMillimeters;
	}

	/// <summary>Gets or sets a typed size's width in millimetres.</summary>
	[ObservableProperty]
	public partial decimal? CustomWidth { get; set; }

	/// <summary>Gets or sets a typed size's height in millimetres.</summary>
	[ObservableProperty]
	public partial decimal? CustomHeight { get; set; }

	/// <summary>Gets a value indicating whether the size is typed in, rather than chosen from the list.</summary>
	public bool IsCustom
	{
		get
		{
			return ReferenceEquals(this.Value, PaperOption.CustomSize);
		}
	}

	/// <summary>
	/// Gets the size chosen or typed, or <see langword="null"/> for the printer's default, or when what is typed isn't a
	/// size.
	/// </summary>
	public MediaSize? Size
	{
		get
		{
			if (!this.IsCustom)
			{
				return this.Value as MediaSize;
			}

			return this.CustomWidth is > 0 && this.CustomHeight is > 0
				? MediaSize.Custom((double)this.CustomWidth.Value, (double)this.CustomHeight.Value)
				: null;
		}
	}

	/// <inheritdoc/>
	public override string? FindProblem()
	{
		if (!this.IsCustom)
		{
			return null;
		}

		if (this.Size is not MediaSize size)
		{
			return DialogStrings.ProblemPaperMissing;
		}

		return this.ranges.Any(range => range.Contains(size)) ? null : DialogStrings.FormatProblemPaperOutside(size.DisplayName);
	}

	/// <summary>
	/// Passes on that choosing another size may show or hide the boxes to type one in.
	/// </summary>
	/// <param name="e">What changed.</param>
	protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		base.OnPropertyChanged(e);

		if (e.PropertyName == nameof(this.Selected))
		{
			base.OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(nameof(this.IsCustom)));
		}
	}
}
