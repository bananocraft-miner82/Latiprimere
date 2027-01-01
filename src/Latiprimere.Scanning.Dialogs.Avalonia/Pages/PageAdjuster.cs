using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Scanning.Dialogs.Avalonia.Resources;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Pages;

/// <summary>
/// The tools while a page is being adjusted: how much is cut off each side, how far it is straightened, and its brightness and
/// contrast, each typed or dragged. The page itself stays as it is until the user applies it (ADR 0103, D1 to D3 and D8).
/// </summary>
/// <remarks>Lengths are in millimetres, as the user sees the page, and go in tenths.</remarks>
internal sealed partial class PageAdjuster : ObservableObject
{
	/// <summary>How many steps a millimetre has.</summary>
	private const int Steps = 10;

	/// <summary>How far one press of an arrow key goes in brightness or contrast.</summary>
	private const int ToneIncrement = 5;

	/// <summary>What was done to the page before, with what was cut off as the user sees it.</summary>
	private readonly PageAdjustments before;

	/// <summary>What is cut off the left and right, where the user has typed something.</summary>
	private (decimal? Left, decimal? Right) across;

	/// <summary>What is cut off the top and bottom.</summary>
	private (decimal? Top, decimal? Bottom) down;

	/// <summary>
	/// Initialises a new instance of the <see cref="PageAdjuster"/> class, with what was done to the page before.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="hasOthers">Whether there are other pages to use it on.</param>
	public PageAdjuster(PageItem page, bool hasOthers)
	{
		ArgumentNullException.ThrowIfNull(page);

		this.Page = page;
		this.HasOthers = hasOthers;
		(this.Width, this.Height) = page.SeenSize;
		this.before = page.Adjustments with { Crop = page.SeenCrop };

		this.Angle = new AdjusterValue
		(
			ScanDialogStrings.AdjustStraighten,
			ScanDialogStrings.AdjustStraightenName,
			PageAdjustments.MaxAngle,
			0.1m,
			1,
			this.before.Angle
		);

		this.Brightness = PageAdjuster.MakeTone(ScanDialogStrings.AdjustBrightness, ScanDialogStrings.AdjustBrightnessName, this.before.Brightness);
		this.Contrast = PageAdjuster.MakeTone(ScanDialogStrings.AdjustContrast, ScanDialogStrings.AdjustContrastName, this.before.Contrast);
		this.SetCrop(this.before.Crop);

		foreach (AdjusterValue value in new[] { this.Angle, this.Brightness, this.Contrast })
		{
			value.PropertyChanged += this.Value_PropertyChanged;
		}
	}

	/// <summary>Gets the page.</summary>
	public PageItem Page { get; }

	/// <summary>Gets a value indicating whether there are other pages to use it on.</summary>
	public bool HasOthers { get; }

	/// <summary>Gets how wide the page is.</summary>
	public double Width { get; }

	/// <summary>Gets how high it is.</summary>
	public double Height { get; }

	/// <summary>Gets how far to straighten the page, in degrees clockwise.</summary>
	public AdjusterValue Angle { get; }

	/// <summary>Gets how much brighter to make it.</summary>
	public AdjusterValue Brightness { get; }

	/// <summary>Gets how much more contrast to give it.</summary>
	public AdjusterValue Contrast { get; }

	/// <summary>Gets what to do to the page, except for what is cut off, which the frame shows.</summary>
	public PageAdjustments Preview
	{
		get
		{
			return new PageAdjustments
			{
				Angle      = this.Angle.Value,
				Brightness = (int)this.Brightness.Value,
				Contrast   = (int)this.Contrast.Value
			};
		}
	}

	/// <summary>Gets or sets a value indicating whether to do the same to every page, but for straightening it, as each goes in
	/// crooked in its own way.</summary>
	[ObservableProperty]
	public partial bool IsForEveryPage { get; set; }

	/// <summary>Gets or sets how much is cut off the left; an empty field is none.</summary>
	public decimal? Left
	{
		get
		{
			return this.across.Left;
		}
		set
		{
			this.Set((PageAdjuster.Limit(value, this.MaxLeft), this.across.Right), this.down);
		}
	}

	/// <summary>Gets or sets how much is cut off the top.</summary>
	public decimal? Top
	{
		get
		{
			return this.down.Top;
		}
		set
		{
			this.Set(this.across, (PageAdjuster.Limit(value, this.MaxTop), this.down.Bottom));
		}
	}

