namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// A label or receipt printer's settings, shown only when the app asks.
/// </summary>
internal sealed class LabelOptions
{
	/// <summary>
	/// Initialises a new instance of the <see cref="LabelOptions"/> class.
	/// </summary>
	/// <param name="setup">What the form is made from.</param>
	/// <param name="builder">Makes each setting.</param>
	public LabelOptions(PrintFormSetup setup, FormBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(setup);
		ArgumentNullException.ThrowIfNull(builder);

		PrinterCapabilities printer = setup.Capabilities;
		ListValues<MediaTracking> trackings = new ListValues<MediaTracking>(printer.MediaTrackings, OptionNames.GetName);
		(int Min, int Max) darknesses = (PrintOptions.MinimumDarkness, PrintOptions.MaximumDarkness);

		this.Darkness = builder.MakeNumber(PrintOptionKinds.Darkness, printer.DarknessLevels is > 0, darknesses, setup.Start.Darkness);
		this.Speed = builder.MakeSpeed();
		this.Tracking = builder.MakeList(PrintOptionKinds.MediaTracking, trackings, ValueDefaults.NullIfDefault(setup.Start.MediaTracking));
	}

	/// <summary>Gets how dark it prints.</summary>
	public NumberOption Darkness { get; }

	/// <summary>Gets how fast it prints.</summary>
	public SpeedOption Speed { get; }

	/// <summary>Gets how it finds each label.</summary>
	public ListOption Tracking { get; }

	/// <summary>Gets all of them, in the order they are shown.</summary>
	public IReadOnlyList<FormOption> All
	{
		get
		{
			return [this.Darkness, this.Speed, this.Tracking];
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
			Darkness = this.Darkness.Whole,
			PrintSpeed = this.Speed.Value,
			MediaTracking = ValueDefaults.GetValueOr(this.Tracking.Value, MediaTracking.PrinterDefault)
		};
	}
}
