namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// The office settings, shown only when the app asks: a PIN, who is charged, banner pages, holding the job and its
/// priority.
/// </summary>
internal sealed class OfficeOptions
{
	/// <summary>
	/// Initialises a new instance of the <see cref="OfficeOptions"/> class.
	/// </summary>
	/// <param name="setup">What the form is made from.</param>
	/// <param name="builder">Makes each setting.</param>
	public OfficeOptions(PrintFormSetup setup, FormBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(setup);
		ArgumentNullException.ThrowIfNull(builder);

		PrinterCapabilities printer = setup.Capabilities;
		PrintOptions start = setup.Start;

		// A printer that doesn't say how long a PIN can be takes none, or doesn't say: an app's PIN is then kept, so the
		// job is refused rather than printed for anyone to collect
		bool? takesPin = printer.MaxReleasePinLength is int length ? length > 0 : null;
		int textLimit = PrintOptions.MaximumJobTextLength;
		int longestPin = printer.MaxReleasePinLength is > 0 and int longest ? longest : textLimit;
		ListValues<BannerPages> banners = new ListValues<BannerPages>(printer.BannerPages, OptionNames.GetName);
		ListValues<ContentOptimization> contents = new ListValues<ContentOptimization>(printer.ContentOptimizations, OptionNames.GetName);
		(int Min, int Max) priorities = (PrintOptions.MinimumPriority, PrintOptions.MaximumPriority);

		this.Pin = builder.MakeText(PrintOptionKinds.ReleasePin, takesPin, longestPin, start.ReleasePin);
		this.Account = builder.MakeText(PrintOptionKinds.AccountId, printer.SupportsAccountId, textLimit, start.AccountId);
		this.Person = builder.MakeText(PrintOptionKinds.AccountingUserId, printer.SupportsAccountingUserId, textLimit, start.AccountingUserId);
		this.Banners = builder.MakeList(PrintOptionKinds.BannerPages, banners, ValueDefaults.NullIfDefault(start.BannerPages));
		this.Content = builder.MakeList(PrintOptionKinds.OptimizeFor, contents, ValueDefaults.NullIfDefault(start.OptimizeFor));
		this.Hold = builder.MakeFlag(PrintOptionKinds.Hold, printer.SupportsHoldingJobs, start.Hold);
		this.Priority = builder.MakeNumber(PrintOptionKinds.Priority, printer.SupportsJobPriority, priorities, start.Priority);
	}

	/// <summary>Gets the PIN typed at the printer.</summary>
	public TextOption Pin { get; }

	/// <summary>Gets the account charged.</summary>
	public TextOption Account { get; }

	/// <summary>Gets the person charged.</summary>
	public TextOption Person { get; }

	/// <summary>Gets the banner pages.</summary>
	public ListOption Banners { get; }

	/// <summary>Gets what the pages hold, for the printer to render them to suit.</summary>
	public ListOption Content { get; }

	/// <summary>Gets whether the job is held until it's released.</summary>
	public FlagOption Hold { get; }

	/// <summary>Gets the job's priority.</summary>
	public NumberOption Priority { get; }

	/// <summary>Gets all of them, in the order they are shown.</summary>
	public IReadOnlyList<FormOption> All
	{
		get
		{
			return [this.Pin, this.Account, this.Person, this.Banners, this.Content, this.Hold, this.Priority];
		}
	}

	/// <summary>
	/// Puts the choices into a job's options.
	/// </summary>
	/// <param name="options">The options so far.</param>
	/// <returns>The options with these.</returns>
	public PrintOptions AddTo(PrintOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		return options with
		{
			ReleasePin = this.Pin.Value,
			AccountId = this.Account.Value,
			AccountingUserId = this.Person.Value,
			BannerPages = ValueDefaults.GetValueOr(this.Banners.Value, BannerPages.PrinterDefault),
			OptimizeFor = ValueDefaults.GetValueOr(this.Content.Value, ContentOptimization.PrinterDefault),
			Hold = this.Hold.IsSet,
			Priority = this.Priority.Whole
		};
	}
}
