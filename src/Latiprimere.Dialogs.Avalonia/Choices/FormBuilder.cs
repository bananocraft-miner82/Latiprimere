namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// Decides what becomes of each setting on one printer, and gives it its choices and starting value (ADR 0096, D5).
/// </summary>
/// <remarks>
/// A setting the app doesn't want offered keeps the app's value, whatever the printer. One the printer hasn't got is
/// left out, and a starting value it can't take goes to <see cref="Unavailable"/>. One the printer doesn't mention is
/// left out too, unless the app set it: then it is offered, so the user sees it and can take it off.
/// </remarks>
internal sealed class FormBuilder
{
	/// <summary>What the form is made from.</summary>
	private readonly PrintFormSetup setup;

	/// <summary>
	/// Initialises a new instance of the <see cref="FormBuilder"/> class.
	/// </summary>
	/// <param name="setup">What the form is made from.</param>
	public FormBuilder(PrintFormSetup setup)
	{
		ArgumentNullException.ThrowIfNull(setup);

		this.setup = setup;
	}

	/// <summary>Gets the settings whose starting value this printer can't take, so far.</summary>
	public PrintOptionKinds Unavailable { get; private set; } = PrintOptionKinds.None;

	/// <summary>
	/// Decides what becomes of a setting.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <param name="isSet">Whether the app gave it a value.</param>
	/// <param name="isSupported">Whether the printer has it, or <see langword="null"/> if it doesn't say.</param>
	/// <returns>What becomes of it.</returns>
	public OptionPlacement Place(PrintOptionKinds kind, bool isSet, bool? isSupported)
	{
		// The app's own business: kept, and never dropped without the app hearing of it
		if (!this.setup.IsAskedFor(kind))
		{
			return OptionPlacement.Fixed;
		}

		if (isSupported == false || !this.setup.IsPossible(kind))
		{
			this.Unavailable |= isSet ? kind : PrintOptionKinds.None;

			return OptionPlacement.LeftOut;
		}

		// It makes no difference to this document, so it isn't shown
		if (!this.setup.IsRelevant(kind))
		{
			return OptionPlacement.Fixed;
		}

		return isSupported == true || isSet ? OptionPlacement.Offered : OptionPlacement.LeftOut;
	}

	/// <summary>
	/// Makes a setting that is on or off.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <param name="isSupported">Whether the printer has it, or <see langword="null"/> if it doesn't say.</param>
	/// <param name="isTicked">Whether the app set it.</param>
	/// <returns>The setting.</returns>
	public FlagOption MakeFlag(PrintOptionKinds kind, bool? isSupported, bool isTicked)
	{
		OptionPlacement placement = this.Place(kind, isTicked, isSupported);

		return new FlagOption(kind, placement, isTicked && placement != OptionPlacement.LeftOut);
	}

	/// <summary>
	/// Makes a setting that is typed.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <param name="isSupported">Whether the printer has it, or <see langword="null"/> if it doesn't say.</param>
	/// <param name="maxLength">The longest it can be, in bytes of UTF-8.</param>
	/// <param name="text">The app's text, or <see langword="null"/>.</param>
	/// <returns>The setting.</returns>
	public TextOption MakeText(PrintOptionKinds kind, bool? isSupported, int maxLength, string? text)
	{
		OptionPlacement placement = this.Place(kind, text is not null, isSupported);

		return new TextOption(kind, placement, maxLength, placement == OptionPlacement.LeftOut ? null : text);
	}

	/// <summary>
	/// Makes a setting that is a whole number.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <param name="isSupported">Whether the printer has it, or <see langword="null"/> if it doesn't say.</param>
	/// <param name="limits">The smallest and largest number.</param>
	/// <param name="number">The app's number, or <see langword="null"/>.</param>
	/// <param name="unset">The number that is the same as not setting it, if there is one.</param>
	/// <returns>The setting.</returns>
	public NumberOption MakeNumber(PrintOptionKinds kind, bool? isSupported, (int Min, int Max) limits, int? number, int? unset = null)
	{
		bool isSet = number is not null && number != unset;
		OptionPlacement placement = this.Place(kind, isSet, isSupported);

		// More copies than the printer takes, for one. What the app insists on goes as it is
		if (placement == OptionPlacement.Offered && isSet && (number < limits.Min || number > limits.Max))
		{
			this.Unavailable |= kind;
			number = null;
		}

		(int Min, int Max) allowed = placement == OptionPlacement.Fixed ? (int.MinValue, int.MaxValue) : limits;

		return new NumberOption(kind, placement, allowed, placement == OptionPlacement.LeftOut ? null : number, unset);
	}

	/// <summary>
	/// Makes a label printer's speed.
	/// </summary>
	/// <returns>The setting.</returns>
	public SpeedOption MakeSpeed()
	{
		IReadOnlyList<PrintSpeedRange> speeds = this.setup.Capabilities.PrintSpeeds;
		double? speed = this.setup.Start.PrintSpeed;
		OptionPlacement placement = this.Place(PrintOptionKinds.PrintSpeed, speed is not null, speeds.Count > 0);

		if (placement == OptionPlacement.Offered && speed is double given && !speeds.Any(range => range.Contains(given)))
		{
			this.Unavailable |= PrintOptionKinds.PrintSpeed;
			speed = null;
		}

		return new SpeedOption(placement, speeds, placement == OptionPlacement.LeftOut ? null : speed);
	}

