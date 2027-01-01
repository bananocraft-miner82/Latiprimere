using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;
using Latiprimere.Documents;
using Latiprimere.Documents.Templates;
using Latiprimere.Rendering;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// The Print tab's Content column: what to print, and how it becomes a <see cref="PrintContent"/>.
/// </summary>
internal sealed partial class ContentViewModel : ObservableObject
{
	private readonly IFileDialogs dialogs;             // Asks for a file
	private readonly Func<IPdfRasterizer?> rasterizer; // Renders documents sent as ZPL or ESC/POS, or null without PDFium

	private byte[]? documentPdf; // The document built, as PDF, or null until it is built or after it changes
	private byte[]? documentRaw; // The same as ZPL or ESC/POS, or null when it is sent as PDF

	/// <summary>
	/// Initialises a new instance of the <see cref="ContentViewModel"/> class, with nothing chosen yet.
	/// </summary>
	/// <param name="dialogs">Asks for a file.</param>
	/// <param name="rasterizer">Gives Latiprimere's rasteriser, or null without PDFium.</param>
	public ContentViewModel(IFileDialogs dialogs, Func<IPdfRasterizer?> rasterizer)
	{
		ArgumentNullException.ThrowIfNull(dialogs);
		ArgumentNullException.ThrowIfNull(rasterizer);

		this.dialogs = dialogs;
		this.rasterizer = rasterizer;

		this.Kinds =
		[
			new OptionChoice(DisplayNames.For(DocumentFormat.Pdf), ContentKind.Pdf),
			new OptionChoice(DisplayNames.For(DocumentFormat.Jpeg), ContentKind.Jpeg),
			new OptionChoice(DisplayNames.For(DocumentFormat.Png), ContentKind.Png),
			new OptionChoice(DisplayNames.For(DocumentFormat.Text), ContentKind.Text),
			new OptionChoice(DisplayNames.For(DocumentFormat.Raw), ContentKind.Raw),
			new OptionChoice(DemoStrings.ContentKindDocument, ContentKind.Document)
		];

		this.SelectedKind = this.Kinds[0];
		this.SelectedEncoding = TextEncodings.Choices[0];
		this.SelectedRawSource = RawSamples.Choices[0];
		this.SelectedDocumentSource = DocumentSamples.Choices[1];
		this.SelectedDocumentOutput = DocumentOutputChoices.All[0];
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

	/// <summary>Gets where a document comes from: a template file, or one of the samples.</summary>
	public IReadOnlyList<OptionChoice> DocumentSources { get; } = DocumentSamples.Choices;

	/// <summary>Gets what a document can be sent as: PDF, ZPL or ESC/POS.</summary>
	public IReadOnlyList<OptionChoice> DocumentOutputs { get; } = DocumentOutputChoices.All;

	/// <summary>Gets or sets the kind of document chosen.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(Kind), nameof(IsPdf), nameof(IsText), nameof(IsRaw), nameof(IsImage), nameof(IsDocument), nameof(IsDocumentSentRaw), nameof(IsTemplateFile), nameof(NeedsFile), nameof(IsReady), nameof(ContentName))]
	public partial OptionChoice SelectedKind { get; set; }

	/// <summary>Gets or sets the file chosen, or null.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(FileName), nameof(IsReady), nameof(ContentName))]
	public partial string? FilePath { get; set; }

	/// <summary>Gets or sets where a document comes from.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsTemplateFile), nameof(NeedsFile), nameof(IsReady), nameof(ContentName))]
	public partial OptionChoice SelectedDocumentSource { get; set; }

	/// <summary>Gets or sets what a document is sent as.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsDocumentSentRaw), nameof(IsReady))]
	public partial OptionChoice SelectedDocumentOutput { get; set; }

	/// <summary>Gets or sets the JSON file a template is filled from, or null for the sample order.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(DataFileName), nameof(IsReady))]
	public partial string? DataPath { get; set; }

	/// <summary>Gets the template's placeholders, one per line, or null when no template is open.</summary>
	[ObservableProperty]
	public partial string? Placeholders { get; private set; }

	/// <summary>Gets why the document can't be made, or null when it can.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsReady))]
	public partial string? DocumentProblem { get; private set; }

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

	/// <summary>Gets a value indicating whether a document laid out with Latiprimere.Documents is chosen.</summary>
	public bool IsDocument
	{
		get
		{
			return this.Kind == ContentKind.Document;
		}
	}

	/// <summary>Gets a value indicating whether a document is chosen and sent as ZPL or ESC/POS, not as PDF.</summary>
	public bool IsDocumentSentRaw
	{
		get
		{
			return this.IsDocument && this.SelectedDocumentOutput.Value != null;
		}
	}

	/// <summary>Gets the paper a document sent as ZPL or ESC/POS was laid out on, as the paper chosen for the job doesn't
	/// apply to it, or null for anything else.</summary>
	public MediaSize? RawPaper { get; private set; }

	/// <summary>Gets a value indicating whether the document is a template file of the user's own.</summary>
	public bool IsTemplateFile
	{
		get
		{
			return this.IsDocument && this.SelectedDocumentSource.Value == null;
		}
	}

	/// <summary>Gets the JSON file's name, or null when the sample order fills the template.</summary>
	public string? DataFileName
	{
		get
		{
			return this.DataPath == null ? null : Path.GetFileName(this.DataPath);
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
				ContentKind.Document => this.IsDocumentSentRaw ? DocumentFormat.Raw : DocumentFormat.Pdf,
				_ => DocumentFormat.Raw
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
				ContentKind.Document => this.SelectedDocumentSource.Value == null,
				_ => true
			};
		}
	}

