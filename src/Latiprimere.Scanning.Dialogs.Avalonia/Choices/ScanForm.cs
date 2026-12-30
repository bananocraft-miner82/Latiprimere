using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Scanning.Dialogs.Avalonia.Resources;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Choices;

/// <summary>
/// The settings of one scanner, each offered only where it gives a choice, and the <see cref="ScanOptions"/> they make
/// (ADR 0099, D3).
/// </summary>
/// <remarks>
/// What the user wants is kept apart from what the scanner can do, so a resolution the feeder hasn't got comes back with
/// the glass, and goes along to another scanner.
/// </remarks>
internal sealed class ScanForm : ObservableObject
{
	/// <summary>What the scanner does from the glass as JPEG, or <see langword="null"/>.</summary>
	private readonly ScanSourceCapabilities? glass;

	/// <summary>What it does from the feeder, one side of each sheet, or <see langword="null"/>.</summary>
	private readonly ScanSourceCapabilities? feeder;

	/// <summary>What it does from the feeder, both sides, or <see langword="null"/>.</summary>
	private readonly ScanSourceCapabilities? feederDuplex;

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanForm"/> class.
	/// </summary>
	/// <param name="capabilities">What the scanner can do.</param>
	/// <param name="start">What to start from. No <see cref="ScanOptions.MediaSize"/> means everything the scanner
	/// sees.</param>
	public ScanForm(ScannerCapabilities capabilities, ScanOptions start)
	{
		ArgumentNullException.ThrowIfNull(capabilities);
		ArgumentNullException.ThrowIfNull(start);

		this.glass = ScanForm.TakeIfJpeg(capabilities.Flatbed);
		this.feeder = ScanForm.TakeIfJpeg(capabilities.Feeder);
		this.feederDuplex = this.feeder is null ? null : ScanForm.TakeIfJpeg(capabilities.FeederDuplex);
		this.Wanted = start;
		this.ShowSources();
		this.ShowRest();

		this.Source.Chosen += (_, _) => this.Want(this.Wanted with { Source = ScanForm.Read(this.Source, ScanSource.Automatic) });
		this.Color.Chosen += (_, _) => this.Want(this.Wanted with { ColorMode = ScanForm.Read(this.Color, ScanColorMode.Automatic) });
		this.Resolution.Chosen += (_, _) => this.Want(this.Wanted with { Resolution = this.Resolution.Selected?.Value as int? });
		this.Paper.Chosen += (_, _) => this.Want(this.Wanted with { MediaSize = this.Paper.Selected?.Value as MediaSize });
	}

	/// <summary>Gets what the user wants, whatever this scanner can do.</summary>
	public ScanOptions Wanted { get; private set; }

	/// <summary>Gets where to scan from.</summary>
	public ScanSetting Source { get; } = new ScanSetting();

	/// <summary>Gets the colours.</summary>
	public ScanSetting Color { get; } = new ScanSetting();

	/// <summary>Gets the resolution.</summary>
	public ScanSetting Resolution { get; } = new ScanSetting();

	/// <summary>Gets the size of the paper.</summary>
	public ScanSetting Paper { get; } = new ScanSetting();

	/// <summary>Gets a value indicating whether the scanner makes JPEGs from anywhere, without which nothing here
	/// works.</summary>
	public bool CanScan
	{
		get
		{
			return this.glass is not null || this.feeder is not null;
		}
	}

	/// <summary>Gets a value indicating whether both sides can be asked for: from any feeder, and never from the
	/// glass.</summary>
	public bool IsDuplexOffered
	{
		get
		{
			return this.feeder is not null && this.ChosenSource != ScanSource.Flatbed;
		}
	}

	/// <summary>Gets or sets a value indicating whether to scan both sides of each sheet.</summary>
	public bool IsDuplex
	{
		get
		{
			return this.IsDuplexOffered && this.Wanted.Duplex;
		}

		set
		{
			if (this.IsDuplexOffered && value != this.Wanted.Duplex)
			{
				this.Want(this.Wanted with { Duplex = value });
			}
		}
	}

	/// <summary>Gets a value indicating whether both sides are wanted from a feeder that does one at a time, so the user
	/// has to put the stack back for the backs (ADR 0102, D1).</summary>
	public bool NeedsTwoPasses
	{
		get
		{
			return this.IsDuplex && this.feederDuplex is null;
		}
	}

	/// <summary>Gets where the scan is from.</summary>
	private ScanSource ChosenSource
	{
		get
		{
			return ScanForm.Read(this.Source, ScanSource.Automatic);
		}
	}

	/// <summary>
	/// Makes the options to scan with.
	/// </summary>
	/// <returns>The options, always as JPEG. Of two passes, they are each one's: one side, from the feeder.</returns>
	public ScanOptions Build()
	{
		return this.Wanted with
		{
			Source     = this.NeedsTwoPasses ? ScanSource.Feeder : this.ChosenSource,
			Duplex     = this.IsDuplex && !this.NeedsTwoPasses,
			ColorMode  = this.ReadColor(),
			Resolution = this.ReadResolution(),
			MediaSize  = this.Paper.Selected?.Value as MediaSize,
			Format     = ScanFormat.Jpeg
		};
	}