	/// <summary>Gets or sets how much is cut off the right.</summary>
	public decimal? Right
	{
		get
		{
			return this.across.Right;
		}
		set
		{
			this.Set((this.across.Left, PageAdjuster.Limit(value, this.MaxRight)), this.down);
		}
	}

	/// <summary>Gets or sets how much is cut off the bottom.</summary>
	public decimal? Bottom
	{
		get
		{
			return this.down.Bottom;
		}
		set
		{
			this.Set(this.across, (this.down.Top, PageAdjuster.Limit(value, this.MaxBottom)));
		}
	}

	/// <summary>Gets the most that can be cut off the left, with what is cut off the right.</summary>
	public decimal MaxLeft
	{
		get
		{
			return PageAdjuster.FindMost(this.Width, this.across.Right);
		}
	}

	/// <summary>Gets the most that can be cut off the top.</summary>
	public decimal MaxTop
	{
		get
		{
			return PageAdjuster.FindMost(this.Height, this.down.Bottom);
		}
	}

	/// <summary>Gets the most that can be cut off the right.</summary>
	public decimal MaxRight
	{
		get
		{
			return PageAdjuster.FindMost(this.Width, this.across.Left);
		}
	}

	/// <summary>Gets the most that can be cut off the bottom.</summary>
	public decimal MaxBottom
	{
		get
		{
			return PageAdjuster.FindMost(this.Height, this.down.Top);
		}
	}

	/// <summary>Gets what is cut off.</summary>
	public PageCrop Crop
	{
		get
		{
			return new PageCrop
			(
				(double)(this.across.Left ?? 0),
				(double)(this.down.Top ?? 0),
				(double)(this.across.Right ?? 0),
				(double)(this.down.Bottom ?? 0)
			);
		}
	}

	/// <summary>
	/// Works out what to do to a page.
	/// </summary>
	/// <param name="page">This page, or another when <see cref="IsForEveryPage"/> is set. What wasn't used here, now or
	/// before, stays as it is there: brightening every page doesn't undo how one of them was cropped.</param>
	/// <returns>What to do, with what is cut off as the user sees that page.</returns>
	public PageAdjustments GetFor(PageItem page)
	{
		ArgumentNullException.ThrowIfNull(page);

		PageAdjustments now = this.Preview with { Crop = this.Crop };

		if (ReferenceEquals(page, this.Page))
		{
			return now;
		}

		PageAdjustments there = page.Adjustments;
		bool isUndone = now == PageAdjustments.None && this.before != PageAdjustments.None;
		bool isCropped = isUndone || now.Crop != default || this.before.Crop != default;
		bool isToned = isUndone || (now.Brightness, now.Contrast) != (0, 0) || (this.before.Brightness, this.before.Contrast) != (0, 0);

		return new PageAdjustments
		{
			Angle      = there.Angle,
			Crop       = isCropped ? now.Crop : page.SeenCrop,
			Brightness = isToned ? now.Brightness : there.Brightness,
			Contrast   = isToned ? now.Contrast : there.Contrast
		};
	}

	/// <summary>
	/// Sets what is cut off, as when a drag is given up.
	/// </summary>
	/// <param name="crop">What.</param>
	public void SetCrop(PageCrop crop)
	{
		decimal left = PageAdjuster.Round(crop.Left, PageAdjuster.FindMost(this.Width, 0));
		decimal top = PageAdjuster.Round(crop.Top, PageAdjuster.FindMost(this.Height, 0));

		this.Set
		(
			(left, PageAdjuster.Round(crop.Right, PageAdjuster.FindMost(this.Width, left))),
			(top, PageAdjuster.Round(crop.Bottom, PageAdjuster.FindMost(this.Height, top)))
		);
	}

	/// <summary>
	/// Moves edges of the frame, as by dragging them. They stop at the edge of the page, and short of the opposite one.
	/// </summary>
	/// <param name="edges">Which.</param>
	/// <param name="x">Where to, from the left of the page. Only for the left or right one.</param>
	/// <param name="y">Where to, from the top. Only for the top or bottom one.</param>
	public void Move(PageEdges edges, double x, double y)
	{
		(decimal? left, decimal? right) = this.across;
		(decimal? top, decimal? bottom) = this.down;

		if (edges.HasFlag(PageEdges.Left))
		{
			left = PageAdjuster.Round(x, this.MaxLeft);
		}

		if (edges.HasFlag(PageEdges.Right))
		{
			right = PageAdjuster.Round(this.Width - x, this.MaxRight);
		}

		if (edges.HasFlag(PageEdges.Top))
		{
			top = PageAdjuster.Round(y, this.MaxTop);
		}

		if (edges.HasFlag(PageEdges.Bottom))
		{
			bottom = PageAdjuster.Round(this.Height - y, this.MaxBottom);
		}

		this.Set((left, right), (top, bottom));
	}

