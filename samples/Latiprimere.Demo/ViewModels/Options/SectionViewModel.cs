using CommunityToolkit.Mvvm.Input;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// A section of the Settings page: one print system's options, or the demo's own, which can be put back to their
/// defaults.
/// </summary>
internal abstract partial class SectionViewModel : EditableViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="SectionViewModel"/> class.
	/// </summary>
	/// <param name="title">The section's heading.</param>
	/// <param name="field">The field for what the print system's registration refused as a whole, or null.</param>
	/// <param name="edited">Tells the page it was edited.</param>
	protected SectionViewModel(string title, string? field, Action edited)
		: base(edited)
	{
		this.Title = title;
		this.Field = field;
	}

	/// <summary>Gets the section's heading.</summary>
	public string Title { get; }

	/// <summary>Gets the field for what the print system's registration refused as a whole, or null.</summary>
	public string? Field { get; }

	/// <summary>
	/// Shows what the library refused beside each field.
	/// </summary>
	/// <param name="errors">What was refused, by field.</param>
	/// <param name="shown">Where to note the fields shown.</param>
	public virtual void ShowErrors(IReadOnlyDictionary<string, string> errors, ISet<string> shown)
	{
		ArgumentNullException.ThrowIfNull(errors);
		ArgumentNullException.ThrowIfNull(shown);

		if (this.Field != null)
		{
			this.Error = errors.GetValueOrDefault(this.Field);
			shown.Add(this.Field);
		}
	}

	/// <summary>
	/// Shows the section's defaults, as a new options object has them.
	/// </summary>
	protected abstract void LoadDefaults();

	/// <summary>
	/// Shows what the library refused of one field beside it.
	/// </summary>
	/// <param name="errors">What was refused, by field.</param>
	/// <param name="shown">Where to note the field shown.</param>
	/// <param name="setting">The field.</param>
	protected static void Show(IReadOnlyDictionary<string, string> errors, ISet<string> shown, TextSettingViewModel setting)
	{
		ArgumentNullException.ThrowIfNull(errors);
		ArgumentNullException.ThrowIfNull(shown);
		ArgumentNullException.ThrowIfNull(setting);

		setting.Error = errors.GetValueOrDefault(setting.Field);
		shown.Add(setting.Field);
	}

	/// <summary>
	/// Shows what the library refused of one field beside it.
	/// </summary>
	/// <param name="errors">What was refused, by field.</param>
	/// <param name="shown">Where to note the field shown.</param>
	/// <param name="setting">The field.</param>
	protected static void Show(IReadOnlyDictionary<string, string> errors, ISet<string> shown, NumberSettingViewModel setting)
	{
		ArgumentNullException.ThrowIfNull(errors);
		ArgumentNullException.ThrowIfNull(shown);
		ArgumentNullException.ThrowIfNull(setting);

		setting.Error = errors.GetValueOrDefault(setting.Field);
		shown.Add(setting.Field);
	}

	/// <summary>
	/// Reads a list of single values, trimmed.
	/// </summary>
	/// <param name="list">The list.</param>
	/// <returns>Its values.</returns>
	protected static IReadOnlyList<string> ReadValues(RowListViewModel list)
	{
		ArgumentNullException.ThrowIfNull(list);

		return [.. list.Rows.Select(row => row.First.Trim())];
	}

	/// <summary>
	/// Puts the section back to its defaults, as a new options object has them; nothing is saved until applied.
	/// </summary>
	[RelayCommand]
	private void RestoreDefaults()
	{
		this.LoadDefaults();
	}
}