	/// <summary>
	/// Takes what the scanner does from one place, if that is anything to do with JPEG.
	/// </summary>
	/// <param name="offered">What it does from there, or <see langword="null"/>.</param>
	/// <returns>The same, or <see langword="null"/>. A scanner that doesn't say its formats is asked and left to
	/// answer.</returns>
	private static ScanSourceCapabilities? TakeIfJpeg(ScanSourceCapabilities? offered)
	{
		return offered is null || (offered.Formats.Count > 0 && !offered.Formats.Contains(ScanFormat.Jpeg)) ? null : offered;
	}

	/// <summary>
	/// Reads the choice of a setting that is an enum.
	/// </summary>
	/// <typeparam name="T">The enum.</typeparam>
	/// <param name="setting">The setting.</param>
	/// <param name="fallback">What to give without a choice.</param>
	/// <returns>The value.</returns>
	private static T Read<T>(ScanSetting setting, T fallback)
		where T : struct, Enum
	{
		return setting.Selected?.Value is T value ? value : fallback;
	}

	/// <summary>
	/// Names a colour mode.
	/// </summary>
	/// <param name="mode">The mode.</param>
	/// <returns>Its name, or <see langword="null"/> for one from a later version, which isn't offered.</returns>
	private static string? NameColor(ScanColorMode mode)
	{
		return mode switch
		{
			ScanColorMode.Color => ScanDialogStrings.ColorColor,
			ScanColorMode.Grayscale => ScanDialogStrings.ColorGrayscale,
			ScanColorMode.BlackAndWhite => ScanDialogStrings.ColorBlackAndWhite,
			_ => null
		};
	}

	/// <summary>
	/// Takes what the user wants now, and shows what the scanner has then.
	/// </summary>
	/// <param name="wanted">What they want.</param>
	private void Want(ScanOptions wanted)
	{
		this.Wanted = wanted;
		this.ShowRest();
	}

	/// <summary>
	/// Shows where there is to scan from.
	/// </summary>
	private void ShowSources()
	{
		List<Choice> choices = [];

		if (this.glass is not null && this.feeder is not null)
		{
			choices.Add(new Choice(ScanDialogStrings.SourceAutomatic, ScanSource.Automatic));
		}

		if (this.glass is not null)
		{
			choices.Add(new Choice(ScanDialogStrings.SourceGlass, ScanSource.Flatbed));
		}

		if (this.feeder is not null)
		{
			choices.Add(new Choice(ScanDialogStrings.SourceFeeder, ScanSource.Feeder));
		}

		this.Source.Show(choices, choices.FirstOrDefault(choice => this.Wanted.Source.Equals(choice.Value)) ?? choices.FirstOrDefault());
	}

	/// <summary>
	/// Shows the settings that depend on where the scan is from, and whether it is of both sides.
	/// </summary>
	private void ShowRest()
	{
		this.OnPropertyChanged(nameof(this.IsDuplexOffered));
		this.OnPropertyChanged(nameof(this.IsDuplex));
		this.OnPropertyChanged(nameof(this.NeedsTwoPasses));

		IReadOnlyList<ScanSourceCapabilities> places = this.ListPlaces();
		this.ShowColors(places);
		this.ShowResolutions(places);
		this.ShowPapers(places);
	}

	/// <summary>
	/// Lists where the scan may turn out to be from, as only the scanner knows whether there is paper in its feeder.
	/// </summary>
	/// <returns>What the scanner does from each: a setting has to suit them all.</returns>
	private IReadOnlyList<ScanSourceCapabilities> ListPlaces()
	{
		ScanSourceCapabilities? fed = this.IsDuplex ? this.feederDuplex ?? this.feeder : this.feeder;

		// Both sides are always from the feeder
		ScanSourceCapabilities?[] places = this.ChosenSource switch
		{
			ScanSource.Flatbed => [this.glass],
			ScanSource.Automatic when !this.IsDuplex => [this.glass, fed],
			_ => [fed]
		};

		return [.. places.OfType<ScanSourceCapabilities>()];
	}

	/// <summary>
	/// Lists what every place has of something.
	/// </summary>
	/// <typeparam name="T">What kind of thing.</typeparam>
	/// <param name="places">The places.</param>
	/// <param name="read">Gives what one lists.</param>
	/// <returns>What they share, or <see langword="null"/> if none says what it has.</returns>
	private static IReadOnlyList<T>? FindShared<T>
	(
		IReadOnlyList<ScanSourceCapabilities>          places,
		Func<ScanSourceCapabilities, IReadOnlyList<T>> read
	)
	{
		IReadOnlyList<T>[] lists = [.. places.Select(read).Where(list => list.Count > 0)];

		return lists.Length == 0 ? null : [.. lists.Aggregate<IEnumerable<T>>((shared, list) => shared.Intersect(list))];
	}