	/// <summary>
	/// Undoes everything that was done to the page, once the user applies that.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsAdjusted))]
	private void ResetToScanned()
	{
		this.SetCrop(default);
		this.Angle.Typed = 0;
		this.Brightness.Typed = 0;
		this.Contrast.Typed = 0;
	}

	/// <summary>
	/// Says whether there is something to undo.
	/// </summary>
	/// <returns>Whether there is.</returns>
	private bool IsAdjusted()
	{
		return this.Crop != default || this.Preview != PageAdjustments.None;
	}

	/// <summary>
	/// Makes the number for brightness or contrast.
	/// </summary>
	/// <param name="title">What it is called.</param>
	/// <param name="name">What a screen reader calls it.</param>
	/// <param name="value">What it is now.</param>
	/// <returns>The number.</returns>
	private static AdjusterValue MakeTone(string title, string name, int value)
	{
		return new AdjusterValue(title, name, PageAdjustments.MaxTone, PageAdjuster.ToneIncrement, 0, value);
	}

	/// <summary>
	/// Passes on that a number changed.
	/// </summary>
	/// <param name="sender">The number.</param>
	/// <param name="e">What changed.</param>
	private void Value_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(AdjusterValue.Value))
		{
			this.OnPropertyChanged(nameof(this.Preview));
			this.ResetToScannedCommand.NotifyCanExecuteChanged();
		}
	}

	/// <summary>
	/// Finds the most that can be cut off a side.
	/// </summary>
	/// <param name="size">How long the page is that way.</param>
	/// <param name="opposite">What is cut off the other side.</param>
	/// <returns>The most, in whole steps.</returns>
	private static decimal FindMost(double size, decimal? opposite)
	{
		// Rounded first: from .NET 11 a decimal gets every digit of the double, and 96.6 may be a hair less
		decimal room = Math.Round((decimal)(size - PageItem.MinKept), 6) - (opposite ?? 0);

		return Math.Max(Math.Floor(room * PageAdjuster.Steps) / PageAdjuster.Steps, 0);
	}

	/// <summary>
	/// Keeps a number that was typed within what is possible.
	/// </summary>
	/// <param name="value">The number, or <see langword="null"/> for an empty field.</param>
	/// <param name="most">The most it can be.</param>
	/// <returns>The number.</returns>
	private static decimal? Limit(decimal? value, decimal most)
	{
		return value is decimal number ? Math.Clamp(number, 0, most) : null;
	}

	/// <summary>
	/// Rounds a length to a step, within what is possible.
	/// </summary>
	/// <param name="value">The length.</param>
	/// <param name="most">The most it can be.</param>
	/// <returns>The length.</returns>
	private static decimal Round(double value, decimal most)
	{
		// Before it is a decimal, which can't hold every double
		return Math.Round((decimal)Math.Clamp(value, 0, (double)most) * PageAdjuster.Steps) / PageAdjuster.Steps;
	}

	/// <summary>
	/// Sets what is cut off, and says so.
	/// </summary>
	/// <param name="across">Off the left and right.</param>
	/// <param name="down">Off the top and bottom.</param>
	private void Set((decimal? Left, decimal? Right) across, (decimal? Top, decimal? Bottom) down)
	{
		if (across == this.across && down == this.down)
		{
			return;
		}

		this.across = across;
		this.down = down;

		// The sides, before what limits them, so a field never has more than its limit for a moment
		this.OnPropertyChanged(nameof(this.Left));
		this.OnPropertyChanged(nameof(this.Top));
		this.OnPropertyChanged(nameof(this.Right));
		this.OnPropertyChanged(nameof(this.Bottom));
		this.OnPropertyChanged(nameof(this.MaxLeft));
		this.OnPropertyChanged(nameof(this.MaxTop));
		this.OnPropertyChanged(nameof(this.MaxRight));
		this.OnPropertyChanged(nameof(this.MaxBottom));
		this.OnPropertyChanged(nameof(this.Crop));
		this.ResetToScannedCommand.NotifyCanExecuteChanged();
	}
}
