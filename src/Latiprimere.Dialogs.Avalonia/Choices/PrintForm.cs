using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// What the dialog offers for one printer, and the <see cref="PrintOptions"/> the choices make (ADR 0096, D5). Choosing
/// another printer makes another form.
/// </summary>
/// <remarks>It uses no UI framework's types, so a dialog for another one can share it (D2).</remarks>
internal sealed partial class PrintForm : ObservableObject
{
	/// <summary>What the form is made from.</summary>
	private readonly PrintFormSetup setup;

	/// <summary>The settings whose starting value this printer can't take, borderless aside, which depends on the paper.</summary>
	private readonly PrintOptionKinds unavailableFromStart;

	/// <summary>Whether borderless is offered, on paper that can be printed to the edge.</summary>
	private readonly bool canOfferBorderless;

	/// <summary>The name of the paper <see cref="Area"/> is for, or <see langword="null"/> when that isn't known.</summary>
	private string? areaPaper;

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintForm"/> class.
	/// </summary>
	/// <param name="setup">The printer, what the app wants offered, and the values to start from.</param>
	public PrintForm(PrintFormSetup setup)
	{
		ArgumentNullException.ThrowIfNull(setup);

		this.setup = setup;
		FormBuilder builder = new FormBuilder(setup);
		this.Main = new MainOptions(setup, builder);
		this.More = new MoreOptions(setup, builder);
		this.Office = new OfficeOptions(setup, builder);
		this.Label = new LabelOptions(setup, builder);
		this.VendorSettings = builder.MakeVendorSettings();
		this.All = [.. this.Main.All, .. this.More.All, .. this.Office.All, .. this.Label.All, this.VendorSettings];

		this.MoreSections =
		[
			new FormSection(null, this.More.All),
			new FormSection(DialogStrings.SectionOffice, this.Office.All),
			new FormSection(DialogStrings.SectionLabel, this.Label.All),
			new FormSection(this.VendorSettings.Title, [this.VendorSettings])
		];

		this.unavailableFromStart = builder.Unavailable;
		this.canOfferBorderless = this.More.Borderless.IsOffered;
		this.areaPaper = this.EffectivePaper?.Name;
		this.Area = this.FindArea();
		this.ApplyRules();

		foreach (FormOption option in this.All)
		{
			option.PropertyChanged += this.Option_PropertyChanged;
		}
	}

	/// <summary>Occurs when a choice changes, so the preview follows and problems are looked for again.</summary>
	public event EventHandler? Changed;

	/// <summary>Gets the settings always in view.</summary>
	public MainOptions Main { get; }

	/// <summary>Gets the settings under More settings.</summary>
	public MoreOptions More { get; }

	/// <summary>Gets the office settings.</summary>
	public OfficeOptions Office { get; }

	/// <summary>Gets a label printer's settings.</summary>
	public LabelOptions Label { get; }

	/// <summary>Gets the printer's own settings.</summary>
	public VendorSettingsOption VendorSettings { get; }

	/// <summary>Gets every setting, shown or not, in the order they are shown.</summary>
	public IReadOnlyList<FormOption> All { get; }

	/// <summary>Gets what is under More settings, in sections.</summary>
	public IReadOnlyList<FormSection> MoreSections { get; }

	/// <summary>Gets a value indicating whether there is anything under More settings.</summary>
	public bool HasMore
	{
		get
		{
			return this.MoreSections.Any(section => section.IsShown);
		}
	}

	/// <summary>
	/// Gets or sets where on the chosen paper the printer can print, or <see langword="null"/> while that isn't known. A
	/// change of paper takes it from the printer's capabilities; a Windows printer gives it only when asked, with
	/// <see cref="IPrinter.GetPrintableAreaAsync"/>, so whoever holds the printer then sets it here.
	/// </summary>
	[ObservableProperty]
	public partial PrintableArea? Area { get; set; }

	/// <summary>Gets the paper the job goes on: the size chosen, else the printer's default, else <see langword="null"/>.</summary>
	public MediaSize? EffectivePaper
	{
		get
		{
			return this.Main.Paper.IsCustom ? this.Main.Paper.Size : this.Main.Paper.Size ?? this.setup.Capabilities.DefaultMediaSize;
		}
	}