	/// <summary>
	/// Shows the colours, the most colourful first, and chooses the one wanted, or that first.
	/// </summary>
	/// <param name="places">Where the scan may be from.</param>
	private void ShowColors(IReadOnlyList<ScanSourceCapabilities> places)
	{
		ScanColorMode[] order = [ScanColorMode.Color, ScanColorMode.Grayscale, ScanColorMode.BlackAndWhite];
		IReadOnlyList<ScanColorMode> shared = ScanForm.FindShared(places, place => place.ColorModes) ?? [];
		List<Choice> choices = [];

		foreach (ScanColorMode mode in order.Where(shared.Contains))
		{
			if (ScanForm.NameColor(mode) is string name)
			{
				choices.Add(new Choice(name, mode));
			}
		}

		this.Color.Show(choices, choices.FirstOrDefault(choice => this.Wanted.ColorMode.Equals(choice.Value)) ?? choices.FirstOrDefault());
	}

	/// <summary>
	/// Shows the resolutions, and chooses the one nearest that wanted, the higher of two as near.
	/// </summary>
	/// <param name="places">Where the scan may be from.</param>
	private void ShowResolutions(IReadOnlyList<ScanSourceCapabilities> places)
	{
		int wanted = this.Wanted.Resolution ?? ScanOptions.PreferredResolution;
		int[] shared = [.. (ScanForm.FindShared(places, place => place.Resolutions) ?? []).Distinct().Order()];
		Choice[] choices = [.. shared.Select(dpi => new Choice(ScanDialogStrings.FormatResolutionDpi(dpi.ToString(CultureInfo.CurrentCulture)), dpi))];
		int nearest = shared.OrderBy(dpi => Math.Abs((long)dpi - wanted)).ThenByDescending(dpi => dpi).FirstOrDefault();

		this.Resolution.Show(choices, choices.FirstOrDefault(choice => nearest.Equals(choice.Value)));
	}

	/// <summary>
	/// Shows the paper sizes that fit, then everything the scanner sees; and chooses the one wanted, or the usual one.
	/// </summary>
	/// <param name="places">Where the scan may be from.</param>
	private void ShowPapers(IReadOnlyList<ScanSourceCapabilities> places)
	{
		IEnumerable<MediaSize> sizes = this.Wanted.MediaSize is MediaSize wanted ? CommonPapers.Sizes.Append(wanted) : CommonPapers.Sizes;

		List<Choice> choices =
		[
			.. sizes
				.DistinctBy(size => size.Name, StringComparer.Ordinal)
				.Where(size => places.All(place => place.Fits(size)))
				.Select(size => new Choice(size.DisplayName, size))
		];

		Choice all = new Choice(this.NameAllPaper(), null);
		choices.Add(all);

		// Rather than everything, as some feeders then make every page as long as they can
		Choice? selected = this.Wanted.MediaSize is null
			? all
			: ScanForm.FindPaper(choices, this.Wanted.MediaSize) ?? ScanForm.FindPaper(choices, UsualPaper.GetForThisComputer());

		this.Paper.Show(choices, selected ?? all);
	}

	/// <summary>
	/// Finds a paper size among the choices.
	/// </summary>
	/// <param name="choices">The choices.</param>
	/// <param name="size">The size.</param>
	/// <returns>Its choice, or <see langword="null"/>.</returns>
	private static Choice? FindPaper(IEnumerable<Choice> choices, MediaSize size)
	{
		return choices.FirstOrDefault(choice => choice.Value is MediaSize listed && listed.Name == size.Name);
	}

	/// <summary>
	/// Names scanning everything there is.
	/// </summary>
	/// <returns>The name, which says what that is from where the scan is from.</returns>
	private string NameAllPaper()
	{
		if (this.ChosenSource == ScanSource.Flatbed)
		{
			return ScanDialogStrings.PaperAllGlass;
		}

		return this.ChosenSource == ScanSource.Feeder || this.IsDuplex ? ScanDialogStrings.PaperAllFeeder : ScanDialogStrings.PaperAll;
	}

	/// <summary>
	/// Reads the colours to scan in.
	/// </summary>
	/// <returns>Those chosen; those wanted, where the scanner doesn't say what it has; or automatic, where the glass and
	/// the feeder have none in common.</returns>
	private ScanColorMode ReadColor()
	{
		return this.Color.Selected?.Value is ScanColorMode chosen
			? chosen
			: ScanForm.FindShared(this.ListPlaces(), place => place.ColorModes) is null ? this.Wanted.ColorMode : ScanColorMode.Automatic;
	}

	/// <summary>
	/// Reads the resolution to scan at.
	/// </summary>
	/// <returns>As <see cref="ReadColor"/> does the colours, with <see langword="null"/> for automatic.</returns>
	private int? ReadResolution()
	{
		return this.Resolution.Selected?.Value is int chosen
			? chosen
			: ScanForm.FindShared(this.ListPlaces(), place => place.Resolutions) is null ? this.Wanted.Resolution : null;
	}
}
