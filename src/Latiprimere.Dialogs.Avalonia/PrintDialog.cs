using Avalonia.Controls;
using Avalonia.Threading;
using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Printing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Preview;

namespace Latiprimere.Dialogs.Avalonia;

/// <summary>
/// A print dialog, the same on Windows, Linux and macOS: every printer Latiprimere finds, the settings each one has, and
/// a preview of the pages (ADR 0096).
/// </summary>
/// <remarks>
/// <para>
/// Keep one and use it again: until the app closes, it remembers the printers found, the printer used last and what was
/// chosen, except the pages, the copies, the PIN and what was chosen in the settings window of the printer's driver. It
/// writes nothing to disk. To start from the same printer after a restart, store <see cref="PrinterId"/> and set it
/// again.
/// </para>
/// <para>
/// Use it from the UI thread. User names, passwords and trusted certificates are set where the app registers its print
/// systems; the dialog says when one is missing, and doesn't ask for it.
/// </para>
/// </remarks>
public sealed class PrintDialog
{
	/// <summary>Where the printers are found.</summary>
	private readonly IPrinterCatalog catalog;

	/// <summary>Draws the pages, or <see langword="null"/> for a dialog without a preview.</summary>
	private readonly PrintPreview? preview;

	/// <summary>What is kept from one time to the next.</summary>
	private readonly DialogMemory memory = new DialogMemory();