	/// <summary>Gets the settings whose starting value this printer can't take, which are left at its default.</summary>
	public PrintOptionKinds Unavailable
	{
		get
		{
			FlagOption borderless = this.More.Borderless;
			bool isBorderlessLost = this.canOfferBorderless && borderless.IsTicked && this.Area?.CanPrintBorderless == false;

			return this.unavailableFromStart | (isBorderlessLost ? PrintOptionKinds.Borderless : PrintOptionKinds.None);
		}
	}

	/// <summary>Gets what to tell the user about <see cref="Unavailable"/>, or <see langword="null"/>.</summary>
	public string? Notice
	{
		get
		{
			PrintOptionKinds unavailable = this.Unavailable;

			return unavailable == PrintOptionKinds.None ? null : DialogStrings.FormatNoticeUnavailable(OptionNames.GetTitles(unavailable));
		}
	}

	/// <summary>Gets the settings whose typed values can't be used.</summary>
	public PrintOptionKinds Mistyped
	{
		get
		{
			return this.All
				.Where(option => option.IsOffered && option.IsEnabled && option.FindProblem() is not null)
				.Aggregate(PrintOptionKinds.None, (kinds, option) => kinds | option.Kind);
		}
	}

	/// <summary>
	/// Makes the job's options from the choices.
	/// </summary>
	/// <returns>The options, or everything that is wrong.</returns>
	public PrintFormResult Build()
	{
		List<OptionProblem> problems = this.FindProblems();

		if (problems.Count > 0)
		{
			return new PrintFormResult(null, problems);
		}

		try
		{
			return new PrintFormResult(this.MakeOptions(), []);
		}
		catch (ArgumentException exception)
		{
			// Everything typed is checked above, so this is something PrintOptions refuses that the form doesn't know of,
			// such as a key a printer lists without a known start
			return new PrintFormResult(null, [new OptionProblem(PrintOptionKinds.None, ErrorText.Describe(exception))]);
		}
	}

	/// <summary>
	/// Makes options from the choices, without those typed that can't be used.
	/// </summary>
	/// <returns>The options, or <see langword="null"/> if <see cref="PrintOptions"/> refuses them.</returns>
	public PrintOptions? ReadUsable()
	{
		try
		{
			return this.MakeOptions();
		}
		catch (ArgumentException)
		{
			// As in Build, which says what is wrong
			return null;
		}
	}

	/// <summary>
	/// Gives what the user wants after using this form: its settings in place of the earlier ones. One this printer
	/// hasn't got, that another choice rules out or that was typed wrong stays as it was, so it isn't lost by looking at
	/// another printer. The printer's own settings are left out, as they are no other printer's.
	/// </summary>
	/// <param name="wanted">What was wanted before.</param>
	/// <param name="made">What this form last made.</param>
	/// <returns>What is wanted now.</returns>
	public PrintOptions AddTo(PrintOptions wanted, PrintOptions made)
	{
		PrintOptionKinds unavailable = this.Unavailable;
		PrintOptionKinds mistyped = this.Mistyped;
		PrintOptionKinds taken = PrintOptionKinds.None;

		foreach (FormOption option in this.All.Where(option => option.IsOffered && option.IsEnabled))
		{
			// Left at the default because the printer can't take what was wanted, not because the user chose that
			bool isLost = unavailable.HasFlag(option.Kind) && !option.IsSet;
			taken |= isLost || option.Kind == PrintOptionKinds.VendorOptions ? PrintOptionKinds.None : option.Kind;
		}

		return PrintOptionCopier.Take(wanted, made, taken & ~mistyped);
	}

