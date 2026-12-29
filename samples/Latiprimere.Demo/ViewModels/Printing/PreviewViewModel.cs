using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Resources;
using Latiprimere.Dialogs.Avalonia;
using Latiprimere.Preview;
using Latiprimere.Rendering;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// The Print tab's Preview: what Latiprimere's <see cref="PrintPreviewView"/> shows, the pages as they would print with
/// the options chosen (ADR 0096, D6). Raw data, which only the printer can lay out, is shown as text instead.
/// </summary>
internal sealed partial class PreviewViewModel : ObservableObject
{
	/// <summary>The most raw data shown as text.</summary>
	public const int MaxRawBytes = 4096;

	private const byte LineFeed = 0x0A;                    // Kept as a line break when raw data is shown
	private const byte CarriageReturn = 0x0D;              // Left out when raw data is shown

	private readonly Func<IPdfRasterizer?> rasterizer;    // Latiprimere's rasteriser, or null without PDFium
	private IPdfRasterizer? drawnWith;                     // The rasteriser the renderer was made with

	/// <summary>
	/// Initialises a new instance of the <see cref="PreviewViewModel"/> class.
	/// </summary>
	/// <param name="rasterizer">Gives Latiprimere's rasteriser, or null when PDFium is turned off.</param>
	public PreviewViewModel(Func<IPdfRasterizer?> rasterizer)
	{
		ArgumentNullException.ThrowIfNull(rasterizer);

		this.rasterizer = rasterizer;
	}

	/// <summary>Gets what draws the pages, or null until there is a document to draw.</summary>
	[ObservableProperty]
	public partial PrintPreview? Renderer { get; private set; }

	/// <summary>Gets the document whose pages are shown, or null when there is none, or it is shown as text.</summary>
	[ObservableProperty]
	public partial PrintSource? Source { get; private set; }

	/// <summary>Gets the printer, for its default paper and its margins, or null for a document with paper of its own.</summary>
	[ObservableProperty]
	public partial IPrinter? Printer { get; private set; }

	/// <summary>Gets the job's options.</summary>
	[ObservableProperty]
	public partial PrintOptions Options { get; private set; } = PrintOptions.Default;

	/// <summary>Gets why there is no preview, such as there being no PDFium, or null.</summary>
	[ObservableProperty]
	public partial string? Message { get; private set; }

	/// <summary>Gets a remark about the preview, such as raw data's being shown as text, or null.</summary>
	[ObservableProperty]
	public partial string? Note { get; private set; }

	/// <summary>Gets raw data, shown as text with its control characters escaped, or null.</summary>
	[ObservableProperty]
	public partial string? RawText { get; private set; }

	/// <summary>
	/// Sets the job the document is shown for. The page shown stays.
	/// </summary>
	/// <param name="printer">The printer, or null for paper with no margins of its own.</param>
	/// <param name="options">The options chosen.</param>
	public void UseJob(IPrinter? printer, PrintOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		this.Printer = printer;
		this.Options = options;
	}

	/// <summary>
	/// Shows another document, from its first page.
	/// </summary>
	/// <param name="document">The document, or null for none.</param>
	/// <param name="cancellationToken">Cancelled when another is asked for, or the tab closes.</param>
	/// <returns>A task that completes once it is given to the view, which draws it, or shown as text.</returns>
	public async Task OpenAsync(JobDocumentViewModel? document, CancellationToken cancellationToken)
	{
		this.Source = null;
		this.Message = null;
		this.Note = null;
		this.RawText = null;

		if (document == null)
		{
			return;
		}

		if (document.Format == DocumentFormat.Raw)
		{
			// The printer's own language, which only the printer can lay out
			try
			{
				this.RawText = PreviewViewModel.Escape(await PreviewViewModel.ReadAsync(document, PreviewViewModel.MaxRawBytes, cancellationToken));
				this.Note = DemoStrings.PreviewRaw;
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				this.Message = exception.Message;
			}

			return;
		}

		if (this.rasterizer() is not IPdfRasterizer pdf)
		{
			// Images and text are laid out as PDF, as they print, so every preview needs the renderer
			this.Message = DemoStrings.PreviewNeedsPdfium;

			return;
		}

		if (!ReferenceEquals(pdf, this.drawnWith))
		{
			this.drawnWith = pdf;
			this.Renderer = new PrintPreview(pdf);
		}

		this.Source = document.ToSource();
	}

	/// <summary>
	/// Reads at most so many bytes of a document.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="limit">The most to read.</param>
	/// <param name="cancellationToken">Cancels reading.</param>
	/// <returns>The bytes read.</returns>
	private static async Task<byte[]> ReadAsync(JobDocumentViewModel document, int limit, CancellationToken cancellationToken)
	{
		using OpenedContent opened = document.Open();
		Stream stream = opened.Content.Content;
		byte[] buffer = new byte[limit];
		int total = 0;
		int read;

		while (total < limit && (read = await stream.ReadAsync(buffer.AsMemory(total, limit - total), cancellationToken)) > 0)
		{
			total += read;
		}

		return buffer[..total];
	}

	/// <summary>
	/// Shows raw data as text: printable characters and line breaks as they are, every other byte as its value in
	/// angle brackets, such as <c>&lt;1B&gt;</c> for ESC.
	/// </summary>
	/// <param name="bytes">The data.</param>
	/// <returns>The text.</returns>
	private static string Escape(byte[] bytes)
	{
		StringBuilder text = new StringBuilder();

		foreach (byte value in bytes)
		{
			if (value is (>= 0x20 and < 0x7F) or PreviewViewModel.LineFeed)
			{
				text.Append((char)value);
			}
			else if (value != PreviewViewModel.CarriageReturn)
			{
				text.Append('<').Append(value.ToString("X2", System.Globalization.CultureInfo.InvariantCulture)).Append('>');
			}
		}

		return text.ToString();
	}
}
