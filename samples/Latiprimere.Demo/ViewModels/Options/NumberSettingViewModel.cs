using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// A setting typed as a number: a time in seconds, a resolution, or a size in bytes. The page only reads the number;
/// its limits are the library's, which refuses what it doesn't take (ADR 0068, "DA-5 in detail").
/// </summary>
internal sealed partial class NumberSettingViewModel : EditableViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="NumberSettingViewModel"/> class.
	/// </summary>
	/// <param name="field">The field it is, as the settings' checks name it.</param>
	/// <param name="edited">Tells the page it was edited.</param>
	/// <param name="optional">Whether it may be left empty: for the library's own default, or, for a time, no limit.</param>
	public NumberSettingViewModel(string field, Action edited, bool optional = false)
		: base(edited)
	{
		this.Field = field;
		this.IsOptional = optional;
	}

	/// <summary>Gets the field it is, as the settings' checks name it.</summary>
	public string Field { get; }

	/// <summary>Gets a value indicating whether it may be left empty: for the library's own default, or, for a time, no limit.</summary>
	public bool IsOptional { get; }

	/// <summary>Gets or sets the number, or null when empty.</summary>
	[ObservableProperty]
	public partial decimal? Value { get; set; }

	/// <summary>
	/// Shows a saved time, in seconds.
	/// </summary>
	/// <param name="value">The time, or <see cref="Timeout.InfiniteTimeSpan"/> for no limit, shown empty.</param>
	public void LoadSeconds(TimeSpan value)
	{
		this.Value = this.IsOptional && value == Timeout.InfiniteTimeSpan ? null : (decimal)value.TotalSeconds;
	}

	/// <summary>
	/// Shows a saved whole number.
	/// </summary>
	/// <param name="value">The number, or null for the library's default.</param>
	public void Load(long? value)
	{
		this.Value = value;
	}

	/// <summary>
	/// Reads the number as a time in seconds.
	/// </summary>
	/// <param name="check">Where to record that it can't be read.</param>
	/// <param name="fallback">What to give when it can't.</param>
	/// <returns>The time, or <see cref="Timeout.InfiniteTimeSpan"/> for no limit when it may be left empty and is.</returns>
	public TimeSpan ReadSeconds(OptionsCheck check, TimeSpan fallback)
	{
		ArgumentNullException.ThrowIfNull(check);

		if (this.Value is not decimal value)
		{
			if (this.IsOptional)
			{
				return Timeout.InfiniteTimeSpan;
			}

			check.Fail(this.Field, DemoStrings.ValueMissing);

			return fallback;
		}

		try
		{
			return TimeSpan.FromSeconds((double)value);
		}
		catch (OverflowException)
		{
			check.Fail(this.Field, DemoStrings.ValueTooLarge);

			return fallback;
		}
	}

	/// <summary>
	/// Reads the number as a whole number within a range, or null when it may be left empty and is.
	/// </summary>
	/// <param name="check">Where to record that it can't be read.</param>
	/// <param name="maximum">The largest the setting's type holds.</param>
	/// <returns>The number, or null when empty or it can't be read.</returns>
	public long? ReadWhole(OptionsCheck check, long maximum)
	{
		ArgumentNullException.ThrowIfNull(check);

		if (this.Value is not decimal value)
		{
			if (!this.IsOptional)
			{
				check.Fail(this.Field, DemoStrings.ValueMissing);
			}

			return null;
		}

		if (decimal.Truncate(value) != value)
		{
			check.Fail(this.Field, DemoStrings.WholeNumberNeeded);

			return null;
		}

		if (value > maximum || value < -maximum)
		{
			check.Fail(this.Field, DemoStrings.ValueTooLarge);

			return null;
		}

		return (long)value;
	}
}
