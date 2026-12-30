namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// What a printer lists for a setting, and how its values are named and told apart.
/// </summary>
/// <typeparam name="T">The kind of value.</typeparam>
internal sealed class ListValues<T>
	where T : notnull
{
	/// <summary>Names a value.</summary>
	private readonly Func<T, string> name;

	/// <summary>
	/// Initialises a new instance of the <see cref="ListValues{T}"/> class.
	/// </summary>
	/// <param name="listed">What the printer lists; empty if it doesn't say.</param>
	/// <param name="name">Names a value.</param>
	public ListValues(IEnumerable<T> listed, Func<T, string> name)
	{
		ArgumentNullException.ThrowIfNull(listed);
		ArgumentNullException.ThrowIfNull(name);

		this.Listed = [.. listed];
		this.name = name;
	}

	/// <summary>Gets what the printer lists; empty if it doesn't say.</summary>
	public IReadOnlyList<T> Listed { get; }

	/// <summary>Gets what is offered when the printer lists nothing; empty to leave the setting out then.</summary>
	public IReadOnlyList<T> Usual { get; init; } = [];

	/// <summary>Gets the printer's default, or <see langword="null"/> if it doesn't say.</summary>
	public object? PrinterDefault { get; init; }

	/// <summary>Gets the words for leaving the setting alone, or <see langword="null"/> for "Printer's default".</summary>
	public string? DefaultLabel { get; init; }

	/// <summary>Gets what tells two values apart, such as a tray's ID, or <see langword="null"/> for the value itself.</summary>
	public Func<T, object>? Key { get; init; }

	/// <summary>
	/// Gives the words for leaving the setting alone.
	/// </summary>
	/// <returns>The words, such as "Printer's default (A4)".</returns>
	public string GetDefaultLabel()
	{
		return this.DefaultLabel ?? OptionNames.NamePrinterDefault(this.PrinterDefault is T value ? this.name(value) : null);
	}

	/// <summary>
	/// Makes the choice for a value.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <returns>The choice.</returns>
	public Choice MakeChoice(T value)
	{
		return new Choice(this.name(value), value);
	}

	/// <summary>
	/// Gives what tells a value apart from others.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <returns>Its key.</returns>
	public object GetKey(T value)
	{
		return this.Key is null ? value : this.Key(value);
	}

	/// <summary>
	/// Says whether two values are the same one.
	/// </summary>
	/// <param name="first">A value.</param>
	/// <param name="second">Another.</param>
	/// <returns>Whether they are.</returns>
	public bool IsSame(T first, T second)
	{
		return this.GetKey(first).Equals(this.GetKey(second));
	}

	/// <summary>
	/// Says whether there is anything to choose: two values, or one that isn't the printer's default.
	/// </summary>
	/// <param name="choices">The choices, the printer's default first.</param>
	/// <returns>Whether there is.</returns>
	public bool IsWorthChoosing(IReadOnlyList<Choice> choices)
	{
		ArgumentNullException.ThrowIfNull(choices);

		return choices.Count > 2
			   || (choices.Count == 2 && this.PrinterDefault is T standard && choices[1].Value is T only && !this.IsSame(only, standard));
	}
}