	/// <summary>Gets a value indicating whether there is something to print.</summary>
	public bool IsReady
	{
		get
		{
			if (this.IsDocument && this.DocumentProblem != null)
			{
				return false;
			}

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
				return this.IsText ? DemoStrings.TypedTextName : this.IsDocument ? this.SelectedDocumentSource.Label : this.SelectedRawSource.Label;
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
			".LPDT" => ContentKind.Document,
			_ => null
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
		this.SelectedDocumentSource = DocumentSamples.Choices[0];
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

		if (this.Format == DocumentFormat.Raw)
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
		Func<OpenedContent> open = this.CaptureOpener();

		return open();
	}

	/// <summary>
	/// Captures the document as it is set up now, to print in a job of several documents (ADR 0087): typed text,
	/// a document built and a raw sample are kept as they are; a file is opened when the job is printed.
	/// </summary>
	/// <returns>The document, named as the job would be.</returns>
	/// <exception cref="InvalidOperationException">There is nothing to print yet.</exception>
	public JobDocumentViewModel CaptureForJob()
	{
		return new JobDocumentViewModel(this.ContentName, this.Format, this.CaptureOpener());
	}

	/// <summary>
	/// Captures the document as it is set up now, to preview: what prints, or, for one sent in the printer's own
	/// language, the PDF of its pages.
	/// </summary>
	/// <returns>The document, or null while there is none.</returns>
	public JobDocumentViewModel? CaptureForPreview()
	{
		if (!this.IsReady)
		{
			return null;
		}

		if (this.documentRaw == null)
		{
			return this.CaptureForJob();
		}

		byte[] built = this.BuildDocument();

		return new JobDocumentViewModel(this.ContentName, DocumentFormat.Pdf, () => ContentViewModel.OpenPdf(built));
	}

	/// <summary>
	/// Captures what opens the document as it is set up now, so a change afterwards doesn't change it.
	/// </summary>
	/// <returns>Opens it, each time it is called.</returns>
	/// <exception cref="InvalidOperationException">There is nothing to print yet.</exception>
	private Func<OpenedContent> CaptureOpener()
	{
		if (!this.IsReady)
		{
			throw new InvalidOperationException(DemoStrings.NothingToPrint);
		}

		// Typed text needs no stream
		if (this.IsText && this.UseTypedText)
		{
			string text = this.TypedText;

			return () => new OpenedContent(PrintContent.FromText(text), null);
		}

		// A document is built, and printed as the PDF it writes or in the printer's own language
		if (this.IsDocument)
		{
			byte[] built = this.BuildDocument();

			if (this.documentRaw is byte[] commands)
			{
				return () => ContentViewModel.OpenRaw(commands);
			}

			return () => ContentViewModel.OpenPdf(built);
		}

		if (this.IsRaw && this.SelectedRawSource.Value is string sample)
		{
			byte[] raw = RawSamples.Read(sample);

			return () => ContentViewModel.OpenRaw(raw);
		}

		string path = this.FilePath!;
		ContentKind kind = this.Kind;
		string password = this.Password;
		Encoding encoding = (Encoding)this.SelectedEncoding.Value!;

		return () => ContentViewModel.OpenFile(path, kind, password, encoding);
	}

	/// <summary>
	/// Opens a document that was built.
	/// </summary>
	/// <param name="built">The PDF.</param>
	/// <returns>The document, open.</returns>
	private static OpenedContent OpenPdf(byte[] built)
	{
		MemoryStream pdf = new MemoryStream(built, writable: false);

		return new OpenedContent(PrintContent.FromPdf(pdf), pdf);
	}

	/// <summary>
	/// Opens commands in the printer's own language.
	/// </summary>
	/// <param name="commands">The commands.</param>
	/// <returns>The raw data, open.</returns>
	private static OpenedContent OpenRaw(byte[] commands)
	{
		MemoryStream stream = new MemoryStream(commands, writable: false);

		return new OpenedContent(PrintContent.FromRaw(stream), stream);
	}

	/// <summary>
	/// Opens a file as the kind of document chosen, read as Latiprimere asks: seekable, so a busy printer can be sent
	/// it again.
	/// </summary>
	/// <param name="path">The file.</param>
	/// <param name="kind">What it is.</param>
	/// <param name="password">A PDF's password, or empty.</param>
	/// <param name="encoding">Text's encoding.</param>
	/// <returns>The document, open.</returns>
	private static OpenedContent OpenFile(string path, ContentKind kind, string password, Encoding encoding)
	{
		Stream stream = File.OpenRead(path);

		try
		{
			PrintContent content = kind switch
			{
				ContentKind.Pdf when password.Length > 0 => PrintContent.FromPdf(stream, password),
				ContentKind.Pdf => PrintContent.FromPdf(stream),
				ContentKind.Jpeg => PrintContent.FromJpeg(stream),
				ContentKind.Png => PrintContent.FromPng(stream),
				ContentKind.Text => PrintContent.FromText(stream, encoding),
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
	/// Builds the document chosen, a sample or the template file filled from its data, as PDF: built once for each
	/// change, for both the preview and the job.
	/// </summary>
	/// <returns>The PDF.</returns>
	/// <exception cref="InvalidOperationException">The document can't be made, as <see cref="DocumentProblem"/> says.</exception>
	public byte[] BuildDocument()
	{
		return this.documentPdf ?? throw new InvalidOperationException(this.DocumentProblem ?? DemoStrings.NothingToPrint);
	}

	/// <summary>
	/// Tells the preview that the document changed, building it again first when it is one of Latiprimere.Documents'.
	/// </summary>
	/// <param name="e">The property that changed.</param>
	protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		base.OnPropertyChanged(e);

		if (e.PropertyName is nameof(this.SelectedKind) or nameof(this.SelectedDocumentSource) or nameof(this.SelectedDocumentOutput) or nameof(this.FilePath) or nameof(this.DataPath))
		{
			this.RebuildDocument();
		}

		if (e.PropertyName is not (nameof(this.DocumentProblem) or nameof(this.Placeholders)))
		{
			this.Changed?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>
	/// Builds the document again, keeping the PDF, its ZPL or ESC/POS when it is sent as that, the template's
	/// placeholders and why it can't be made.
	/// </summary>
	private void RebuildDocument()
	{
		this.documentPdf = null;
		this.documentRaw = null;
		this.RawPaper = null;
		string? placeholders = null;
		string? problem = null;

		try
		{
			if (!this.IsDocument)
			{
				return;
			}

			if (this.SelectedDocumentSource.Value is string sample)
			{
				this.Keep(DocumentSamples.Build(sample));

				return;
			}

			if (this.FilePath == null)
			{
				return;
			}

			DocumentTemplate template;

			using (FileStream file = File.OpenRead(this.FilePath))
			{
				template = DocumentTemplate.Load(file);
			}

			placeholders = string.Join(Environment.NewLine, template.Paths);
			string json = this.DataPath == null ? DocumentSamples.SampleJson : File.ReadAllText(this.DataPath);
			this.Keep(DocumentSamples.Fill(template, json));
		}
		catch (DocumentTemplateException exception)
		{
			problem = string.Join(Environment.NewLine, exception.Problems.Select(item => $"{item.Location}: {item.Message}"));
		}
		catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or ArgumentException or DocumentLayoutException or PrintException)
		{
			problem = exception.Message;
		}
		finally
		{
			this.Placeholders = placeholders;
			this.DocumentProblem = problem;
		}
	}

	/// <summary>
	/// Keeps a document as PDF, for the preview, and in the printer's own language when it is sent as that.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <exception cref="PrintException">It is sent as ZPL or ESC/POS, which needs PDFium, and there is none.</exception>
	private void Keep(Document document)
	{
		byte[] pdf = document.ToPdf();

		if (this.SelectedDocumentOutput.Value is object settings)
		{
			IPdfRasterizer renderer = this.rasterizer() ?? throw new PrintException(DemoStrings.DocumentOutputNeedsPdfium);

			this.documentRaw = DocumentOutputChoices.Write(document, settings, renderer);
			this.RawPaper = document.GetPaper();
		}

		// Kept last, so a document that can't be sent isn't previewed as though it could
		this.documentPdf = pdf;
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

	/// <summary>
	/// Asks for a JSON file to fill the template from.
	/// </summary>
	/// <returns>A task that completes once the user has chosen, or cancelled.</returns>
	[RelayCommand]
	private async Task PickDataFileAsync()
	{
		string? path = await this.dialogs.PickTemplateDataAsync();

		if (path != null)
		{
			this.DataPath = path;
		}
	}

	/// <summary>
	/// Fills the template from the sample order again, rather than the JSON file chosen.
	/// </summary>
	[RelayCommand]
	private void UseSampleData()
	{
		this.DataPath = null;
	}

	/// <summary>
	/// Saves the sample packing slip as a template, to open again or to edit.
	/// </summary>
	/// <returns>A task that completes once it is saved, or the user has cancelled.</returns>
	[RelayCommand]
	private async Task SaveSampleTemplateAsync()
	{
		string? path = await this.dialogs.PickTemplateSaveFileAsync("packing-slip" + DocumentTemplate.FileExtension);

		if (path == null)
		{
			return;
		}

		using (FileStream file = File.Create(path))
		{
			DocumentSamples.CreateTemplate().Save(file);
		}

		this.SetFile(path);
	}
}
