using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// A setting that is typed, such as a PIN.
/// </summary>
internal sealed partial class TextOption : FormOption
{
	/// <summary>
	/// Initialises a new instance of the <see cref="TextOption"/> class.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <param name="placement">What becomes of it on this printer.</param>
	/// <param name="maxLength">The longest it can be, in bytes of UTF-8, as printers count it.</param>
	/// <param name="text">The text it starts with, or <see langword="null"/> for none.</param>
	public TextOption(PrintOptionKinds kind, OptionPlacement placement, int maxLength, string? text)
		: base(kind, placement)
	{
		this.MaxLength = maxLength;
		this.Text = text ?? string.Empty;
	}

	/// <summary>Gets the longest it can be, in bytes of UTF-8, as printers count it.</summary>
	public int MaxLength { get; }

	/// <summary>Gets a value indicating whether it is hidden as it is typed, as a PIN is.</summary>
	public bool IsSecret
	{
		get
		{
			return this.Kind == PrintOptionKinds.ReleasePin;
		}
	}

	/// <summary>Gets what is shown for each character typed, or a null character to show the text itself.</summary>
	public char Mask
	{
		get
		{
			return this.IsSecret ? '•' : default;
		}
	}

	/// <summary>Gets or sets the text; empty for none.</summary>
	[ObservableProperty]
	public partial string Text { get; set; }

	/// <summary>Gets the text as it goes into the job, or <see langword="null"/> for none, or for one typed that can't be
	/// used.</summary>
	public string? Value
	{
		get
		{
			return this.IsFixed || this.FindProblem() is null ? this.Typed : null;
		}
	}

	/// <summary>Gets the text, usable or not, or <see langword="null"/> for none.</summary>
	private string? Typed
	{
		get
		{
			return this.IsUsed && !string.IsNullOrEmpty(this.Text) ? this.Text : null;
		}
	}

	/// <inheritdoc/>
	public override bool IsSet
	{
		get
		{
			return this.Value is not null;
		}
	}

	/// <inheritdoc/>
	public override string? FindProblem()
	{
		if (this.Typed is not string text)
		{
			return null;
		}

		if (text.Any(char.IsControl))
		{
			return DialogStrings.FormatProblemTextCharacter(this.Title);
		}

		return Encoding.UTF8.GetByteCount(text) > this.MaxLength ? DialogStrings.FormatProblemTextTooLong(this.Title, this.MaxLength) : null;
	}
}