	/// <summary>
	/// Makes the pages to print.
	/// </summary>
	/// <returns>The setting.</returns>
	public PagesOption MakePages()
	{
		IReadOnlyList<PageRange> ranges = this.setup.Start.PageRanges;
		string? mistyped = this.setup.MistypedPages;
		OptionPlacement placement = this.Place(PrintOptionKinds.PageRanges, ranges.Count > 0 || mistyped is not null, true);
		PagesOption pages = new PagesOption(placement, placement == OptionPlacement.LeftOut ? [] : ranges);

		if (placement == OptionPlacement.Offered && mistyped is not null)
		{
			pages.Text = mistyped;
		}

		return pages;
	}

	/// <summary>
	/// Makes a setting chosen from a list.
	/// </summary>
	/// <typeparam name="T">The kind of value.</typeparam>
	/// <param name="kind">The setting.</param>
	/// <param name="values">What the printer lists, and what names it.</param>
	/// <param name="start">The app's value, or <see langword="null"/>.</param>
	/// <returns>The setting.</returns>
	public ListOption MakeList<T>(PrintOptionKinds kind, ListValues<T> values, object? start)
		where T : notnull
	{
		ArgumentNullException.ThrowIfNull(values);

		bool isListed = values.Listed.Count > 0;
		OptionPlacement placement = this.Place(kind, start is not null, isListed || values.Usual.Count > 0 ? true : null);
		List<Choice> choices = [new Choice(values.GetDefaultLabel(), null)];

		if (placement == OptionPlacement.LeftOut)
		{
			return new ListOption(kind, placement, choices, choices[0]);
		}

		if (placement == OptionPlacement.Offered)
		{
			choices.AddRange((isListed ? values.Listed : values.Usual).DistinctBy(values.GetKey).Select(values.MakeChoice));
		}

		Choice selected = choices[0];

		if (start is T value)
		{
			Choice? match = choices.FirstOrDefault(choice => choice.Value is T offered && values.IsSame(offered, value));

			if (match is null && isListed && placement == OptionPlacement.Offered)
			{
				// The printer lists what it takes, and this isn't there
				this.Unavailable |= kind;
			}
			else if (match is null)
			{
				match = values.MakeChoice(value);
				choices.Add(match);
			}

			selected = match ?? selected;
		}

		// One value, the same as the default or as nothing else, is no choice at all
		if (placement == OptionPlacement.Offered && isListed && !values.IsWorthChoosing(choices))
		{
			placement = OptionPlacement.LeftOut;
		}

		return new ListOption(kind, placement, choices, selected);
	}

	/// <summary>
	/// Makes the paper size.
	/// </summary>
	/// <returns>The setting.</returns>
	public PaperOption MakePaper()
	{
		OptionPlacement placement = this.Place(PrintOptionKinds.MediaSize, this.setup.Start.MediaSize is not null, true);
		(PaperOption paper, bool isAvailable) = PaperChoices.Make(this.setup, placement);
		this.Unavailable |= isAvailable ? PrintOptionKinds.None : PrintOptionKinds.MediaSize;

		return paper;
	}

	/// <summary>
	/// Makes the finishings, which can be ticked together.
	/// </summary>
	/// <returns>The setting.</returns>
	public TicksOption MakeFinishings()
	{
		IReadOnlyList<Finishing> listed = this.setup.Capabilities.Finishings;
		IReadOnlyList<Finishing> start = this.setup.Start.Finishings;
		OptionPlacement placement = this.Place(PrintOptionKinds.Finishings, start.Count > 0, listed.Count > 0 ? true : null);

		if (placement == OptionPlacement.LeftOut)
		{
			return new TicksOption(PrintOptionKinds.Finishings, placement, []);
		}

		bool isFromPrinter = placement == OptionPlacement.Offered && listed.Count > 0;
		IEnumerable<Finishing> offered = isFromPrinter ? listed.Distinct() : start;

		if (isFromPrinter && start.Except(listed).Any())
		{
			this.Unavailable |= PrintOptionKinds.Finishings;
		}

		return new TicksOption
		(
			PrintOptionKinds.Finishings,
			placement,
			[.. offered.Select(finishing => new TickChoice(OptionNames.GetName(finishing), finishing, start.Contains(finishing)))]
		);
	}

	/// <summary>
	/// Makes the printer's own settings. The app's values for settings the printer doesn't list are kept, as they may be
	/// for another print system, or a driver's saved settings.
	/// </summary>
	/// <returns>The setting.</returns>
	public VendorSettingsOption MakeVendorSettings()
	{
		IReadOnlyDictionary<string, string> start = this.setup.Start.VendorOptions;
		IReadOnlyList<VendorOption> listed = this.setup.Capabilities.VendorOptions;
		OptionPlacement placement = this.Place(PrintOptionKinds.VendorOptions, start.Count > 0, listed.Count > 0 ? true : null);

		if (placement == OptionPlacement.LeftOut)
		{
			return new VendorSettingsOption(placement, [], PrintOptions.Default.VendorOptions);
		}

		if (placement == OptionPlacement.Fixed || listed.Count == 0)
		{
			return new VendorSettingsOption(OptionPlacement.Fixed, [], start);
		}

		List<VendorSetting> settings = [];

		foreach (VendorOption option in listed.DistinctBy(option => option.Key, StringComparer.Ordinal))
		{
			string? value = start.GetValueOrDefault(option.Key);

			if (value is not null && !VendorSetting.Takes(option, value))
			{
				this.Unavailable |= PrintOptionKinds.VendorOptions;
				value = null;
			}

			settings.Add(new VendorSetting(option, value));
		}

		HashSet<string> keys = [.. settings.Select(setting => setting.Option.Key)];
		Dictionary<string, string> kept = start.Where(pair => !keys.Contains(pair.Key)).ToDictionary(StringComparer.Ordinal);

		return new VendorSettingsOption(placement, settings, kept);
	}
}
