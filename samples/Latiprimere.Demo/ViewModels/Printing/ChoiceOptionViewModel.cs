using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// One option chosen from a list, such as the colour mode: the printer's default first, then what the printer lists,
/// or, when it lists nothing, every value Latiprimere knows, marked as not listed.
/// </summary>
internal sealed partial class ChoiceOptionViewModel : ObservableObject
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ChoiceOptionViewModel"/> class.
	/// </summary>
	/// <param name="title">The option's name.</param>
	/// <param name="choices">The choices after the printer's default.</param>
	/// <param name="isApplied">Whether the print system applies the option.</param>
	/// <param name="defaultLabel">The words for leaving the option alone, or null for "Printer default".</param>
	public ChoiceOptionViewModel(string title, IEnumerable<OptionChoice> choices, bool isApplied, string? defaultLabel = null)
	{
		ArgumentNullException.ThrowIfNull(choices);

		this.Title = title;
		this.Choices = [new OptionChoice(defaultLabel ?? DemoStrings.PrinterDefault, null), .. choices];
		this.IsApplied = isApplied;
		this.Selected = this.Choices[0];
	}

	/// <summary>Gets the option's name.</summary>
	public string Title { get; }

	/// <summary>Gets the choices, the printer's default first.</summary>
	public IReadOnlyList<OptionChoice> Choices { get; }

	/// <summary>Gets a value indicating whether the print system applies the option; one it doesn't is disabled.</summary>
	public bool IsApplied { get; }

	/// <summary>Gets why the option is disabled, or null when it isn't.</summary>
	public string? NotAppliedText
	{
		get
		{
			return this.IsApplied ? null : DemoStrings.OptionNotApplied;
		}
	}

	/// <summary>Gets or sets the choice made.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(Value))]
	public partial OptionChoice Selected { get; set; }

	/// <summary>Gets the value chosen, or null for the printer's default, which is always the value while the option isn't applied.</summary>
	public object? Value
	{
		get
		{
			return this.IsApplied ? this.Selected.Value : null;
		}
	}

	/// <summary>
	/// Makes the choices for a list: the printer's own, or, when it lists none, every value given, each marked as not
	/// listed by the printer.
	/// </summary>
	/// <typeparam name="T">The kind of value.</typeparam>
	/// <param name="listed">What the printer lists.</param>
	/// <param name="known">Every value Latiprimere knows, offered when the printer lists none.</param>
	/// <param name="name">Names a value.</param>
	/// <returns>The choices.</returns>
	public static IEnumerable<OptionChoice> ListedOrKnown<T>(IReadOnlyList<T> listed, IEnumerable<T> known, Func<T, string> name)
	{
		ArgumentNullException.ThrowIfNull(listed);
		ArgumentNullException.ThrowIfNull(known);
		ArgumentNullException.ThrowIfNull(name);

		return listed.Count > 0
			? listed.Select(value => new OptionChoice(name(value), value))
			: known.Select(value => new OptionChoice(DemoStrings.FormatNotListed(name(value)), value));
	}
}
