using Avalonia.Controls;
using Avalonia.Threading;
using Latiprimere.Scanning.Dialogs.Avalonia.Resources;
using Latiprimere.Scanning.Dialogs.Avalonia.Scans;
using Latiprimere.Scanning.Dialogs.Avalonia.Views;

namespace Latiprimere.Scanning.Dialogs.Avalonia;

/// <summary>
/// A scan dialog, the same on Windows, Linux and macOS: every scanner Latiprimere finds, the settings each one has, and
/// the pages, which the user can turn, delete and put in order before the app gets them (ADR 0099).
/// </summary>
/// <remarks>
/// <para>
/// The user can scan as often as they want, so several sheets laid on the glass one by one become one document. If a scan
/// fails, as when paper jams, the pages before it stay, and they can scan the rest.
/// </para>
/// <para>
/// Keep one and use it again: until the app closes, it remembers the scanners found, the scanner used last and its
/// settings. It writes nothing to disk, and never keeps a page. To start from the same scanner after a restart, store
/// <see cref="ScannerId"/> and set it again.
/// </para>
/// <para>
/// Use it from the UI thread. Passwords and trusted certificates are set where the app registers its scan systems; the
/// dialog says when one is missing, and doesn't ask for it.
/// </para>
/// </remarks>
public sealed class ScanDialog
{
	/// <summary>Where the scanners are found.</summary>
	private readonly IScannerCatalog catalog;

	/// <summary>What is kept from one time to the next.</summary>
	private readonly ScanDialogMemory memory = new ScanDialogMemory();

	/// <summary>Whether the dialog is open.</summary>
	private bool isOpen;

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanDialog"/> class.
	/// </summary>
	/// <param name="catalog">Where the scanners are found.</param>
	/// <exception cref="ArgumentNullException"><paramref name="catalog"/> is <see langword="null"/>.</exception>
	public ScanDialog(IScannerCatalog catalog)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		this.catalog = catalog;
	}

	/// <summary>
	/// Gets or sets the ID of the scanner to start from, or <see langword="null"/> to let the user choose, or take the only
	/// one there is. After the user is done, it is the scanner that was chosen then.
	/// </summary>
	public string? ScannerId
	{
		get
		{
			return this.memory.ScannerId;
		}
		set
		{
			this.memory.ScannerId = string.IsNullOrWhiteSpace(value) ? null : value;
		}
	}

	/// <summary>
	/// Gets or sets the settings to start from. The user can change them, and one the scanner hasn't got becomes the nearest
	/// it has. Setting it forgets what the user chose before.
	/// </summary>
	/// <remarks>
	/// Without a <see cref="ScanOptions.MediaSize"/>, the paper starts as A4, or as Letter in the countries that use it. The
	/// pages are always JPEGs, whatever <see cref="ScanOptions.Format"/> says. <see cref="ScanOptions.MaxDocumentBytes"/>
	/// limits each page. With <see cref="ScanOptions.Duplex"/> and a feeder that does one side at a time, the user is led
	/// through two passes, and your app gets the pages in order.
	/// </remarks>
	/// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
	public ScanOptions Options
	{
		get;
		set
		{
			ArgumentNullException.ThrowIfNull(value);

			field = value;
			this.memory.Choices = null;
		}
	} = ScanOptions.Default;

	/// <summary>
	/// Gets or sets the most the pages may take together, in bytes: 512 MiB by default. A scan that would go over it is
	/// stopped, the pages before that are kept, and the user is told. Pages the user adjusted count as they are then.
	/// </summary>
	/// <remarks>The pages are in memory, as the scanner sent them. A colour A4 page at 300 dpi is often 0.5 to 2 MB. While
	/// adjusted pages are made, once the user is done, both the old and the new ones are.</remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
	public long MaxTotalBytes
	{
		get;
		set
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);

			field = value;
		}
	} = ScanDialogSetup.DefaultMaxTotalBytes;

	/// <summary>
	/// Gets or sets what is on the buttons under a page, which turn, adjust, move and delete it: icons by default, or words.
	/// It counts from the next time the dialog opens.
	/// </summary>
	/// <remarks>Words can be the better choice for people who scan now and then, or on a touch screen, where a tooltip can't be
	/// seen by pointing at an icon.</remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value isn't one of <see cref="PageButtonStyle"/>.</exception>
	public PageButtonStyle PageButtons
	{
		get;
		set
		{
			if (value is not (PageButtonStyle.Icons or PageButtonStyle.Text))
			{
				throw new ArgumentOutOfRangeException(nameof(value), value, null);
			}

			field = value;
		}
	}

	/// <summary>
	/// Shows the dialog, and gives the pages the user scanned.
	/// </summary>
	/// <param name="owner">The window it belongs to, which can't be used while it is open.</param>
	/// <param name="cancellationToken">Stops the scanner and closes the dialog, without asking the user about the pages
	/// they have.</param>
	/// <returns>The pages, at least one, to dispose when finished with them; or <see langword="null"/> if the user
	/// cancelled.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="owner"/> is <see langword="null"/>.</exception>
	/// <exception cref="InvalidOperationException">This dialog is already open.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled before the user was
	/// done.</exception>
	public async Task<ScannedPages?> ScanAsync(Window owner, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(owner);
		cancellationToken.ThrowIfCancellationRequested();

		if (this.isOpen)
		{
			throw new InvalidOperationException(ScanDialogStrings.AlreadyOpen);
		}

		ScanDialogModel model = new ScanDialogModel(new ScanDialogSetup
		{
			Catalog       = this.catalog,
			Maker         = new PageMaker(),
			Options       = this.Options,
			MaxTotalBytes = this.MaxTotalBytes,
			Memory        = this.memory
		});

		this.isOpen = true;

		try
		{
			ScanDialogWindow window = new ScanDialogWindow(model, this.PageButtons);

			if (owner.Screens.ScreenFromWindow(owner) is { } screen)
			{
				window.LimitTo(screen.WorkingArea.Size.ToSize(owner.DesktopScaling));
			}

			CancellationTokenRegistration registration = cancellationToken.Register(() => Dispatcher.UIThread.Post(model.AbandonForApp));

			await using (registration.ConfigureAwait(true))
			{
				await window.ShowDialog(owner).ConfigureAwait(true);
			}

			// The window may be closed over a scan, as when the app closes, and the scanner should still be stopped
			await model.Scanning.ConfigureAwait(true);
		}
		finally
		{
			this.isOpen = false;
		}

		if (model.Result is null)
		{
			cancellationToken.ThrowIfCancellationRequested();
		}

		return model.Result;
	}
}