	/// <summary>
	/// Follows the area: borderless is offered only where the paper can be printed to the edge.
	/// </summary>
	/// <param name="value">The area.</param>
	partial void OnAreaChanged(PrintableArea? value)
	{
		this.ApplyRules();
		this.OnPropertyChanged(nameof(this.Unavailable));
		this.OnPropertyChanged(nameof(this.Notice));
		this.Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Puts the choices together.
	/// </summary>
	/// <returns>The options.</returns>
	/// <exception cref="ArgumentException"><see cref="PrintOptions"/> refuses one of them.</exception>
	private PrintOptions MakeOptions()
	{
		// The job's name is only for show, so a print system that has no use for it isn't given it, rather than refusing
		// the job. The file to print to is the app's, and stays
		PrintOptions start = this.setup.Start;
		string? jobName = this.setup.Applied.HasFlag(PrintOptionKinds.JobName) ? start.JobName : null;
		PrintOptions main = this.Main.AddTo(start with { JobName = jobName });
		PrintOptions options = this.Label.AddTo(this.Office.AddTo(this.More.AddTo(main)));

		return options with { VendorOptions = this.VendorSettings.GetValues() };
	}

	/// <summary>
	/// Finds everything that has to be put right before the job is sent.
	/// </summary>
	/// <returns>The problems, in the order the settings are shown.</returns>
	private List<OptionProblem> FindProblems()
	{
		List<OptionProblem> problems = [];

		foreach (FormOption option in this.All.Where(option => option.IsOffered && option.IsEnabled))
		{
			if (option.FindProblem() is string message)
			{
				problems.Add(new OptionProblem(option.Kind, message));
			}
		}

		if (this.FindQueueProblem() is OptionProblem queueProblem)
		{
			problems.Add(queueProblem);
		}

		return problems;
	}

	/// <summary>
	/// Finds settings a Windows queue can't have together: some it applies only by sending the job to its printer over
	/// IPP, and others only by sending it through the driver (<see cref="PrinterCapabilities.SupportsAccountId"/>).
	/// </summary>
	/// <returns>The problem, or <see langword="null"/>.</returns>
	private OptionProblem? FindQueueProblem()
	{
		if (!this.setup.IsWindowsQueue)
		{
			return null;
		}

		FormOption? overIpp = this.All.FirstOrDefault(option => (OptionGroups.OverIppOnly & option.Kind) != 0 && option.IsSet);

		bool hasDriverSettings = this.VendorSettings.GetValues().Keys
			.Any(key => key.StartsWith(PrintSystemPrefixes.Windows, StringComparison.Ordinal));

		PrintOptionKinds throughDriver = (this.More.Tray.IsSet ? PrintOptionKinds.InputTray : PrintOptionKinds.None)
										 | (hasDriverSettings ? PrintOptionKinds.VendorOptions : PrintOptionKinds.None)
										 | (this.setup.Start.OutputFile is not null ? PrintOptionKinds.OutputFile : PrintOptionKinds.None);

		return overIpp is null || throughDriver == PrintOptionKinds.None
			? null
			: new OptionProblem(overIpp.Kind, DialogStrings.FormatProblemQueueOnly(overIpp.Title, OptionNames.GetTitles(throughDriver)));
	}

	/// <summary>
	/// Keeps choices that exclude each other from both being made.
	/// </summary>
	private void ApplyRules()
	{
		// A booklet sets the sides, the pages on each sheet and the collating itself (ADR 0084)
		bool isBooklet = this.More.Booklet.IsSet;
		this.Main.Sides.IsEnabled = !isBooklet;
		this.More.PagesPerSheet.IsEnabled = !isBooklet;

		// One copy has nothing to collate
		this.Main.Collate.IsEnabled = !isBooklet && this.Main.Copies.Number > 1;

		// Borderless depends on the paper. While the printer doesn't say, it is offered only if the app or the user has
		// already asked for it, so it isn't lost while a new paper's area is read
		if (this.canOfferBorderless)
		{
			bool isOffered = this.Area?.CanPrintBorderless ?? (this.setup.Start.Borderless || this.More.Borderless.IsTicked);
			this.More.Borderless.IsOffered = isOffered;
			this.More.Borderless.IsEnabled = isOffered;
		}
	}

	/// <summary>
	/// Finds the area of the chosen paper in the printer's capabilities.
	/// </summary>
	/// <returns>The area, or <see langword="null"/> if they don't give it.</returns>
	private PrintableArea? FindArea()
	{
		return this.EffectivePaper is MediaSize paper ? this.setup.Capabilities.FindPrintableArea(paper) : null;
	}

	/// <summary>
	/// Follows a choice: what it rules out, and the area of another paper.
	/// </summary>
	/// <param name="sender">The setting.</param>
	/// <param name="e">What changed.</param>
	private void Option_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		// The rules themselves change these
		if (e.PropertyName is nameof(FormOption.IsOffered) or nameof(FormOption.IsEnabled))
		{
			this.OnPropertyChanged(nameof(this.HasMore));

			return;
		}

		string? paper = this.EffectivePaper?.Name;

		if (paper != this.areaPaper)
		{
			this.areaPaper = paper;
			this.OnPropertyChanged(nameof(this.EffectivePaper));
			this.Area = this.FindArea();
		}

		this.ApplyRules();
		this.OnPropertyChanged(nameof(this.Unavailable));
		this.OnPropertyChanged(nameof(this.Notice));
		this.Changed?.Invoke(this, EventArgs.Empty);
	}
}
