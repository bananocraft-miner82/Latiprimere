using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// The Print tab's Content column: what to print, and how it becomes a <see cref="PrintContent"/>.
/// </summary>
internal sealed partial class ContentViewModel : ObservableObject
{
	private readonly IFileDialogs dialogs; // Asks for a file

	/// <summary>
	/// Initialises a new instance of the <see cref="ContentViewModel"/> class, with nothing chosen yet.
	/// </summary>
	/// <param name="dialogs">Asks for a file.</param>
	public ContentViewModel(IFileDialogs dialogs)
	{
		ArgumentNullException.ThrowIfNull(dialogs);

		this.dialogs = dialogs;
		this.Kinds =
		[
			new OptionChoice(DisplayNames.For(DocumentFormat.Pdf), ContentKind.Pdf),
			new OptionChoice(DisplayNames.For(DocumentFormat.Jpeg), ContentKind.Jpeg),
			new OptionChoice(DisplayNames.For(DocumentFormat.Png), ContentKind.Png),
			new OptionChoice(DisplayNames.For(DocumentFormat.Text), ContentKind.Text),
			new OptionChoice(DisplayNames.For(DocumentFormat.Raw), ContentKind.Raw),
		];
		this.SelectedKind = this.Kinds[0];
		this.SelectedEncoding = TextEncodings.Choices[0];
		this.SelectedRawSource = RawSamples.Choices[0];
		this.TypedText = string.Empty;
		this.Password = string.Empty;
	}

	/// <summary>Occurs when anything that changes the document changes, so the preview follows.</summary>
	public event EventHandler? Changed;

	/// <summary>Gets the kinds of document offered.</summary>
	public IReadOnlyList<OptionChoice> Kinds { get; }

	/// <summary>Gets the encodings a text file can be read in.</summary>
	public IReadOnlyList<OptionChoice> Encodings { get; } = TextEncodings.Choices;

	/// <summary>Gets where raw data comes from: a file, or one of the built-in samples.</summary>
	public IReadOnlyList<OptionChoice> RawSources { get; } = RawSamples.Choices;

	/// <summary>Gets or sets the kind of document chosen.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(Kind), nameof(IsPdf), nameof(IsText), nameof(IsRaw), nameof(IsImage), nameof(NeedsFile), nameof(IsReady), nameof(ContentName))]
	public partial OptionChoice SelectedKind { get; set; }

	/// <summary>Gets or sets the file chosen, or null.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(FileName), nameof(IsReady), nameof(ContentName))]
	public partial string? FilePath { get; set; }

	/// <summary>Gets or sets a value indicating whether text is typed rather than read from a file.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(NeedsFile), nameof(IsReady), nameof(ContentName))]
	public partial bool UseTypedText { get; set; }

	/// <summary>Gets or sets the text typed.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsReady))]
	public partial string TypedText { get; set; }

	/// <summary>Gets or sets the encoding a text file is read in.</summary>
	[ObservableProperty]
	public partial OptionChoice SelectedEncoding { get; set; }

	/// <summary>Gets or sets where raw data comes from.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(NeedsFile), nameof(IsReady), nameof(ContentName))]
	public partial OptionChoice SelectedRawSource { get; set; }

	/// <summary>Gets or sets a PDF's password, or empty for none.</summary>
	[ObservableProperty]
	public partial string Password { get; set; }

	/// <summary>Gets the kind of document chosen.</summary>
	public ContentKind Kind
	{
		get
		{
			return (ContentKind)this.SelectedKind.Value!;
		}
	}

	/// <summary>Gets a value indicating whether a PDF is chosen.</summary>
	public bool IsPdf
	{
		get
		{
			return this.Kind == ContentKind.Pdf;
		}
	}

	/// <summary>Gets a value indicating whether text is chosen.</summary>
	public bool IsText
	{
		get
		{
			return this.Kind == ContentKind.Text;
		}
	}

	/// <summary>Gets a value indicating whether raw data is chosen.</summary>
	public bool IsRaw
	{
		get
		{
			return this.Kind == ContentKind.Raw;
		}
	}

	/// <summary>Gets a value indicating whether an image is chosen, which the scaling applies to.</summary>
	public bool IsImage
	{
		get
		{
			return this.Kind is ContentKind.Jpeg or ContentKind.Png;
		}
	}

	/// <summary>Gets the format the document is sent as.</summary>
	public DocumentFormat Format
	{
		get
		{
			return this.Kind switch
			{
				ContentKind.Pdf => DocumentFormat.Pdf,
				ContentKind.Jpeg => DocumentFormat.Jpeg,
				ContentKind.Png => DocumentFormat.Png,
				ContentKind.Text => DocumentFormat.Text,
				_ => DocumentFormat.Raw,
			};
		}
	}

	/// <summary>Gets a value indicating whether the document comes from a file, rather than typed text or a sample.</summary>
	public bool NeedsFile
	{
		get
		{
			return this.Kind switch
			{
				ContentKind.Text => !this.UseTypedText,
				ContentKind.Raw => this.SelectedRawSource.Value == null,
				_ => true,
			};
		}
	}

