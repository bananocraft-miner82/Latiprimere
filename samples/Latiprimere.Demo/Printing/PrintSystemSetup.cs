using System.Net;
using Latiprimere.AppSocket;
using Latiprimere.Cups;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Ipp;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Windows;
using Microsoft.Extensions.DependencyInjection;

namespace Latiprimere.Demo.Printing;

/// <summary>
/// Registers each print system with its options made from the demo's settings and the session's passwords, exactly as
/// an application registers them, and says what the library refused. The print services build with it, and the
/// Settings page checks with it, on a container of its own, so both hold the settings to the library's own rules.
/// </summary>
internal static class PrintSystemSetup
{
	/// <summary>The file, in the demo's data folder, where network printers' addresses are remembered (ADR 0068, D9).</summary>
	public const string AddressStoreFileName = "ipp-addresses.json";

	/// <summary>
	/// Registers CUPS with its options.
	/// </summary>
	/// <param name="services">Where to register it.</param>
	/// <param name="settings">Its settings.</param>
	/// <param name="passwords">The session's passwords.</param>
	/// <param name="trust">The demo's check of the server's certificate.</param>
	/// <returns>What was refused; nothing is registered if the registration itself refused them.</returns>
	public static OptionsCheck AddCups(IServiceCollection services, CupsSettings settings, ISessionPasswords passwords, CupsCertificateTrust trust)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(passwords);
		ArgumentNullException.ThrowIfNull(trust);

		OptionsCheck check = new OptionsCheck();

		PrintSystemSetup.Register(check, SettingsField.Cups, () => services.AddLatiprimereCups(options => PrintSystemSetup.ConfigureCups(options, settings, passwords, trust, check)));

