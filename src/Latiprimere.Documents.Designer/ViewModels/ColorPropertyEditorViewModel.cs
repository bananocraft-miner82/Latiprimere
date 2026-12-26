using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A property that's a colour: a swatch that opens a picker, with the colours used before, and its hexadecimal value to
/// type. A colour picked shows in the swatch at once, and changes the document when the picker closes, so trying some
/// out is one step to undo.
/// </summary>
internal sealed partial class ColorPropertyEditorViewModel : TextPropertyEditorViewModel
{
	/// <summary>How many colours used before are kept.</summary>
	private const int MaxRecent = 10;

	/// <summary>Whether the picker is being set to the text, rather than the text to the picker.</summary>
	private bool isShowing;

	/// <summary>
	/// Initialises a new instance of the <see cref="ColorPropertyEditorViewModel"/> class.
	/// </summary>
	/// <param name="property">The property, whose <see cref="TextDesignProperty.Input"/> is a
	/// <see cref="ColorInput"/>.</param>
	/// <param name="change">Makes a change to the document, giving why it was refused.</param>
	/// <param name="recent">The colours used before, the latest first, which every colour's editor shares.</param>
	public ColorPropertyEditorViewModel(TextDesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change, ObservableCollection<RecentColor> recent)
		: base(property, change)
	{
		ArgumentNullException.ThrowIfNull(recent);

		this.Recent = recent;
		this.isShowing = true;
		this.Picked = Colors.Black;
		this.isShowing = false;
	}

	/// <summary>Gets the colours used before, the latest first.</summary>
	public ObservableCollection<RecentColor> Recent { get; }

	/// <summary>Gets a value indicating whether it can be none.</summary>
	public bool IsOptional
	{
		get
		{
			return this.TextProperty.Input!.IsOptional;
		}
	}

	/// <summary>Gets the swatch's name for a screen reader.</summary>
	public string ChooseName
	{
		get
		{
			return DesignerStrings.FormatColorChoose(this.Name);
		}
	}

	/// <summary>Gets the colour typed or picked, to paint the swatch, or <see langword="null"/> for none.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasNoColor))]
	public partial IBrush? Swatch { get; private set; }

	/// <summary>Gets a value indicating whether it's none, or not a colour; not when there are several.</summary>
	public bool HasNoColor
	{
		get
		{
			return this.Swatch is null && !this.ShowsSeveral;
		}
	}

	/// <inheritdoc/>
	public override string Placeholder
	{
		get
		{
			return base.Placeholder ?? DesignerStrings.ColorNone;
		}
	}

	/// <summary>Gets or sets the colour in the picker.</summary>
	[ObservableProperty]
	public partial Avalonia.Media.Color Picked { get; set; }

	/// <summary>
	/// Changes the document to the colour in the picker, though it was there when the picker opened, as black is when
	/// there's no colour yet.
	/// </summary>
	public void UsePicked()
	{
		this.Use(ColorPropertyEditorViewModel.Hex(this.Picked));
	}

	/// <summary>
	/// Changes the document to a colour.
	/// </summary>
	/// <param name="hex">The colour, or empty for none.</param>
	[RelayCommand]
	public void Use(string hex)
	{
		this.Text = hex;

		if (hex.Length == 0)
		{
			// None for all, where there are several
			this.Clear();
		}

		this.Commit();
	}

	/// <inheritdoc/>
	private protected override void Show(DesignDocument document)
	{
		base.Show(document);

		// Every colour seen here is offered again, so one used in the document is easily used elsewhere in it
		foreach (string hex in this.Property.Parts.DefaultIfEmpty(this.Property).Select(part => ((TextDesignProperty)part).Read(document)).Where(hex => hex.Length > 0).Distinct())
		{
			this.Remember(hex);
		}

		this.OnPropertyChanged(nameof(this.HasNoColor));
	}

	/// <inheritdoc/>
	private protected override void OnTextShown(string value)
	{
		Avalonia.Media.Color? color = null;

		try
		{
			color = PropertyValues.ParseOptionalColor(value) is Color parsed ? Avalonia.Media.Color.FromRgb(parsed.Red, parsed.Green, parsed.Blue) : null;
		}
		catch (FormatException)
		{
			// Half typed: no swatch until it's a colour
		}

		this.Swatch = color is Avalonia.Media.Color shown ? new ImmutableSolidColorBrush(shown) : null;

		// The picker keeps what it has when it's the same colour, as its hue and saturation can't be told from a grey
		if (color is Avalonia.Media.Color picked && ColorPropertyEditorViewModel.Hex(picked) != ColorPropertyEditorViewModel.Hex(this.Picked))
		{
			this.isShowing = true;
			this.Picked = picked;
			this.isShowing = false;
		}
	}

	/// <summary>
	/// Writes a colour as the property reads it.
	/// </summary>
	/// <param name="color">The colour.</param>
	/// <returns>Such as <c>#1F4E79</c>.</returns>
	private static string Hex(Avalonia.Media.Color color)
	{
		return PropertyValues.FormatColor(Color.FromRgb(color.R, color.G, color.B));
	}

	/// <summary>
	/// Keeps a colour to offer again, first.
	/// </summary>
	/// <param name="hex">The colour.</param>
	private void Remember(string hex)
	{
		if (this.Recent.Any(recent => recent.Hex == hex))
		{
			return;
		}

		this.Recent.Insert(0, RecentColor.For(hex));

		if (this.Recent.Count > ColorPropertyEditorViewModel.MaxRecent)
		{
			this.Recent.RemoveAt(this.Recent.Count - 1);
		}
	}

	/// <summary>
	/// Shows a colour picked in the box and the swatch.
	/// </summary>
	/// <param name="value">The colour.</param>
	partial void OnPickedChanged(Avalonia.Media.Color value)
	{
		if (!this.isShowing)
		{
			this.Text = ColorPropertyEditorViewModel.Hex(value);
		}
	}
}