	/// <summary>Gets a value indicating whether there is something to print.</summary>
	public bool IsReady
	{
		get
		{
			return this.NeedsFile ? this.FilePath != null : !this.IsText || this.TypedText.Length > 0;
		}
	}

	/// <summary>Gets the chosen file's name, or null.</summary>
	public string? FileName
	{
		get
		{
			return this.FilePath == null ? null : Path.GetFileName(this.FilePath);
		}
	}

	/// <summary>Gets what is printed, in words: the file's name, typed text, or the sample's name.</summary>
	public string ContentName
	{
		get
		{
			if (!this.NeedsFile)
			{
				return this.IsText ? DemoStrings.TypedTextName : this.SelectedRawSource.Label;
			}

			return this.FileName ?? string.Empty;
		}
	}

	/// <summary>
	/// Gives the kind of document a file's extension says it is.
	/// </summary>
	/// <param name="path">The file.</param>
	/// <returns>The kind, or null for an extension the demo doesn't know.</returns>
	public static ContentKind? KindFromExtension(string path)
	{
		ArgumentNullException.ThrowIfNull(path);

		return Path.GetExtension(path).ToUpperInvariant() switch
		{
			".PDF" => ContentKind.Pdf,
			".JPG" or ".JPEG" => ContentKind.Jpeg,
			".PNG" => ContentKind.Png,
			".TXT" or ".TEXT" or ".LOG" or ".CSV" => ContentKind.Text,
			".ZPL" or ".PRN" or ".PCL" or ".ESCPOS" or ".BIN" => ContentKind.Raw,
			_ => null,
		};
	}

	/// <summary>
	/// Chooses a file, picked or dropped, taking its kind from its extension where the demo knows it.
	/// </summary>
	/// <param name="path">The file.</param>
	public void SetFile(string path)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(path);

		ContentKind? kind = ContentViewModel.KindFromExtension(path);

		if (kind is ContentKind known)
		{
			this.SelectedKind = this.Kinds.First(choice => (ContentKind)choice.Value! == known);
		}

		// A file chosen means the document is the file, not typed text or a sample
		this.UseTypedText = false;
		this.SelectedRawSource = RawSamples.Choices[0];
		this.FilePath = path;
	}

	/// <summary>
	/// Says whether the printer is likely to take the document: raw data always goes as it is, and a format the
	/// printer doesn't list is converted where Latiprimere can.
	/// </summary>
	/// <param name="listedFormats">The printer's <see cref="PrinterCapabilities.DocumentFormats"/>.</param>
	/// <returns>A warning, or null.</returns>
	public string? FormatWarning(IReadOnlyList<DocumentFormat> listedFormats)
	{
		ArgumentNullException.ThrowIfNull(listedFormats);

		if (this.IsRaw)
		{
			return DemoStrings.RawWarning;
		}

		return listedFormats.Count > 0 && !listedFormats.Contains(this.Format)
			? DemoStrings.FormatDocumentFormatNotListed(DisplayNames.For(this.Format))
			: null;
	}

	/// <summary>
	/// Opens the document as Latiprimere takes it. The caller disposes the result once the job is submitted.
	/// </summary>
	/// <returns>The content, with the stream it reads.</returns>
	/// <exception cref="InvalidOperationException">Nothing has been chosen.</exception>
	/// <exception cref="IOException">The file can't be read.</exception>
	public OpenedContent Open()
	{
		if (!this.IsReady)
		{
			throw new InvalidOperationException(DemoStrings.NothingToPrint);
		}

		// Typed text needs no stream
		if (this.IsText && this.UseTypedText)
		{
			return new OpenedContent(PrintContent.FromText(this.TypedText), null);
		}

		// A sample, or the file, read as Latiprimere asks: seekable, so a busy printer can be sent it again
		Stream stream = this.IsRaw && this.SelectedRawSource.Value is string sample
			? new MemoryStream(RawSamples.Read(sample), writable: false)
			: File.OpenRead(this.FilePath!);

		try
		{
			PrintContent content = this.Kind switch
			{
				ContentKind.Pdf when this.Password.Length > 0 => PrintContent.FromPdf(stream, this.Password),
				ContentKind.Pdf => PrintContent.FromPdf(stream),
				ContentKind.Jpeg => PrintContent.FromJpeg(stream),
				ContentKind.Png => PrintContent.FromPng(stream),
				ContentKind.Text => PrintContent.FromText(stream, (Encoding)this.SelectedEncoding.Value!),
				_ => PrintContent.FromRaw(stream),
			};

			return new OpenedContent(content, stream);
		}
		catch
		{
			stream.Dispose();

			throw;
		}
	}

	/// <summary>
	/// Tells the preview that the document changed.
	/// </summary>
	/// <param name="e">The property that changed.</param>
	protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
	{
		base.OnPropertyChanged(e);
		this.Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Asks for a file to print.
	/// </summary>
	/// <returns>A task that completes once the user has chosen, or cancelled.</returns>
	[RelayCommand]
	private async Task PickFileAsync()
	{
		string? path = await this.dialogs.PickFileToPrintAsync();

		if (path != null)
		{
			this.SetFile(path);
		}
	}
}