		return check;
	}

	/// <summary>
	/// Registers the Windows spooler with its options.
	/// </summary>
	/// <param name="services">Where to register it.</param>
	/// <param name="settings">Its settings.</param>
	/// <param name="passwords">The session's passwords.</param>
	/// <returns>What was refused; nothing is registered if the registration itself refused them.</returns>
	public static OptionsCheck AddWindows(IServiceCollection services, WindowsSettings settings, ISessionPasswords passwords)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(passwords);

		OptionsCheck check = new OptionsCheck();

		PrintSystemSetup.Register(check, SettingsField.Windows, () => services.AddLatiprimereWindows(options => PrintSystemSetup.ConfigureWindows(options, settings, passwords, check)));

		return check;
	}

	/// <summary>
	/// Registers network printers with their options.
	/// </summary>
	/// <param name="services">Where to register them.</param>
	/// <param name="settings">Their settings.</param>
	/// <param name="passwords">The session's passwords.</param>
	/// <param name="addressStorePath">The file where printers' addresses are remembered.</param>
	/// <returns>What was refused; nothing is registered if the registration itself refused them.</returns>
	public static OptionsCheck AddIpp(IServiceCollection services, IppSettings settings, ISessionPasswords passwords, string addressStorePath)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(passwords);

		OptionsCheck check = new OptionsCheck();

		PrintSystemSetup.Register(check, SettingsField.Ipp, () => services.AddLatiprimereIpp(options => PrintSystemSetup.ConfigureIpp(options, settings, passwords, addressStorePath, check)));

		return check;
	}

	/// <summary>
	/// Registers printers on port 9100 with their options.
	/// </summary>
	/// <param name="services">Where to register them.</param>
	/// <param name="settings">Their settings.</param>
	/// <returns>What was refused; nothing is registered if the registration itself refused them.</returns>
	public static OptionsCheck AddAppSocket(IServiceCollection services, AppSocketSettings settings)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(settings);

		OptionsCheck check = new OptionsCheck();

		PrintSystemSetup.Register(check, SettingsField.AppSocket, () => services.AddLatiprimereAppSocket(options => PrintSystemSetup.ConfigureAppSocket(options, settings, check)));

		return check;
	}

	/// <summary>
	/// Registers PDFium with its options.
	/// </summary>
	/// <param name="services">Where to register it.</param>
	/// <param name="settings">Its settings.</param>
	/// <returns>What was refused; nothing is registered if the registration itself refused them.</returns>
	public static OptionsCheck AddPdfium(IServiceCollection services, PdfiumSettings settings)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(settings);

		OptionsCheck check = new OptionsCheck();

		PrintSystemSetup.Register(check, SettingsField.Pdfium, () => services.AddLatiprimerePdfium(options => PrintSystemSetup.ConfigurePdfium(options, settings, check)));

		return check;
	}

	/// <summary>
	/// Checks the demo's own settings: the Status tab's poll interval, which <c>WatchStatusAsync</c> refuses when
	/// zero or less.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <returns>What was refused.</returns>
	public static OptionsCheck CheckDemo(DemoSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		OptionsCheck check = new OptionsCheck();

		if (settings.StatusPollInterval <= TimeSpan.Zero)
		{
			check.Fail(SettingsField.StatusPollInterval, DemoStrings.PollIntervalInvalid);
		}

		return check;
	}

	/// <summary>
	/// Sets CUPS's options from the settings and the session's passwords, recording what the options refuse.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <param name="settings">Its settings.</param>
	/// <param name="passwords">The session's passwords.</param>
	/// <param name="trust">The demo's check of the server's certificate.</param>
	/// <param name="check">Where to record what is refused.</param>
	internal static void ConfigureCups(CupsOptions options, CupsSettings settings, ISessionPasswords passwords, CupsCertificateTrust trust, OptionsCheck check)
	{
		check.Set(SettingsField.CupsServer, () => options.Server = PrintSystemSetup.OrNull(settings.Server));
		options.UserName = PrintSystemSetup.OrNull(settings.UserName);
		options.Credentials = PrintSystemSetup.Credential(settings.SignInUserName, passwords.Get(new PasswordKey(PrintSystemScope.CupsServer)));
		check.Set(SettingsField.CupsKerberosPrincipal, () => options.Kerberos = PrintSystemSetup.Kerberos(settings.UseKerberos, settings.KerberosPrincipal));
		check.Set(SettingsField.CupsEncryption, () => options.Encryption = settings.Encryption);
		options.AllowDocumentPasswordOverPlainIpp = settings.AllowDocumentPasswordOverPlainIpp;
		check.Set(SettingsField.CupsConnectTimeout, () => options.ConnectTimeout = settings.ConnectTimeout);

		// CUPS has no list of fingerprints, so the demo's own check trusts them, and remembers the one it refused
		for (int index = 0; index < settings.TrustedCertificateFingerprints.Count; index++)
		{
			check.CheckFingerprint(OptionsCheck.Row(SettingsField.CupsFingerprints, index), settings.TrustedCertificateFingerprints[index]);
		}

		options.ServerCertificateValidationCallback = trust.CreateCallback(settings.TrustedCertificateFingerprints);
	}

	/// <summary>
	/// Sets the Windows spooler's options from the settings and the session's passwords, recording what the options refuse.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <param name="settings">Its settings.</param>
	/// <param name="passwords">The session's passwords.</param>
	/// <param name="check">Where to record what is refused.</param>
	internal static void ConfigureWindows(WindowsOptions options, WindowsSettings settings, ISessionPasswords passwords, OptionsCheck check)
	{
		options.AllowAnyPrinterName = settings.AllowAnyPrinterName;
		options.PrintPdfOverIpp = settings.PrintPdfOverIpp;
		options.FindWsdPrintersByUuid = settings.FindWsdPrintersByUuid;
		options.RequireIppsForWsdPrinters = settings.RequireIppsForWsdPrinters;

		for (int index = 0; index < settings.IppPrinterUris.Count; index++)
		{
			QueueUri queue = settings.IppPrinterUris[index];
			string row = OptionsCheck.Row(SettingsField.WindowsQueueUris, index);

			if (string.IsNullOrWhiteSpace(queue.QueueName))
			{
				check.Fail(row, DemoStrings.QueueNameMissing);
			}
			else if (check.ReadPrinterUri(row, queue.PrinterUri) is Uri uri)
			{
				options.IppPrinterUris[queue.QueueName.Trim()] = uri;
			}
		}

		PrintSystemSetup.AddFingerprints(check, SettingsField.WindowsFingerprints, settings.IppTrustedCertificateFingerprints, options.IppTrustedCertificateFingerprints);
		PrintSystemSetup.AddPrinterFingerprints(check, SettingsField.WindowsPrinterFingerprints, settings.IppPrinterCertificateFingerprints, options.IppPrinterCertificateFingerprints);
		options.IppCredentials = PrintSystemSetup.Credential(settings.IppSignInUserName, passwords.Get(new PasswordKey(PrintSystemScope.WindowsIpp)));
		PrintSystemSetup.AddPrinterCredentials(check, SettingsField.WindowsPrinterSignIns, settings.IppPrinterSignIns, PrintSystemScope.WindowsIpp, passwords, options.IppPrinterCredentials);
		options.IppAllowDocumentPasswordOverPlainIpp = settings.IppAllowDocumentPasswordOverPlainIpp;
		PrintSystemSetup.SetRasterFormats(settings.IppRasterFormats, options.IppRasterFormats);
		check.Set(SettingsField.WindowsMaxRenderDpi, () => options.MaxRenderDpi = settings.MaxRenderDpi);
		check.Set(SettingsField.WindowsPdfRendering, () => options.PdfRendering = settings.PdfRendering);
	}

	/// <summary>
	/// Sets network printers' options from the settings and the session's passwords, recording what the options refuse.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <param name="settings">Their settings.</param>
	/// <param name="passwords">The session's passwords.</param>
	/// <param name="addressStorePath">The file where printers' addresses are remembered.</param>
	/// <param name="check">Where to record what is refused.</param>
	internal static void ConfigureIpp(IppNetworkOptions options, IppSettings settings, ISessionPasswords passwords, string addressStorePath, OptionsCheck check)
	{
		options.EnableDiscovery = settings.EnableDiscovery;
		check.Set(SettingsField.IppDiscoveryDuration, () => options.DiscoveryDuration = settings.DiscoveryDuration);

		for (int index = 0; index < settings.PrinterUris.Count; index++)
		{
			if (check.ReadPrinterUri(OptionsCheck.Row(SettingsField.IppPrinterUris, index), settings.PrinterUris[index]) is Uri uri)
			{
				options.PrinterUris.Add(uri);
			}
		}

		options.AllowAnyPrinterUri = settings.AllowAnyPrinterUri;
		check.Set(SettingsField.IppConnectTimeout, () => options.ConnectTimeout = settings.ConnectTimeout);
		check.Set(SettingsField.IppUploadStallTimeout, () => options.UploadStallTimeout = settings.UploadStallTimeout);
		check.Set(SettingsField.IppBusyRetryDuration, () => options.BusyRetryDuration = settings.BusyRetryDuration);
		options.UserName = PrintSystemSetup.OrNull(settings.UserName);
		options.ValidateJobs = settings.ValidateJobs;
		PrintSystemSetup.SetRasterFormats(settings.RasterFormats, options.RasterFormats);
		check.Set(SettingsField.IppMaxRenderDpi, () => options.MaxRenderDpi = settings.MaxRenderDpi);
		PrintSystemSetup.AddFingerprints(check, SettingsField.IppFingerprints, settings.TrustedCertificateFingerprints, options.TrustedCertificateFingerprints);
		PrintSystemSetup.AddPrinterFingerprints(check, SettingsField.IppPrinterFingerprints, settings.PrinterCertificateFingerprints, options.PrinterCertificateFingerprints);
		options.RequireEncryption = settings.RequireEncryption;
		options.AllowPlainIppAfterIpps = settings.AllowPlainIppAfterIpps;
		options.AllowDocumentPasswordOverPlainIpp = settings.AllowDocumentPasswordOverPlainIpp;
		options.AllowRememberedAddressWithoutUuid = settings.AllowRememberedAddressWithoutUuid;
		options.Credentials = PrintSystemSetup.Credential(settings.SignInUserName, passwords.Get(new PasswordKey(PrintSystemScope.IppPrinters)));
		check.Set(SettingsField.IppKerberosPrincipal, () => options.Kerberos = PrintSystemSetup.Kerberos(settings.UseKerberos, settings.KerberosPrincipal));
		PrintSystemSetup.AddPrinterCredentials(check, SettingsField.IppPrinterSignIns, settings.PrinterSignIns, PrintSystemScope.IppPrinters, passwords, options.PrinterCredentials);
		options.AddressStorePath = addressStorePath;
	}

	/// <summary>
	/// Makes the Kerberos options from the settings, when Kerberos is on. The sign-in's user name and the session's
	/// password, if given, then get the ticket, and are never sent (ADR 0086).
	/// </summary>
	/// <param name="useKerberos">Whether Kerberos is on.</param>
	/// <param name="principal">The principal, or null or blank for <c>HTTP/</c> and the host name.</param>
	/// <returns>The options, or null when Kerberos is off.</returns>
	/// <exception cref="ArgumentException">The principal isn't a service and a host either side of a <c>/</c>.</exception>
	internal static KerberosOptions? Kerberos(bool useKerberos, string? principal)
	{
		return useKerberos
			? new KerberosOptions { ServicePrincipalName = PrintSystemSetup.OrNull(principal) }
			: null;
	}

	/// <summary>
	/// Sets the options of printers on port 9100 from the settings, recording what the options refuse.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <param name="settings">Their settings.</param>
	/// <param name="check">Where to record what is refused.</param>
	internal static void ConfigureAppSocket(AppSocketOptions options, AppSocketSettings settings, OptionsCheck check)
	{
		for (int index = 0; index < settings.Printers.Count; index++)
		{
			SocketPrinter printer = settings.Printers[index];

			if (check.ReadSocketAddress(OptionsCheck.Row(SettingsField.AppSocketPrinters, index), printer.Address) is Uri address)
			{
				options.Printers.Add(new AppSocketPrinterSettings { Address = address, Name = PrintSystemSetup.OrNull(printer.Name) });
			}
		}

		if (PrintSystemSetup.OrNull(settings.DefaultPrinterAddress) is string defaultAddress)
		{
			options.DefaultPrinterAddress = check.ReadSocketAddress(SettingsField.AppSocketDefaultPrinter, defaultAddress);
		}

		options.AllowAnyPrinterAddress = settings.AllowAnyPrinterAddress;
		check.Set(SettingsField.AppSocketConnectTimeout, () => options.ConnectTimeout = settings.ConnectTimeout);
		check.Set(SettingsField.AppSocketBusyRetryDuration, () => options.BusyRetryDuration = settings.BusyRetryDuration);
		check.Set(SettingsField.AppSocketUploadStallTimeout, () => options.UploadStallTimeout = settings.UploadStallTimeout);
		check.Set(SettingsField.AppSocketCloseTimeout, () => options.CloseTimeout = settings.CloseTimeout);
		options.CheckConnectionForStatus = settings.CheckConnectionForStatus;
	}

	/// <summary>
	/// Sets PDFium's options from the settings and the session's passwords, recording what the options refuse.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <param name="settings">Its settings.</param>
	/// <param name="check">Where to record what is refused.</param>
	internal static void ConfigurePdfium(PdfiumOptions options, PdfiumSettings settings, OptionsCheck check)
	{
		check.Set(SettingsField.PdfiumMaxDocumentBytes, () => options.MaxDocumentBytes = settings.MaxDocumentBytes);
		check.Set(SettingsField.PdfiumMaxOpenDocumentBytes, () => options.MaxOpenDocumentBytes = settings.MaxOpenDocumentBytes);
		check.Set(SettingsField.PdfiumRenderTimeout, () => options.RenderTimeout = settings.RenderTimeout);
	}

	/// <summary>
	/// Registers a print system, recording what its registration refused: its options are checked as a whole when
	/// registered, as a mistake is best found where it was made.
	/// </summary>
	/// <param name="check">Where to record it.</param>
	/// <param name="field">The print system's field.</param>
	/// <param name="register">Registers it.</param>
	private static void Register(OptionsCheck check, string field, Action register)
	{
		try
		{
			register();
		}
		catch (ArgumentException exception)
		{
			check.Fail(field, exception);
		}
	}

	/// <summary>
	/// Gives text, or null for blank, as the options take "not set".
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>It, trimmed, or null.</returns>
	private static string? OrNull(string? text)
	{
		return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
	}

	/// <summary>
	/// Makes credentials from a saved user name and the session's password: none without both.
	/// </summary>
	/// <param name="userName">The user name.</param>
	/// <param name="password">The password given this session, or null.</param>
	/// <returns>The credentials, or null.</returns>
	private static NetworkCredential? Credential(string? userName, string? password)
	{
		return string.IsNullOrWhiteSpace(userName) || password == null ? null : new NetworkCredential(userName.Trim(), password);
	}

	/// <summary>
	/// Adds the fingerprints of certificates trusted at any address.
	/// </summary>
	/// <param name="check">Where to record what is refused.</param>
	/// <param name="field">The list's field.</param>
	/// <param name="fingerprints">The fingerprints.</param>
	/// <param name="target">The options' list.</param>
	private static void AddFingerprints(OptionsCheck check, string field, IReadOnlyList<string> fingerprints, IList<string> target)
	{
		for (int index = 0; index < fingerprints.Count; index++)
		{
			if (check.CheckFingerprint(OptionsCheck.Row(field, index), fingerprints[index]))
			{
				target.Add(fingerprints[index].Trim());
			}
		}
	}

	/// <summary>
	/// Adds the fingerprints of certificates trusted at one printer's address.
	/// </summary>
	/// <param name="check">Where to record what is refused.</param>
	/// <param name="field">The list's field.</param>
	/// <param name="fingerprints">The fingerprints, by printer.</param>
	/// <param name="target">The options' dictionary.</param>
	private static void AddPrinterFingerprints(OptionsCheck check, string field, IReadOnlyList<PrinterFingerprint> fingerprints, IDictionary<Uri, string> target)
	{
		for (int index = 0; index < fingerprints.Count; index++)
		{
			string row = OptionsCheck.Row(field, index);

			if (check.ReadPrinterUri(row, fingerprints[index].PrinterUri) is Uri uri && check.CheckFingerprint(row, fingerprints[index].Fingerprint))
			{
				target[uri] = fingerprints[index].Fingerprint.Trim();
			}
		}
	}

	/// <summary>
	/// Adds the credentials of particular printers: a saved user name with the session's password for its URI.
	/// </summary>
	/// <param name="check">Where to record what is refused.</param>
	/// <param name="field">The list's field.</param>
	/// <param name="signIns">The user names, by printer.</param>
	/// <param name="scope">What the passwords are for.</param>
	/// <param name="passwords">The session's passwords.</param>
	/// <param name="target">The options' dictionary.</param>
	private static void AddPrinterCredentials(
		OptionsCheck check,
		string field,
		IReadOnlyList<PrinterSignIn> signIns,
		PrintSystemScope scope,
		ISessionPasswords passwords,
		IDictionary<Uri, NetworkCredential> target)
	{
		for (int index = 0; index < signIns.Count; index++)
		{
			PrinterSignIn signIn = signIns[index];
			string row = OptionsCheck.Row(field, index);

			if (check.ReadPrinterUri(row, signIn.PrinterUri) is not Uri uri)
			{
				continue;
			}

			if (string.IsNullOrWhiteSpace(signIn.UserName))
			{
				check.Fail(row, DemoStrings.UserNameMissing);
			}
			else if (PrintSystemSetup.Credential(signIn.UserName, passwords.Get(new PasswordKey(scope, signIn.PrinterUri.Trim()))) is NetworkCredential credential)
			{
				target[uri] = credential;
			}
		}
	}

	/// <summary>
	/// Puts the raster formats in the settings' order, each once.
	/// </summary>
	/// <param name="formats">The formats chosen, in order.</param>
	/// <param name="target">The options' list.</param>
	private static void SetRasterFormats(IReadOnlyList<IppRasterFormat> formats, IList<IppRasterFormat> target)
	{
		target.Clear();

		foreach (IppRasterFormat format in formats.Distinct())
		{
			target.Add(format);
		}
	}
}
