namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// The printer's own settings, beyond those Latiprimere names.
/// </summary>
internal sealed class VendorSettingsOption : FormOption
{
	/// <summary>The app's values for settings the printer doesn't list, kept as they are.</summary>
	private readonly IReadOnlyDictionary<string, string> kept;

	/// <summary>
	/// Initialises a new instance of the <see cref="VendorSettingsOption"/> class.
	/// </summary>
	/// <param name="placement">What becomes of them on this printer.</param>
	/// <param name="settings">The settings the user can change.</param>
	/// <param name="kept">The app's values for the others, kept as they are.</param>
	public VendorSettingsOption(OptionPlacement placement, IReadOnlyList<VendorSetting> settings, IReadOnlyDictionary<string, string> kept)
		: base(PrintOptionKinds.VendorOptions, placement)
	{
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(kept);

		this.Settings = settings;
		this.kept = kept;

		foreach (VendorSetting setting in settings)
		{
			setting.PropertyChanged += (sender, e) => this.OnPropertyChanged(nameof(this.Settings));
		}
	}

	/// <summary>Gets the settings the user can change.</summary>
	public IReadOnlyList<VendorSetting> Settings { get; }

	/// <inheritdoc/>
	public override bool IsSet
	{
		get
		{
			return this.GetValues().Count > 0;
		}
	}

	/// <summary>
	/// Gives the values, as <see cref="PrintOptions.VendorOptions"/> takes them.
	/// </summary>
	/// <returns>The values by key; only those set.</returns>
	public IReadOnlyDictionary<string, string> GetValues()
	{
		Dictionary<string, string> values = new Dictionary<string, string>(this.kept, StringComparer.Ordinal);

		foreach (VendorSetting setting in this.Settings)
		{
			if (setting.GetValue() is string value)
			{
				values[setting.Option.Key] = value;
			}
		}

		return values;
	}

	/// <inheritdoc/>
	public override string? FindProblem()
	{
		return this.Settings.Select(setting => setting.FindProblem()).FirstOrDefault(problem => problem is not null);
	}
}
