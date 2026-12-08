using Latiprimere.Demo.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Latiprimere.Demo.Printing;

/// <summary>
/// Changes the settings in one way for the Settings page and the prompts: checks them against the library's own rules,
/// and only if it accepts them all, saves them and builds the print systems again (ADR 0068, "DA-5 in detail",
/// decisions 3 and 5).
/// </summary>
internal sealed class SettingsChanges
{
	private readonly ICurrentSettings settings;       // The settings in use, which are saved
	private readonly IPrintServices printServices;    // Built again from them
	private readonly ISessionPasswords passwords;     // The passwords given this session
	private readonly CupsCertificateTrust cupsTrust;  // The demo's check of a CUPS server's certificate
	private readonly string addressStorePath;         // Where network printers' addresses are remembered

	/// <summary>
	/// Initialises a new instance of the <see cref="SettingsChanges"/> class.
	/// </summary>
	/// <param name="settings">The settings in use.</param>
	/// <param name="printServices">The print systems, built again from the settings.</param>
	/// <param name="passwords">The passwords given this session.</param>
	/// <param name="cupsTrust">The demo's check of a CUPS server's certificate.</param>
	/// <param name="paths">Where the demo keeps its files.</param>
	public SettingsChanges(
		ICurrentSettings settings,
		IPrintServices printServices,
		ISessionPasswords passwords,
		CupsCertificateTrust cupsTrust,
		IDemoPaths paths)
	{
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(printServices);
		ArgumentNullException.ThrowIfNull(passwords);
		ArgumentNullException.ThrowIfNull(cupsTrust);
		ArgumentNullException.ThrowIfNull(paths);

		this.settings = settings;
		this.printServices = printServices;
		this.passwords = passwords;
		this.cupsTrust = cupsTrust;
		this.addressStorePath = Path.Combine(paths.DataDirectory, PrintSystemSetup.AddressStoreFileName);
	}

	/// <summary>Gets the settings in use.</summary>
	public DemoSettings Current
	{
		get
		{
			return this.settings.Current;
		}
	}

	/// <summary>
	/// Checks settings against the library's rules: every print system's, whether or not it is turned on, so a value
	/// is refused where it was typed, and the demo's own.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <returns>What was refused, by field.</returns>
	public OptionsCheck Check(DemoSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		OptionsCheck check = new OptionsCheck();

		check.Add(PrintSystemSetup.AddCups(new ServiceCollection(), settings.Cups, this.passwords, this.cupsTrust));
		check.Add(PrintSystemSetup.AddWindows(new ServiceCollection(), settings.Windows, this.passwords));
		check.Add(PrintSystemSetup.AddIpp(new ServiceCollection(), settings.Ipp, this.passwords, this.addressStorePath));
		check.Add(PrintSystemSetup.AddAppSocket(new ServiceCollection(), settings.AppSocket));
		check.Add(PrintSystemSetup.AddPdfium(new ServiceCollection(), settings.Pdfium));
		check.Add(PrintSystemSetup.CheckDemo(settings));

		return check;
	}

	/// <summary>
	/// Checks settings and, if the library accepts them all, saves them and builds the print systems again; else
	/// changes nothing.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <param name="cancellationToken">Cancels the change.</param>
	/// <returns>What was refused, by field: nothing if they are in use.</returns>
	public async Task<OptionsCheck> ApplyAsync(DemoSettings settings, CancellationToken cancellationToken)
	{
		OptionsCheck check = this.Check(settings);

		if (!check.HasErrors)
		{
			await this.settings.SaveAsync(settings, cancellationToken);
			await this.printServices.ApplyAsync(settings, cancellationToken);
		}

		return check;
	}

	/// <summary>
	/// Builds the print systems again from the settings in use, as when a password given this session changed.
	/// </summary>
	/// <param name="cancellationToken">Cancels the change.</param>
	/// <returns>A task that completes once the new print systems are in use.</returns>
	public Task RebuildAsync(CancellationToken cancellationToken)
	{
		return this.printServices.ApplyAsync(this.settings.Current, cancellationToken);
	}
}
