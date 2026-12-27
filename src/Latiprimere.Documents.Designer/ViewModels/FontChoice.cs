using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A font family in the panel's list, named in its own face. Symbol and ZapfDingbats have no letters to be named in,
/// so they're named in the panel's own, with some of their signs after it. A family whose licence doesn't allow it to
/// be embedded is shown greyed, with why (ADR 0089, D10).
/// </summary>
/// <param name="Name">The family's name.</param>
/// <param name="Face">The face its name is shown in, as near as the computer has.</param>
/// <param name="Signs">Some of its signs, or <see langword="null"/> for a font of letters.</param>
internal sealed record FontChoice(string Name, Avalonia.Media.FontFamily Face, string? Signs)
{
	/// <summary>Gets why the family can't be chosen, or <see langword="null"/> if it can.</summary>
	public string? Reason { get; init; }

	/// <summary>Gets a value indicating whether the family can be chosen.</summary>
	public bool IsAvailable
	{
		get
		{
			return this.Reason is null;
		}
	}

	/// <summary>
	/// Gives a family by its name.
	/// </summary>
	/// <param name="name">The name, as <see cref="Documents.FontFamily.Name"/> has it.</param>
	/// <returns>The family.</returns>
	public static FontChoice For(string name)
	{
		// The faces a page is drawn in are the PDF standard's; these are what each system has with the same shapes
		(string? faces, string? signs) = name switch
		{
			_ when name == Documents.FontFamily.Helvetica.Name    => ("Helvetica, Arial, Liberation Sans, Nimbus Sans", null),
			_ when name == Documents.FontFamily.Times.Name        => ("Times New Roman, Times, Liberation Serif, Nimbus Roman", null),
			_ when name == Documents.FontFamily.Courier.Name      => ("Courier New, Courier, Liberation Mono, Nimbus Mono PS", null),
			_ when name == Documents.FontFamily.Symbol.Name       => (null, "α β γ ∑ √ ≤"),
			_ when name == Documents.FontFamily.ZapfDingbats.Name => (null, "✓ ✗ ★ ❖ ➔"),

			// Any other is named in the computer's face of that name, which an embedded family may not have
			_ => (name, (string?)null)
		};

		return new FontChoice(name, faces is null ? Avalonia.Media.FontFamily.Default : new Avalonia.Media.FontFamily(faces), signs);
	}

	/// <summary>
	/// Gives a family the list offers.
	/// </summary>
	/// <param name="option">The family.</param>
	/// <returns>The family as listed.</returns>
	public static FontChoice Of(FontOption option)
	{
		ArgumentNullException.ThrowIfNull(option);

		return FontChoice.For(option.Name) with { Reason = option.Refusal is string refusal ? DesignerStrings.FormatFontNotEmbeddable(refusal) : null };
	}

	/// <summary>
	/// Gives none, for a family that falls back to no other.
	/// </summary>
	/// <returns>None, as listed.</returns>
	public static FontChoice None()
	{
		return new FontChoice(DesignerStrings.FontNone, Avalonia.Media.FontFamily.Default, null);
	}

	/// <summary>
	/// Gives its name, which a screen reader reads and typing in the list finds.
	/// </summary>
	/// <returns><see cref="Name"/>.</returns>
	public override string ToString()
	{
		return this.Name;
	}
}
