using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Fonts;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A property that's a font family, each named in its own face: the standard families, the document's, and the
/// computer's, read and embedded when chosen (ADR 0089, D10); with <b>Add font from file…</b> for a style's family,
/// and none to choose for a fallback.
/// </summary>
internal sealed partial class FontPropertyEditorViewModel : PropertyEditorViewModel
{
	/// <summary>Gives the computer's families found so far.</summary>
	private readonly Func<IReadOnlyList<FoundFamily>> found;

	/// <summary>Gives what asks for a font's file, or <see langword="null"/> for none.</summary>
	private readonly Func<IFontPicker?> picker;

	/// <summary>The families listed, in the list's order, after none for a fallback.</summary>
	private IReadOnlyList<FontOption> options = [];

	/// <summary>The document last shown.</summary>
	private DesignDocument? shown;

	/// <summary>
	/// Initialises a new instance of the <see cref="FontPropertyEditorViewModel"/> class.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <param name="change">Makes a change to the document, giving why it was refused.</param>
	/// <param name="found">Gives the computer's families found so far.</param>
	/// <param name="picker">Gives what asks for a font's file, or <see langword="null"/> for none.</param>
	public FontPropertyEditorViewModel(FontDesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change, Func<IReadOnlyList<FoundFamily>> found, Func<IFontPicker?> picker)
		: base(property, change)
	{
		ArgumentNullException.ThrowIfNull(found);
		ArgumentNullException.ThrowIfNull(picker);

		this.found = found;
		this.picker = picker;
		this.SelectedIndex = -1;
	}

	/// <summary>Gets the families, as listed.</summary>
	public IReadOnlyList<FontChoice> Fonts { get; private set; } = [];

	/// <summary>Gets the families' names, as listed.</summary>
	public IReadOnlyList<string> Choices
	{
		get
		{
			return this.Fonts.Select(font => font.Name).ToList();
		}
	}

	/// <summary>Gets a value indicating whether a font can be added from a file: for a style's family, not a
	/// fallback.</summary>
	public bool CanAddFromFile
	{
		get
		{
			return !this.FontProperty.IsFallback;
		}
	}

	/// <summary>Gets or sets the index of the family chosen, or -1 for none.</summary>
	[ObservableProperty]
	public partial int SelectedIndex { get; set; }

	/// <summary>Gets the property.</summary>
	private FontDesignProperty FontProperty
	{
		get
		{
			return (FontDesignProperty)this.Property;
		}
	}

	/// <inheritdoc/>
	private protected override void Show(DesignDocument document)
	{
		this.shown = document;

		FontFamily own = this.FontProperty.Family(document);
		IReadOnlyList<FontOption> options = DesignFonts.Options(document, this.found());

		// A family can't fall back to itself, nor to one that falls back to it, as a template couldn't hold both
		if (this.FontProperty.IsFallback)
		{
			options = options.Where(option => option.Name != own.Name && (option.Family is null || !DesignFonts.FallsBackTo(option.Family, own.Name))).ToList();
		}

		if (!options.Select(option => option.Name).SequenceEqual(this.options.Select(option => option.Name)) || this.Fonts.Count == 0)
		{
			IEnumerable<FontChoice> choices = options.Select(FontChoice.Of);
			this.Fonts = (this.FontProperty.IsFallback ? choices.Prepend(FontChoice.None()) : choices).ToList();
			this.OnPropertyChanged(nameof(this.Fonts));
			this.OnPropertyChanged(nameof(this.Choices));
		}

		this.options = options;

		FontFamily? value = this.FontProperty.Read(document);
		int index = value is null ? -1 : options.ToList().FindIndex(option => option.Name == value.Name);
		this.SelectedIndex = this.IsMixed ? -1 : this.FontProperty.IsFallback ? index + 1 : index;
	}

	/// <summary>
	/// Reads a font's file the person chooses and makes it the style's family, its faces added to the document's
	/// family of its name if there is one.
	/// </summary>
	/// <returns>A task for it.</returns>
	[RelayCommand]
	private async Task AddFromFileAsync()
	{
		if (this.picker() is not IFontPicker picker || await picker.PickAsync().ConfigureAwait(true) is not PickedFile file)
		{
			return;
		}

		if (file.Bytes is not byte[] bytes)
		{
			this.Error = DesignerStrings.FontTooLarge;

			return;
		}

		this.Change(document =>
		{
			(FontFamily family, FontFamily? replaced) = FontPropertyEditorViewModel.Read(document, bytes, file.Name);

			return this.FontProperty.Write(document, family, replaced);
		});
	}

	/// <summary>
	/// Reads a font's file into a family, saying why it can't be used.
	/// </summary>
	private static (FontFamily Family, FontFamily? Replaced) Read(DesignDocument document, byte[] bytes, string name)
	{
		try
		{
			return DesignFonts.FromFile(document, bytes, name);
		}
		catch (ArgumentException exception)
		{
			throw new ArgumentException(DesignerStrings.FormatFontUnreadable(exception.Message), exception);
		}
	}

	/// <summary>
	/// Changes the document when a family is chosen in the panel, reading one from the computer.
	/// </summary>
	/// <param name="value">The new choice's index.</param>
	partial void OnSelectedIndexChanged(int value)
	{
		if (this.IsRefreshing || value < 0 || this.shown is null)
		{
			return;
		}

		int index = this.FontProperty.IsFallback ? value - 1 : value;

		if (index < 0)
		{
			this.Change(document => this.FontProperty.Write(document, null));

			return;
		}

		FontOption option = this.options[index];

		if (option.Refusal is not null)
		{
			this.Refresh(this.shown);
			this.Error = this.Fonts[value].Reason;

			return;
		}

		FontFamily family;

		try
		{
			family = option.Load();
		}
		catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
		{
			this.Refresh(this.shown);
			this.Error = DesignerStrings.FormatFontUnreadable(exception.Message);

			return;
		}

		this.Change(document => this.FontProperty.Write(document, family));
	}
}
