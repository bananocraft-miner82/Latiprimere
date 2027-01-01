namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// A setting that takes several choices at once: the finishings.
/// </summary>
internal sealed class TicksOption : FormOption
{
	/// <summary>
	/// Initialises a new instance of the <see cref="TicksOption"/> class.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <param name="placement">What becomes of it on this printer.</param>
	/// <param name="choices">The choices.</param>
	public TicksOption(PrintOptionKinds kind, OptionPlacement placement, IReadOnlyList<TickChoice> choices)
		: base(kind, placement)
	{
		ArgumentNullException.ThrowIfNull(choices);

		this.Choices = choices;

		foreach (TickChoice choice in choices)
		{
			choice.PropertyChanged += (sender, e) => this.OnPropertyChanged(nameof(this.Choices));
		}
	}

	/// <summary>Gets the choices.</summary>
	public IReadOnlyList<TickChoice> Choices { get; }

	/// <inheritdoc/>
	public override bool IsSet
	{
		get
		{
			return this.IsUsed && this.Choices.Any(choice => choice.IsTicked);
		}
	}

	/// <summary>
	/// Gives the values ticked.
	/// </summary>
	/// <typeparam name="T">The kind of value.</typeparam>
	/// <returns>The values, in the list's order.</returns>
	public IReadOnlyList<T> GetValues<T>()
	{
		return this.IsUsed ? [.. this.Choices.Where(choice => choice.IsTicked).Select(choice => (T)choice.Value)] : [];
	}
}
