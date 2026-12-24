using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Ipp;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// Network printers' options on the Settings page: every property of <see cref="IppNetworkOptions"/> but the address
/// store's path, which the demo sets to its data folder.
/// </summary>
internal sealed partial class IppSectionViewModel : SectionViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="IppSectionViewModel"/> class.
	/// </summary>
	/// <param name="edited">Tells the page it was edited.</param>
	public IppSectionViewModel(Action edited)
		: base(DemoStrings.IppSectionTitle, SettingsField.Ipp, edited)
	{
		this.DiscoveryDuration = new NumberSettingViewModel(SettingsField.IppDiscoveryDuration, edited);
		this.PrinterUris = new RowListViewModel(SettingsField.IppPrinterUris, edited);
		this.ConnectTimeout = new NumberSettingViewModel(SettingsField.IppConnectTimeout, edited);
		this.UploadStallTimeout = new NumberSettingViewModel(SettingsField.IppUploadStallTimeout, edited, optional: true);
		this.BusyRetryDuration = new NumberSettingViewModel(SettingsField.IppBusyRetryDuration, edited);
		this.UserName = new TextSettingViewModel(SettingsField.IppUserName, edited);
		this.RasterFormats = new RasterFormatsViewModel(edited);
		this.MaxRenderDpi = new NumberSettingViewModel(SettingsField.IppMaxRenderDpi, edited, optional: true);
		this.Fingerprints = new RowListViewModel(SettingsField.IppFingerprints, edited);
		this.PrinterFingerprints = new RowListViewModel(SettingsField.IppPrinterFingerprints, edited);
		this.SignIn = new SignInViewModel(PrintSystemScope.IppPrinters, SettingsField.IppSignInUserName, SettingsField.IppPrinterSignIns, edited);
		this.KerberosPrincipal = new TextSettingViewModel(SettingsField.IppKerberosPrincipal, edited);
		this.Load(new IppSettings());
	}

	/// <summary>Gets or sets a value indicating whether printers that announce themselves on the network are found.</summary>
	[ObservableProperty]
	public partial bool EnableDiscovery { get; set; }

	/// <summary>Gets how long to listen for printers, in seconds.</summary>
	public NumberSettingViewModel DiscoveryDuration { get; }

	/// <summary>Gets the printers added by URI.</summary>
	public RowListViewModel PrinterUris { get; }

	/// <summary>Gets or sets a value indicating whether a printer may be asked for by any URI, not only those listed.</summary>
	[ObservableProperty]
	public partial bool AllowAnyPrinterUri { get; set; }

	/// <summary>Gets the longest a connection may take to open, in seconds.</summary>
	public NumberSettingViewModel ConnectTimeout { get; }

	/// <summary>Gets the longest a printer may stop taking a document before the job fails, in seconds: empty for no limit.</summary>
	public NumberSettingViewModel UploadStallTimeout { get; }

	/// <summary>Gets how long to keep trying a busy printer, in seconds.</summary>
	public NumberSettingViewModel BusyRetryDuration { get; }

	/// <summary>Gets the user name jobs are sent as: blank for the one signed in.</summary>
	public TextSettingViewModel UserName { get; }

	/// <summary>Gets or sets a value indicating whether a job is checked by the printer before it is sent.</summary>
	[ObservableProperty]
	public partial bool ValidateJobs { get; set; }

	/// <summary>Gets the raster formats pages may be sent in, in the order preferred.</summary>
	public RasterFormatsViewModel RasterFormats { get; }

	/// <summary>Gets the highest resolution pages are rendered at: empty for the library's default.</summary>
	public NumberSettingViewModel MaxRenderDpi { get; }

	/// <summary>Gets the fingerprints of certificates trusted at any address.</summary>
	public RowListViewModel Fingerprints { get; }

	/// <summary>Gets the fingerprints of certificates trusted at one printer's address: each its URI and fingerprint.</summary>
	public RowListViewModel PrinterFingerprints { get; }

	/// <summary>Gets or sets a value indicating whether only encrypted connections are made.</summary>
	[ObservableProperty]
	public partial bool RequireEncryption { get; set; }

	/// <summary>Gets or sets a value indicating whether a printer reached over IPPS may later be reached unencrypted.</summary>
	[ObservableProperty]
	public partial bool AllowPlainIppAfterIpps { get; set; }

	/// <summary>Gets or sets a value indicating whether a document's password may be sent unencrypted.</summary>
	[ObservableProperty]
	public partial bool AllowDocumentPasswordOverPlainIpp { get; set; }

	/// <summary>Gets or sets a value indicating whether a remembered address is used for a printer that gave no UUID.</summary>
	[ObservableProperty]
	public partial bool AllowRememberedAddressWithoutUuid { get; set; }

	/// <summary>Gets signing in to printers.</summary>
	public SignInViewModel SignIn { get; }

	/// <summary>Gets or sets a value indicating whether a Kerberos ticket goes with every request over IPPS.</summary>
	[ObservableProperty]
	public partial bool UseKerberos { get; set; }

	/// <summary>Gets every printer's Kerberos principal: blank for <c>HTTP/</c> and each one's host name.</summary>
	public TextSettingViewModel KerberosPrincipal { get; }

	/// <summary>
	/// Shows saved settings.
	/// </summary>
	/// <param name="settings">The settings.</param>
	public void Load(IppSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		this.EnableDiscovery = settings.EnableDiscovery;
		this.DiscoveryDuration.LoadSeconds(settings.DiscoveryDuration);
		this.PrinterUris.Load(settings.PrinterUris);
		this.AllowAnyPrinterUri = settings.AllowAnyPrinterUri;
		this.ConnectTimeout.LoadSeconds(settings.ConnectTimeout);
		this.UploadStallTimeout.LoadSeconds(settings.UploadStallTimeout);
		this.BusyRetryDuration.LoadSeconds(settings.BusyRetryDuration);
		this.UserName.Load(settings.UserName);
		this.ValidateJobs = settings.ValidateJobs;
		this.RasterFormats.Load(settings.RasterFormats);
		this.MaxRenderDpi.Load(settings.MaxRenderDpi);
		this.Fingerprints.Load(settings.TrustedCertificateFingerprints);
		this.PrinterFingerprints.Load(settings.PrinterCertificateFingerprints.Select(printer => (printer.PrinterUri, printer.Fingerprint)));
		this.RequireEncryption = settings.RequireEncryption;
		this.AllowPlainIppAfterIpps = settings.AllowPlainIppAfterIpps;
		this.AllowDocumentPasswordOverPlainIpp = settings.AllowDocumentPasswordOverPlainIpp;
		this.AllowRememberedAddressWithoutUuid = settings.AllowRememberedAddressWithoutUuid;
		this.SignIn.Load(settings.SignInUserName, settings.PrinterSignIns);
		this.UseKerberos = settings.UseKerberos;
		this.KerberosPrincipal.Load(settings.KerberosPrincipal);
	}

	/// <summary>
	/// Reads the settings as edited.
	/// </summary>
	/// <param name="check">Where to record what can't be read.</param>
	/// <returns>The settings.</returns>
	public IppSettings Read(OptionsCheck check)
	{
		IppSettings defaults = new IppSettings();

		return new IppSettings
		{
			EnableDiscovery = this.EnableDiscovery,
			DiscoveryDuration = this.DiscoveryDuration.ReadSeconds(check, defaults.DiscoveryDuration),
			PrinterUris = SectionViewModel.ReadValues(this.PrinterUris),
			AllowAnyPrinterUri = this.AllowAnyPrinterUri,
			ConnectTimeout = this.ConnectTimeout.ReadSeconds(check, defaults.ConnectTimeout),
			UploadStallTimeout = this.UploadStallTimeout.ReadSeconds(check, defaults.UploadStallTimeout),
			BusyRetryDuration = this.BusyRetryDuration.ReadSeconds(check, defaults.BusyRetryDuration),
			UserName = this.UserName.Value,
			ValidateJobs = this.ValidateJobs,
			RasterFormats = this.RasterFormats.Read(),
			MaxRenderDpi = (int?)this.MaxRenderDpi.ReadWhole(check, int.MaxValue),
			TrustedCertificateFingerprints = SectionViewModel.ReadValues(this.Fingerprints),
			PrinterCertificateFingerprints = [.. this.PrinterFingerprints.Rows.Select(row => new PrinterFingerprint { PrinterUri = row.First.Trim(), Fingerprint = row.Second.Trim() })],
			RequireEncryption = this.RequireEncryption,
			AllowPlainIppAfterIpps = this.AllowPlainIppAfterIpps,
			AllowDocumentPasswordOverPlainIpp = this.AllowDocumentPasswordOverPlainIpp,
			AllowRememberedAddressWithoutUuid = this.AllowRememberedAddressWithoutUuid,
			SignInUserName = this.SignIn.UserName.Value,
			UseKerberos = this.UseKerberos,
			KerberosPrincipal = this.KerberosPrincipal.Value,
			PrinterSignIns = this.SignIn.ReadPrinterSignIns()
		};
	}

	/// <inheritdoc/>
	public override void ShowErrors(IReadOnlyDictionary<string, string> errors, ISet<string> shown)
	{
		base.ShowErrors(errors, shown);
		SectionViewModel.Show(errors, shown, this.DiscoveryDuration);
		this.PrinterUris.ShowErrors(errors, shown);
		SectionViewModel.Show(errors, shown, this.ConnectTimeout);
		SectionViewModel.Show(errors, shown, this.UploadStallTimeout);
		SectionViewModel.Show(errors, shown, this.BusyRetryDuration);
		SectionViewModel.Show(errors, shown, this.UserName);
		SectionViewModel.Show(errors, shown, this.MaxRenderDpi);
		this.Fingerprints.ShowErrors(errors, shown);
		this.PrinterFingerprints.ShowErrors(errors, shown);
		this.SignIn.ShowErrors(errors, shown);
		SectionViewModel.Show(errors, shown, this.KerberosPrincipal);
	}

	/// <inheritdoc/>
	protected override void LoadDefaults()
	{
		this.Load(new IppSettings());
	}
}
