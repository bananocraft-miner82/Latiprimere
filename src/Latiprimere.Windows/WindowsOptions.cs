using System.Net;
using System.Net.Security;
using Latiprimere.Ipp;

namespace Latiprimere.Windows;

/// <summary>
/// Configures printing through the Windows print spooler.
/// </summary>
public sealed class WindowsOptions
{
	private int? maxRenderDpi; // Backs MaxRenderDpi; null renders at the printer's resolution
	private WindowsPdfRendering pdfRendering = WindowsPdfRendering.Raster; // Backs PdfRendering
	private WindowsQualityWithResolution qualityWithResolution = WindowsQualityWithResolution.Resolution; // Backs QualityWithResolution

	/// <summary>
	/// Gets or sets a value indicating whether a printer identifier may name any printer, including one on a print
	/// server the user hasn't connected to (<c>windows:\\server\printer</c>). Defaults to <see langword="false"/>:
	/// a name with a backslash or a comma is looked up only if Windows lists it, as a local printer or as a
	/// connection the user already made.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Looking up <c>\\server\printer</c> contacts that server, and Windows may sign in to it with the
	/// application's account, sending a response that can be relayed or cracked. A comma opens special spooler
	/// handles, such as <c>name,Job 5</c>. When identifiers can come from outside the application, such as from a
	/// web request, allowing any name would let others make it contact any host.
	/// </para>
	/// <para>
	/// Turn this on to look up printers on servers that aren't connected yet, when every identifier the application
	/// looks up is trusted. Plain local printer names work either way.
	/// </para>
	/// </remarks>
	public bool AllowAnyPrinterName { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether to send PDF jobs straight to the printer over IPP when Latiprimere knows
	/// or can find the queue's IPP printer. Defaults to <see langword="false"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A PDF sent over IPP reaches the printer as it is, instead of as a picture of each page drawn through the
	/// driver: it prints faster, with sharp text, and the job reports how it really ended. A job goes this way only
	/// when all of these hold, and otherwise through the Windows queue as before:
	/// </para>
	/// <list type="bullet">
	/// <item><description>the queue's IPP URI is in <see cref="IppPrinterUris"/>; or the queue was added by URL, so
	/// its port is named after the printer's address; or, with <see cref="FindWsdPrintersByUuid"/> on, it is on a WSD
	/// port, and its printer is found by the UUID the port records;</description></item>
	/// <item><description>the queue isn't on a print server;</description></item>
	/// <item><description>the printer says it accepts PDF, or, with a PDF rasteriser, a raster format in
	/// <see cref="IppRasterFormats"/>, which is asked at its first PDF job. A PDF it can't take is rendered and sent in
	/// the first of those it takes, at the printer's resolution limited by <see cref="MaxRenderDpi"/>;</description></item>
	/// <item><description>the job doesn't set <see cref="PrintOptions.OutputFile"/>, an
	/// <see cref="PrintOptions.InputTray"/>, or a <c>windows:</c> vendor option.</description></item>
	/// </list>
	/// <para>
	/// Such jobs bypass the Windows queue: they don't appear in its queue window, and its pause, permissions,
	/// pooling and accounting don't apply to them. Their job IDs are the printer's, and <c>ipp:</c> vendor options
	/// are sent with them. If the printer can't be reached, the job goes through the Windows queue, which holds it
	/// until the printer is back. Finding a WSD queue's printer listens on the network for up to two seconds at its
	/// first PDF job; a printer not found isn't searched for again for five minutes.
	/// </para>
	/// <para>
	/// A borderless PDF sent this way is checked against the IPP printer, which may print sizes to the edge that the
	/// driver can't, or not print some that it can. <see cref="IPrinter.GetPrintableAreaAsync"/> answers for the driver,
	/// which is right for every other job, and for PDFs when the printer can't be reached.
	/// </para>
	/// </remarks>
	public bool PrintPdfOverIpp { get; set; }

	/// <summary>
	/// Gets the IPP URIs of Windows queues, by queue name (not case-sensitive), for <see cref="PrintPdfOverIpp"/>.
	/// </summary>
	/// <remarks>
	/// Needed for queues whose port doesn't give the printer's address, such as WSD and Standard TCP/IP ports, as
	/// Latiprimere doesn't guess it. Each URI must be an absolute <c>ipp</c>, <c>ipps</c>, <c>http</c> or
	/// <c>https</c> URI, such as <c>ipp://192.168.1.20/ipp/print</c>; the print system refuses others when created.
	/// </remarks>
	public IDictionary<string, Uri> IppPrinterUris { get; } = new Dictionary<string, Uri>(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Gets or sets a value indicating whether, with <see cref="PrintPdfOverIpp"/>, a WSD queue's printer is searched
	/// for on the network by the UUID its port records, when <see cref="IppPrinterUris"/> doesn't give its URI.
	/// Defaults to <see langword="false"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The printer is searched for over mDNS at the queue's first PDF job, for two seconds, and used only if one host
	/// announces the UUID, and the printer there reports it when asked. A printer not found isn't searched for again
	/// for five minutes.
	/// </para>
	/// <para>
	/// <b>This trusts the local network.</b> A printer's UUID is no secret, as it announces it itself, and nothing in
	/// mDNS or IPP shows who sent an announcement. So a device on the network that claims the UUID while the printer is
	/// off, or answers in its place, is sent the queue's PDF jobs; over plain IPP, anyone on the network can read
	/// them. A UUID that more than one host announces is refused, which catches a device claiming it beside the
	/// printer, but not one alone. Turn this on only on a network whose devices are trusted, or with
	/// <see cref="RequireIppsForWsdPrinters"/>. On any other, give the queue's URI in <see cref="IppPrinterUris"/>,
	/// best an <c>ipps</c> one with its certificate in <see cref="IppPrinterCertificateFingerprints"/>.
	/// </para>
	/// </remarks>
	public bool FindWsdPrintersByUuid { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether a WSD queue's printer found by UUID, with
	/// <see cref="FindWsdPrintersByUuid"/>, is sent jobs only over IPPS, with no plain IPP to fall back on. Defaults
	/// to <see langword="false"/>.
	/// </summary>
	/// <remarks>
	/// The printer's certificate is then what shows it is the printer, so a device that only claims its UUID gets
	/// nothing. A certificate is trusted as for any IPPS printer: by the system, or listed in
	/// <see cref="IppTrustedCertificateFingerprints"/>; most printers' are self-signed, so list theirs there. A printer
	/// that announces no IPPS address, or whose certificate isn't trusted, has its jobs go through the queue, and the
	/// untrusted certificate's fingerprint is logged as a warning, to be pinned.
	/// </remarks>
	public bool RequireIppsForWsdPrinters { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether a WSD queue's printer that <see cref="PrintPdfOverIpp"/> has reached
	/// over IPPS may be sent jobs over plain IPP again, when its IPPS address stops working. Defaults to
	/// <see langword="false"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// By default, once such a printer has been reached over IPPS with a trusted certificate, while a certificate is
	/// pinned or <see cref="IppServerCertificateValidationCallback"/> is set, its jobs go through the queue rather than
	/// over plain IPP if its IPPS address stops answering, its certificate is no longer trusted, or it is announced
	/// with only a plain address. Any of those could be a device on the network forcing its jobs onto plain IPP, where
	/// they can be read. A printer that has never been reached over IPPS falls back either way, and whether it was is
	/// remembered while the print system lives. This works as <c>IppNetworkOptions.AllowPlainIppAfterIpps</c> does
	/// for printers printed to directly.
	/// </para>
	/// <para>
	/// Set it to <see langword="true"/> to fall back as before, for printers whose certificates change often and whose
	/// documents needn't be kept private. <see cref="RequireIppsForWsdPrinters"/> never allows plain IPP, whatever
	/// this says.
	/// </para>
	/// </remarks>
	public bool IppAllowPlainIppAfterIpps { get; set; }

	/// <summary>
	/// Gets the SHA-256 fingerprints of printer certificates to trust when <see cref="PrintPdfOverIpp"/> sends a job
	/// over IPPS (<c>ipps://</c>), in hexadecimal, with or without colons between the bytes, such as <c>3A:7F:…</c>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Printers nearly always present a certificate they made themselves, which no computer trusts, so until its
	/// certificate is trusted a queue whose printer is reached over IPPS prints through the Windows queue instead. The
	/// fingerprint is logged when that happens; check it against the one the printer's web page shows before adding
	/// it. They work as <c>IppNetworkOptions.TrustedCertificateFingerprints</c> do for printing to network printers
	/// directly.
	/// </para>
	/// <para>
	/// Once a certificate is pinned, or <see cref="IppServerCertificateValidationCallback"/> is set, a WSD queue's
	/// printer that announces an IPPS address as well is reached over IPPS, and over plain IPP only if its certificate
	/// isn't trusted or nothing answers there, and only until it has been reached over IPPS once
	/// (<see cref="IppAllowPlainIppAfterIpps"/>).
	/// </para>
	/// </remarks>
	public IList<string> IppTrustedCertificateFingerprints { get; } = new List<string>();

	/// <summary>
	/// Gets the SHA-256 fingerprints of printer certificates to trust when <see cref="PrintPdfOverIpp"/> sends a job
	/// over IPPS, only at one printer's address, by printer URI, such as <c>ipps://192.168.1.20/ipp/print</c>. They
	/// are matched by the URI's host, and work as <c>IppNetworkOptions.PrinterCertificateFingerprints</c> do.
	/// </summary>
	/// <remarks>
	/// A certificate in <see cref="IppTrustedCertificateFingerprints"/> is trusted at any address, which matters when
	/// printers of one model share a certificate made at the factory. One pinned here is refused anywhere else.
	/// </remarks>
	public IDictionary<Uri, string> IppPrinterCertificateFingerprints { get; } = new Dictionary<Uri, string>();

	/// <summary>
	/// Gets or sets the check, for <see cref="PrintPdfOverIpp"/>, of a printer's certificate that neither the system
	/// trusts nor <see cref="IppTrustedCertificateFingerprints"/> pins; or <see langword="null"/>, the default, to
	/// refuse it.
	/// </summary>
	/// <remarks>
	/// Return <see langword="true"/> only for a certificate you have checked, for example by its fingerprint: anyone
	/// able to intercept the connection could otherwise read the documents and any password.
	/// </remarks>
	public RemoteCertificateValidationCallback? IppServerCertificateValidationCallback { get; set; }

	/// <summary>
	/// Gets or sets the user name and password <see cref="PrintPdfOverIpp"/> sends to every printer over IPPS, or
	/// <see langword="null"/>, the default, to send none. <see cref="IppPrinterCredentials"/> overrides it for
	/// particular printers.
	/// </summary>
	/// <remarks>
	/// <para>
	/// They are sent with every request, as HTTP Basic authentication, and only over IPPS, never in clear text. The
	/// <see cref="NetworkCredential.Domain"/> is not used. A queue whose printer asks for a password it won't be sent,
	/// as one reached over plain IPP does, prints through the Windows queue instead.
	/// </para>
	/// <para>
	/// While they are set, a certificate the system trusts is enough only for printers in <see cref="IppPrinterUris"/>
	/// or <see cref="IppPrinterCredentials"/>: anyone on the network can announce a printer with a WSD queue's UUID at
	/// a host whose certificate a public authority issued, so a printer found that way must have its certificate
	/// pinned in <see cref="IppTrustedCertificateFingerprints"/> or accepted by
	/// <see cref="IppServerCertificateValidationCallback"/>. To keep a password to one printer, use
	/// <see cref="IppPrinterCredentials"/>.
	/// </para>
	/// </remarks>
	public NetworkCredential? IppCredentials { get; set; }

	/// <summary>
	/// Gets the user names and passwords of particular printers for <see cref="PrintPdfOverIpp"/>, by printer URI,
	/// such as <c>ipps://192.168.1.20/ipp/print</c>. They are matched by host and port, and sent only over IPPS, as
	/// <see cref="IppCredentials"/> are.
	/// </summary>
	public IDictionary<Uri, NetworkCredential> IppPrinterCredentials { get; } = new Dictionary<Uri, NetworkCredential>();

	/// <summary>
	/// Gets or sets a value indicating whether <see cref="PrintPdfOverIpp"/> may send a password-protected PDF's
	/// password to a printer reached over plain IPP. Defaults to <see langword="false"/>.
	/// </summary>
	/// <remarks>
	/// A printer that lists <c>document-password-supported</c> can be sent a PDF with its password. Over plain IPP
	/// anyone able to watch the network could read the password, so by default the PDF is rendered here and sent as
	/// raster instead, if the printer takes raster; otherwise it prints through the Windows queue. Over IPPS the
	/// password is always sent. Set this only for a network you trust: the password goes as clear text.
	/// </remarks>
	public bool IppAllowDocumentPasswordOverPlainIpp { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether <see cref="PrintPdfOverIpp"/> may send a job password, given as the
	/// <c>ipp:job-password</c> vendor option, to a printer reached over plain IPP. Defaults to <see langword="false"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A job password is the PIN that releases a job at the printer (PWG 5100.11). Over plain IPP anyone able to watch
	/// the network could read it, so by default such a job is refused with a <see cref="PrintException"/> before
	/// anything is sent. Over IPPS it is always sent. Set this only for a network you trust: the PIN goes as clear
	/// text.
	/// </para>
	/// <para>
	/// The Windows queue ignores <c>ipp:</c> keys, so it would print such a job at once for anyone to collect. A job
	/// with <c>ipp:job-password</c> that can't go to the queue's IPP printer is refused with a
	/// <see cref="PrintException"/> instead, whatever this says.
	/// </para>
	/// </remarks>
	public bool IppAllowJobPasswordOverPlainIpp { get; set; }

	/// <summary>
	/// Gets the raster formats <see cref="PrintPdfOverIpp"/> may render a PDF into for a printer that can't take PDF,
	/// in the order they're tried: by default PWG raster, then Apple raster, then PCLm, as
	/// <c>IppNetworkOptions.RasterFormats</c> has them. Empty, such a printer's PDF jobs print through its driver.
	/// </summary>
	public IList<IppRasterFormat> IppRasterFormats { get; } = new List<IppRasterFormat>
	{
		IppRasterFormat.PwgRaster,
		IppRasterFormat.AppleRaster,
		IppRasterFormat.Pclm
	};

	/// <summary>
	/// Gets or sets the highest resolution, in dots per inch, at which PDF pages are rendered before they are sent to
	/// the printer, or <see langword="null"/> to render at the printer's own resolution. Defaults to
	/// <see langword="null"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// On Windows, PDF pages are rendered to images and drawn through the printer driver. A printer at 600 DPI gets
	/// 600 DPI images, which take time and memory. Below its resolution, pages are rendered at this value and
	/// scaled up to the printer's, so jobs take less time and memory, but small text and fine lines are softer.
	/// Printing 100 A4 pages to Microsoft Print to PDF at 600 DPI took 66 seconds and 225 MiB at full resolution,
	/// and 36 seconds and 130 MiB capped at 300 DPI.
	/// </para>
	/// <para>
	/// A value at or above the printer's resolution changes nothing. Raw jobs aren't rendered, so this doesn't
	/// affect them.
	/// </para>
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
	public int? MaxRenderDpi
	{
		get
		{
			return this.maxRenderDpi;
		}

		set
		{
			// A page needs at least one dot per inch to be rendered at all
			if (value is not null)
			{
				ArgumentOutOfRangeException.ThrowIfLessThan(value.Value, 1, nameof(WindowsOptions.MaxRenderDpi));
			}

			this.maxRenderDpi = value;
		}
	}

	/// <summary>
	/// Gets or sets how PDFs, images and text are drawn through the printer's driver. Defaults to
	/// <see cref="WindowsPdfRendering.Raster"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <see cref="WindowsPdfRendering.Vector"/> draws each page as text, shapes and images rather than as a picture.
	/// Printing 100 A4 pages to Microsoft Print to PDF took 48 seconds and 63 MiB at most, against 68 seconds and
	/// 227 MiB as pictures; a label or a page of line art was a twentieth of the size. Text is drawn as outlines, so
	/// it keeps its shape at any size, but a PDF saved this way still has no text to select, and text-heavy jobs are
	/// larger. <see cref="MaxRenderDpi"/> doesn't apply to it.
	/// </para>
	/// <para>
	/// Drivers turn the drawing into what their printer takes, each its own way. A label printer's driver turns it
	/// into dots: a Zebra driver gave thinner small type with dots missing, where
	/// <see cref="WindowsPdfRendering.Raster"/> with <see cref="ColorMode.BiLevel"/> gave solid type. So keep
	/// <see cref="WindowsPdfRendering.Raster"/> for label printers, and for output that must look the same on every
	/// printer. On the vector route, a <see cref="ColorMode.Monochrome"/> or <see cref="ColorMode.BiLevel"/> page is
	/// drawn in grey, as its pixels would be, and the driver set to monochrome; <see cref="ColorMode.BiLevel"/>
	/// leaves the greys' dots to the driver.
	/// </para>
	/// <para>
	/// A page drawn as vectors can't be stopped part way: PDFium's <c>RenderTimeout</c> doesn't apply, and while a
	/// page is drawn, every other PDF in the process waits for it. Use it for PDFs from sources you trust, and keep
	/// <see cref="WindowsPdfRendering.Raster"/> for documents uploaded by others.
	/// </para>
	/// <para>
	/// PDFs sent straight to the printer over IPP (<see cref="PrintPdfOverIpp"/>) and raw jobs aren't drawn through
	/// the driver, so this doesn't affect them.
	/// </para>
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value isn't one of
	/// <see cref="WindowsPdfRendering"/>'s.</exception>
	public WindowsPdfRendering PdfRendering
	{
		get
		{
			return this.pdfRendering;
		}

		set
		{
			if (!Enum.IsDefined(value))
			{
				throw new ArgumentOutOfRangeException(nameof(WindowsOptions.PdfRendering), value, null);
			}

			this.pdfRendering = value;
		}
	}

	/// <summary>
	/// Gets or sets which setting a printer's driver is sent when a job sets both <see cref="PrintOptions.Quality"/>
	/// and <see cref="PrintOptions.Resolution"/>. Defaults to <see cref="WindowsQualityWithResolution.Resolution"/>.
	/// </summary>
	/// <remarks>
	/// A driver keeps quality and resolution in one setting of its DEVMODE, <c>dmPrintQuality</c>, which holds either
	/// a quality or a resolution, so only one can be sent. The one left out is logged, at Information. A job that sets
	/// only one is sent it, whatever this says. PDFs sent straight to the printer over IPP
	/// (<see cref="PrintPdfOverIpp"/>) are sent both.
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value isn't one of
	/// <see cref="WindowsQualityWithResolution"/>'s.</exception>
	public WindowsQualityWithResolution QualityWithResolution
	{
		get
		{
			return this.qualityWithResolution;
		}

		set
		{
			if (!Enum.IsDefined(value))
			{
				throw new ArgumentOutOfRangeException(nameof(WindowsOptions.QualityWithResolution), value, null);
			}

			this.qualityWithResolution = value;
		}
	}
}
