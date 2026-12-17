using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Windows;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// The Windows spooler's options on the Settings page: every property of <see cref="WindowsOptions"/>, those for
/// sending PDFs over IPP among them.
/// </summary>
internal sealed partial class WindowsSectionViewModel : SectionViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="WindowsSectionViewModel"/> class.
	/// </summary>
	/// <param name="edited">Tells the page it was edited.</param>
	public WindowsSectionViewModel(Action edited)
		: base(DemoStrings.WindowsSectionTitle, SettingsField.Windows, edited)
	{
		this.QueueUris = new RowListViewModel(SettingsField.WindowsQueueUris, edited);
		this.Fingerprints = new RowListViewModel(SettingsField.WindowsFingerprints, edited);
		this.PrinterFingerprints = new RowListViewModel(SettingsField.WindowsPrinterFingerprints, edited);
		this.SignIn = new SignInViewModel(PrintSystemScope.WindowsIpp, SettingsField.WindowsSignInUserName, SettingsField.WindowsPrinterSignIns, edited);
		this.RasterFormats = new RasterFormatsViewModel(edited);
		this.MaxRenderDpi = new NumberSettingViewModel(SettingsField.WindowsMaxRenderDpi, edited, optional: true);
		this.Load(new WindowsSettings());
	}

	/// <summary>Gets or sets a value indicating whether a printer may be asked for by a name the listing didn't give.</summary>
	[ObservableProperty]
	public partial bool AllowAnyPrinterName { get; set; }

	/// <summary>Gets or sets a value indicating whether PDFs go to printers that take them over IPP, not the spooler.</summary>
	[ObservableProperty]
	public partial bool PrintPdfOverIpp { get; set; }

	/// <summary>Gets the queues' IPP URIs, where the spooler doesn't give them: each a queue's name and its URI.</summary>
	public RowListViewModel QueueUris { get; }

	/// <summary>Gets or sets a value indicating whether a WSD queue's printer is searched for on the network by UUID.</summary>
	[ObservableProperty]
	public partial bool FindWsdPrintersByUuid { get; set; }

	/// <summary>Gets or sets a value indicating whether a WSD queue's printer found by UUID is sent PDFs only over IPPS.</summary>
	[ObservableProperty]
	public partial bool RequireIppsForWsdPrinters { get; set; }

	/// <summary>Gets the fingerprints of certificates trusted at any address, for PDFs over IPP.</summary>
	public RowListViewModel Fingerprints { get; }

	/// <summary>Gets the fingerprints of certificates trusted at one printer's address: each its URI and fingerprint.</summary>
	public RowListViewModel PrinterFingerprints { get; }

	/// <summary>Gets signing in to printers, for PDFs over IPP.</summary>
	public SignInViewModel SignIn { get; }

	/// <summary>Gets or sets a value indicating whether a document's password may be sent unencrypted over IPP.</summary>
	[ObservableProperty]
	public partial bool AllowDocumentPasswordOverPlainIpp { get; set; }

	/// <summary>Gets the raster formats PDFs may be sent in over IPP, in the order preferred.</summary>
	public RasterFormatsViewModel RasterFormats { get; }

	/// <summary>Gets the highest resolution pages are rendered at: empty for the library's default.</summary>
	public NumberSettingViewModel MaxRenderDpi { get; }

	/// <summary>Gets the ways pages can be drawn through the driver, for the drop-down.</summary>
	public static IReadOnlyList<WindowsPdfRendering> PdfRenderings { get; } = Enum.GetValues<WindowsPdfRendering>();

	/// <summary>Gets or sets how PDFs, images and text are drawn through the driver: as pictures or as vectors.</summary>
	[ObservableProperty]
	public partial WindowsPdfRendering PdfRendering { get; set; }

	/// <summary>
	/// Shows saved settings.
	/// </summary>
	/// <param name="settings">The settings.</param>
	public void Load(WindowsSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		this.AllowAnyPrinterName = settings.AllowAnyPrinterName;
		this.PrintPdfOverIpp = settings.PrintPdfOverIpp;
		this.QueueUris.Load(settings.IppPrinterUris.Select(queue => (queue.QueueName, queue.PrinterUri)));
		this.FindWsdPrintersByUuid = settings.FindWsdPrintersByUuid;
		this.RequireIppsForWsdPrinters = settings.RequireIppsForWsdPrinters;
		this.Fingerprints.Load(settings.IppTrustedCertificateFingerprints);
		this.PrinterFingerprints.Load(settings.IppPrinterCertificateFingerprints.Select(printer => (printer.PrinterUri, printer.Fingerprint)));
		this.SignIn.Load(settings.IppSignInUserName, settings.IppPrinterSignIns);
		this.AllowDocumentPasswordOverPlainIpp = settings.IppAllowDocumentPasswordOverPlainIpp;
		this.RasterFormats.Load(settings.IppRasterFormats);
		this.MaxRenderDpi.Load(settings.MaxRenderDpi);
		this.PdfRendering = settings.PdfRendering;
	}

	/// <summary>
	/// Reads the settings as edited.
	/// </summary>
	/// <param name="check">Where to record what can't be read.</param>
	/// <returns>The settings.</returns>
	public WindowsSettings Read(OptionsCheck check)
	{
		return new WindowsSettings
		{
			AllowAnyPrinterName = this.AllowAnyPrinterName,
			PrintPdfOverIpp = this.PrintPdfOverIpp,
			IppPrinterUris = [.. this.QueueUris.Rows.Select(row => new QueueUri { QueueName = row.First.Trim(), PrinterUri = row.Second.Trim() })],
			FindWsdPrintersByUuid = this.FindWsdPrintersByUuid,
			RequireIppsForWsdPrinters = this.RequireIppsForWsdPrinters,
			IppTrustedCertificateFingerprints = SectionViewModel.ReadValues(this.Fingerprints),
			IppPrinterCertificateFingerprints = [.. this.PrinterFingerprints.Rows.Select(row => new PrinterFingerprint { PrinterUri = row.First.Trim(), Fingerprint = row.Second.Trim() })],
			IppSignInUserName = this.SignIn.UserName.Value,
			IppPrinterSignIns = this.SignIn.ReadPrinterSignIns(),
			IppAllowDocumentPasswordOverPlainIpp = this.AllowDocumentPasswordOverPlainIpp,
			IppRasterFormats = this.RasterFormats.Read(),
			MaxRenderDpi = (int?)this.MaxRenderDpi.ReadWhole(check, int.MaxValue),
			PdfRendering = this.PdfRendering,
		};
	}

	/// <inheritdoc/>
	public override void ShowErrors(IReadOnlyDictionary<string, string> errors, ISet<string> shown)
	{
		base.ShowErrors(errors, shown);
		this.QueueUris.ShowErrors(errors, shown);
		this.Fingerprints.ShowErrors(errors, shown);
		this.PrinterFingerprints.ShowErrors(errors, shown);
		this.SignIn.ShowErrors(errors, shown);
		SectionViewModel.Show(errors, shown, this.MaxRenderDpi);
	}

	/// <inheritdoc/>
	protected override void LoadDefaults()
	{
		this.Load(new WindowsSettings());
	}
}
