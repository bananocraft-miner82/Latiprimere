using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// How fast a label printer prints, inside one of the ranges it lists.
/// </summary>
internal sealed partial class SpeedOption : FormOption
{
	/// <summary>The speeds the printer takes.</summary>
	private readonly IReadOnlyList<PrintSpeedRange> speeds;

	/// <summary>
	/// Initialises a new instance of the <see cref="SpeedOption"/> class.
	/// </summary>
	/// <param name="placement">What becomes of it on this printer.</param>
	/// <param name="speeds">The speeds the printer takes.</param>
	/// <param name="speed">The speed it starts at, or <see langword="null"/> for the printer's own.</param>
	public SpeedOption(OptionPlacement placement, IReadOnlyList<PrintSpeedRange> speeds, double? speed)
		: base(PrintOptionKinds.PrintSpeed, placement)
	{
		ArgumentNullException.ThrowIfNull(speeds);

		this.speeds = speeds;
		this.Speed = (decimal?)speed;
	}

	/// <summary>Gets or sets the speed in millimetres per second, or <see langword="null"/> for the printer's own.</summary>
	[ObservableProperty]
	public partial decimal? Speed { get; set; }

	/// <summary>Gets the speed as it goes into the job, or <see langword="null"/> for the printer's own, or for one typed
	/// that it doesn't take.</summary>
	public double? Value
	{
		get
		{
			return this.IsFixed || (this.IsUsed && this.FindProblem() is null) ? (double?)this.Speed : null;
		}
	}

	/// <summary>Gets the speeds the printer takes, in words.</summary>
	public string SpeedsText
	{
		get
		{
			return string.Join(", ", this.speeds.Select(OptionNames.GetName));
		}
	}

	/// <inheritdoc/>
	public override bool IsSet
	{
		get
		{
			return this.Value is not null;
		}
	}

	/// <inheritdoc/>
	public override string? FindProblem()
	{
		return this.Speed is not decimal speed || this.speeds.Any(range => range.Contains((double)speed))
			? null
			: DialogStrings.FormatProblemSpeed(this.Title, this.SpeedsText);
	}
}
