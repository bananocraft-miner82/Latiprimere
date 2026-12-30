using Latiprimere.Windows.Gdi;

namespace Latiprimere.Windows.Tests.Fakes;

/// <summary>
/// A GDI printer that records what it was asked to print, and reports how many pages the document had at that time.
/// </summary>
internal sealed class FakeGdiPrinter : IGdiPrinter
{
	/// <summary>Gets or sets the job ID returned by the next print.</summary>
	public int NextJobId { get; set; } = 1;

	/// <summary>Gets the last request received.</summary>
	public GdiPrintRequest? LastRequest { get; private set; }

	/// <summary>Gets the page count of the last request's document, read while it was still open.</summary>
	public int LastPageCount { get; private set; }

	/// <summary>
	/// Gets the size of the first page of the last document printed, read as it printed, as it is disposed afterwards.
	/// </summary>
	public Latiprimere.Rendering.PageSize? LastFirstPageSize { get; private set; }

	/// <summary>Records the request and returns <see cref="NextJobId"/>.</summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The job ID.</returns>
	public int PrintRasterDocument(GdiPrintRequest request, CancellationToken cancellationToken)
	{
		this.LastRequest = request;
		this.LastPageCount = request.Document.PageCount;
		this.LastFirstPageSize = request.Document.PageCount > 0 ? request.Document.GetPageSize(0) : null;

		return this.NextJobId;
	}

	/// <summary>Gets or sets what the user does in the settings window: gives the settings after, from those before, or
	/// <see langword="null"/> to cancel.</summary>
	public Func<byte[], byte[]?> ChangeSettings { get; set; } = before => before;

	/// <summary>Gets or sets the DEVMODE the settings window starts from.</summary>
	public byte[] StartingDevMode { get; set; } = [];

	/// <summary>Gets the settings the window was last shown with, the window it belonged to, and the kind of thread it was on.</summary>
	public (GdiJobSettings Settings, nint OwnerWindow, bool IsPoolThread, ApartmentState Apartment)? LastShown { get; private set; }

	/// <summary>Records the settings and does what <see cref="ChangeSettings"/> says.</summary>
	/// <param name="settings">The settings.</param>
	/// <param name="ownerWindow">The owner.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The settings before and after, or <see langword="null"/>.</returns>
	public DriverSettings? ShowSettings(GdiJobSettings settings, nint ownerWindow, CancellationToken cancellationToken)
	{
		this.LastShown = (settings, ownerWindow, Thread.CurrentThread.IsThreadPoolThread, Thread.CurrentThread.GetApartmentState());

		return this.ChangeSettings(this.StartingDevMode) is byte[] after
			? new DriverSettings(this.StartingDevMode, this.StartingDevMode, after)
			: null;
	}

	/// <summary>Gets or sets the margins <see cref="ReadMargins"/> gives.</summary>
	public PageMargins? Margins { get; set; } = new PageMargins { TopMillimeters = 3.3, BottomMillimeters = 16, LeftMillimeters = 3.3, RightMillimeters = 3.3 };

	/// <summary>Gets the papers whose margins were read: the paper ID and custom size asked for.</summary>
	public List<(short? PaperId, (short Width, short Length)? CustomPaper)> MarginReads { get; } = [];

	/// <summary>Records the paper and returns <see cref="Margins"/>.</summary>
	/// <param name="printerName">Not used.</param>
	/// <param name="paperId">The paper.</param>
	/// <param name="customPaper">The custom size.</param>
	/// <returns>The margins.</returns>
	public PageMargins? ReadMargins(string printerName, short? paperId, (short Width, short Length)? customPaper)
	{
		this.MarginReads.Add((paperId, customPaper));

		return this.Margins;
	}
}