	/// <summary>Whether the dialog is open.</summary>
	private bool isOpen;

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintDialog"/> class.
	/// </summary>
	/// <param name="catalog">Where the printers are found.</param>
	/// <param name="preview">Draws the pages, or <see langword="null"/> for a dialog without a preview.</param>
	/// <exception cref="ArgumentNullException"><paramref name="catalog"/> is <see langword="null"/>.</exception>
	public PrintDialog(IPrinterCatalog catalog, PrintPreview? preview = null)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		this.catalog = catalog;
		this.preview = preview;
	}

	/// <summary>Gets or sets the job's name, such as "Invoice 1042", or <see langword="null"/> for the one in
	/// <see cref="Options"/>.</summary>
	public string? JobName { get; set; }

	/// <summary>
	/// Gets or sets the ID of the printer to start from, or <see langword="null"/> for the default printer. After the user
	/// has printed or chosen, it is the printer they used; after they have saved a PDF, the one that was shown.
	/// </summary>
	public string? PrinterId
	{
		get
		{
			return this.memory.PrinterId;
		}
		set
		{
			this.memory.PrinterId = string.IsNullOrWhiteSpace(value) ? null : value;
		}
	}

	/// <summary>
	/// Gets or sets the settings to start from. Setting it forgets what the user chose before.
	/// </summary>
	/// <remarks>
	/// A setting that isn't in <see cref="OfferedOptions"/> is used as it is, unseen, and a printer that can't apply it
	/// refuses the job. One that is offered goes back to the printer's default where the printer can't do it, and the user
	/// is told.
	/// </remarks>
	/// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
	public PrintOptions Options
	{
		get;
		set
		{
			ArgumentNullException.ThrowIfNull(value);

			field = value;
			this.memory.ForgetChoices();
		}
	} = PrintOptions.Default;

	/// <summary>
	/// Gets or sets the settings the user can choose, where the printer has them. Without a value of your own, these are the
	/// usual ones: not the office settings, such as a PIN or an account, a label printer's, or the printer's own
	/// (<see cref="PrintOptionKinds.VendorOptions"/>). Setting it forgets what the user chose before.
	/// </summary>
	/// <remarks>
	/// <see cref="PrintOptionKinds.JobName"/> and <see cref="PrintOptionKinds.OutputFile"/> are never shown. A later version
	/// may add to the usual ones; give a value of your own to keep to the same.
	/// </remarks>
	public PrintOptionKinds OfferedOptions
	{
		get;
		set
		{
			field = value;
			this.memory.ForgetChoices();
		}
	} = OptionGroups.Usual;

	/// <summary>
	/// Gets or sets a value indicating whether the user can open the settings window of the printer's driver, where it has
	/// one, as on Windows. <see langword="true"/> by default. Set it to <see langword="false"/> in an app that limits what
	/// the user can change, as that window has everything the driver can do.
	/// </summary>
	/// <remarks>
	/// What the user changes there is shown in the dialog where it has the setting too. A setting the app gives and doesn't
	/// offer stays as the app gives it. A job with the driver's settings always goes through the Windows queue, so a PIN
	/// and the other office settings can't be used with them, and the dialog says so.
	/// </remarks>
	public bool OffersPrinterSettings { get; set; } = true;

	/// <summary>
	/// Gets or sets a value indicating whether the user can save the document as a PDF instead of printing it, also
	/// without a printer. <see langword="true"/> by default. Set it to <see langword="false"/> in an app whose documents
	/// shouldn't leave it as files, or that insists on settings, as a file can be made without them. A user with a printer
	/// that makes PDFs can still print to it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A PDF is saved as it is, with its links, signature and password. An image or text is saved with all its pages, on the
	/// paper shown in the dialog. A document from <see cref="PrintSource.Create"/> is made for that paper too, with
	/// <see cref="PrintOptions.Default"/> but for the paper and the job's name. Raw data can't be saved, and
	/// <see cref="ChooseAsync"/> never offers it.
	/// </para>
	/// <para>
	/// The button's menu saves it with the print settings chosen instead, as the preview shows it: only the pages chosen,
	/// several to a sheet, or in grey. That needs a printer, and a preview whose rasteriser is an
	/// <see cref="Latiprimere.Rendering.IPdfComposer"/>, as <c>PdfiumRasterizer</c> is. The new file has no links,
	/// bookmarks, title or accessibility tags, and it can't be made of a PDF with a password.
	/// </para>
	/// </remarks>
	public bool OffersSaveAsPdf { get; set; } = true;

	/// <summary>
	/// Shows the dialog and prints the document, or saves it as a PDF if the user chooses that
	/// (<see cref="OffersSaveAsPdf"/>). It stays open until the job is sent or saved, so if that fails the user can change
	/// something and try again.
	/// </summary>
	/// <param name="owner">The window it belongs to, which can't be used while it is open.</param>
	/// <param name="source">The document.</param>
	/// <param name="cancellationToken">Closes the dialog, as if the user had cancelled it.</param>
	/// <returns>The job, to follow it with; or <see langword="null"/> if the user cancelled.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="owner"/> or <paramref name="source"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="InvalidOperationException">This dialog is already open.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled before the job was
	/// sent.</exception>
	/// <remarks>
	/// Cancelling while the job is being sent stops it where that is still possible. If the printer has already taken the
	/// job, it is asked to cancel it; if it can't, the job is returned, as it prints. On a printer that has no queue, such
	/// as one on port 9100, or that prints as the data arrives, some pages may print.
	/// <para>
	/// A saved PDF is a job that is <see cref="PrintJobState.Completed"/> from the start. Its
	/// <see cref="IPrintJob.GetFeature{T}"/> gives a <see cref="SavedPdf"/>, with the file's name, and no catalog has its
	/// <see cref="IPrintJob.PrinterId"/>.
	/// </para>
	/// </remarks>
	public async Task<IPrintJob?> PrintAsync(Window owner, PrintSource source, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(owner);
		ArgumentNullException.ThrowIfNull(source);

		PrintDialogModel model = await this.ShowAsync(owner, source, true, cancellationToken).ConfigureAwait(true);

		if (model.Job is null)
		{
			cancellationToken.ThrowIfCancellationRequested();
		}

		return model.Job;
	}

	/// <summary>
	/// Shows the dialog and gives what the user chose, without printing, so the app can, or can queue the job. Take the
	/// document from <see cref="PrintChoice.OpenDocumentAsync"/>, as the preview has read it once already.
	/// </summary>
	/// <param name="owner">The window it belongs to, which can't be used while it is open.</param>
	/// <param name="source">The document, for the preview and the settings that suit it; or <see langword="null"/> for a
	/// dialog without one.</param>
	/// <param name="cancellationToken">Closes the dialog, as if the user had cancelled it.</param>
	/// <returns>The printer and options, or <see langword="null"/> if the user cancelled.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="owner"/> is <see langword="null"/>.</exception>
	/// <exception cref="InvalidOperationException">This dialog is already open.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled before the user
	/// chose.</exception>
	public async Task<PrintChoice?> ChooseAsync(Window owner, PrintSource? source = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(owner);

		PrintDialogModel model = await this.ShowAsync(owner, source, false, cancellationToken).ConfigureAwait(true);

		if (model.Choice is null)
		{
			cancellationToken.ThrowIfCancellationRequested();
		}

		return model.Choice;
	}

	/// <summary>
	/// Shows the dialog until it is done.
	/// </summary>
	/// <param name="owner">The window it belongs to.</param>
	/// <param name="source">The document, or <see langword="null"/>.</param>
	/// <param name="isPrinting">Whether it prints.</param>
	/// <param name="cancellationToken">Closes it.</param>
	/// <returns>The dialog's model, with what became of it.</returns>
	private async Task<PrintDialogModel> ShowAsync(Window owner, PrintSource? source, bool isPrinting, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		if (this.isOpen)
		{
			throw new InvalidOperationException(DialogStrings.AlreadyOpen);
		}

		PrintDialogModel model = new PrintDialogModel(new PrintDialogSetup
		{
			Catalog = this.catalog,
			Source = source,
			IsPrinting = isPrinting,
			Options = this.Options with { JobName = this.JobName ?? this.Options.JobName },
			Offered = this.OfferedOptions,
			OffersPrinterSettings = this.OffersPrinterSettings,
			OffersSaveAsPdf = this.OffersSaveAsPdf,
			Preview = this.preview,
			Memory = this.memory
		});

		this.isOpen = true;

		try
		{
			PrintDialogWindow window = new PrintDialogWindow(model, source, this.preview);

			if (owner.Screens.ScreenFromWindow(owner) is { } screen)
			{
				window.LimitTo(screen.WorkingArea.Size.ToSize(owner.DesktopScaling));
			}

			CancellationTokenRegistration registration = cancellationToken.Register(() => Dispatcher.UIThread.Post(model.AbandonForApp));

			await using (registration.ConfigureAwait(true))
			{
				await window.ShowDialog(owner).ConfigureAwait(true);
			}

			// The window may be closed over a job still being sent, as when the app closes
			await model.Sending.ConfigureAwait(true);
			await model.Saving.ConfigureAwait(true);

			// The app may dispose its document, or read it, as soon as this returns
			await window.Previewing.ConfigureAwait(true);
		}
		finally
		{
			this.isOpen = false;
		}

		return model;
	}
}
