using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Cups;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// CUPS's options on the Settings page: every property of <see cref="CupsOptions"/>, its certificate check made from
/// the fingerprints trusted (ADR 0068, "DA-5 in detail", decision 1).
/// </summary>
internal sealed partial class CupsSectionViewModel : SectionViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="CupsSectionViewModel"/> class.
	/// </summary>
	/// <param name="edited">Tells the page it was edited.</param>
	public CupsSectionViewModel(Action edited)
		: base(DemoStrings.CupsSectionTitle, SettingsField.Cups, edited)
	{
		this.Server = new TextSettingViewModel(SettingsField.CupsServer, edited);
		this.UserName = new TextSettingViewModel(SettingsField.CupsUserName, edited);
		this.SignIn = new SignInViewModel(PrintSystemScope.CupsServer, SettingsField.CupsSignInUserName, null, edited);
		this.KerberosPrincipal = new TextSettingViewModel(SettingsField.CupsKerberosPrincipal, edited);
		this.ConnectTimeout = new NumberSettingViewModel(SettingsField.CupsConnectTimeout, edited);
		this.Fingerprints = new RowListViewModel(SettingsField.CupsFingerprints, edited);
		this.Load(new CupsSettings());
	}

	/// <summary>Gets the ways a connection can be encrypted, for the page to choose from.</summary>
	public static IReadOnlyList<CupsEncryption> Encryptions { get; } = Enum.GetValues<CupsEncryption>();

	/// <summary>Gets the server: blank for the one the system uses.</summary>
	public TextSettingViewModel Server { get; }

	/// <summary>Gets the user name jobs are sent as: blank for the one signed in.</summary>
	public TextSettingViewModel UserName { get; }

	/// <summary>Gets signing in to the server.</summary>
	public SignInViewModel SignIn { get; }

	/// <summary>Gets or sets a value indicating whether a Kerberos ticket goes with every request.</summary>
	[ObservableProperty]
	public partial bool UseKerberos { get; set; }

	/// <summary>Gets the server's Kerberos principal: blank for <c>HTTP/</c> and its host name.</summary>
	public TextSettingViewModel KerberosPrincipal { get; }

	/// <summary>Gets or sets when connections are encrypted.</summary>
	[ObservableProperty]
	public partial CupsEncryption Encryption { get; set; }

	/// <summary>Gets or sets a value indicating whether a document's password may be sent unencrypted.</summary>
	[ObservableProperty]
	public partial bool AllowDocumentPasswordOverPlainIpp { get; set; }

	/// <summary>Gets the longest a connection may take to open, in seconds.</summary>
	public NumberSettingViewModel ConnectTimeout { get; }

	/// <summary>Gets the fingerprints of the server certificates trusted, though the system doesn't.</summary>
	public RowListViewModel Fingerprints { get; }

	/// <summary>
	/// Shows saved settings.
	/// </summary>
	/// <param name="settings">The settings.</param>
	public void Load(CupsSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		this.Server.Load(settings.Server);
		this.UserName.Load(settings.UserName);
		this.SignIn.Load(settings.SignInUserName, []);
		this.UseKerberos = settings.UseKerberos;
		this.KerberosPrincipal.Load(settings.KerberosPrincipal);
		this.Encryption = settings.Encryption;
		this.AllowDocumentPasswordOverPlainIpp = settings.AllowDocumentPasswordOverPlainIpp;
		this.ConnectTimeout.LoadSeconds(settings.ConnectTimeout);
		this.Fingerprints.Load(settings.TrustedCertificateFingerprints);
	}

	/// <summary>
	/// Reads the settings as edited.
	/// </summary>
	/// <param name="check">Where to record what can't be read.</param>
	/// <returns>The settings.</returns>
	public CupsSettings Read(OptionsCheck check)
	{
		CupsSettings defaults = new CupsSettings();

		return new CupsSettings
		{
			Server = this.Server.Value,
			UserName = this.UserName.Value,
			SignInUserName = this.SignIn.UserName.Value,
			UseKerberos = this.UseKerberos,
			KerberosPrincipal = this.KerberosPrincipal.Value,
			Encryption = this.Encryption,
			AllowDocumentPasswordOverPlainIpp = this.AllowDocumentPasswordOverPlainIpp,
			ConnectTimeout = this.ConnectTimeout.ReadSeconds(check, defaults.ConnectTimeout),
			TrustedCertificateFingerprints = SectionViewModel.ReadValues(this.Fingerprints),
		};
	}

	/// <inheritdoc/>
	public override void ShowErrors(IReadOnlyDictionary<string, string> errors, ISet<string> shown)
	{
		base.ShowErrors(errors, shown);
		SectionViewModel.Show(errors, shown, this.Server);
		SectionViewModel.Show(errors, shown, this.UserName);
		SectionViewModel.Show(errors, shown, this.ConnectTimeout);
		this.SignIn.ShowErrors(errors, shown);
		SectionViewModel.Show(errors, shown, this.KerberosPrincipal);
		this.Fingerprints.ShowErrors(errors, shown);
	}

	/// <inheritdoc/>
	protected override void LoadDefaults()
	{
		this.Load(new CupsSettings());
	}
}
