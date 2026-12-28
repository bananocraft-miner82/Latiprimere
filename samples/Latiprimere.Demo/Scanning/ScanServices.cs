using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Scanning;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Latiprimere.Demo.Scanning;

/// <summary>
/// Builds scanning exactly as an application does, with <c>AddLatiprimereScanning()</c> and
/// <c>AddLatiprimereEscl()</c>, and again when its settings change.
/// </summary>
internal sealed class ScanServices : IScanServices, IDisposable
{
	private readonly ILoggerFactory loggerFactory; // The demo's logging, which Latiprimere logs through
	private ScanningSettings? builtFrom;           // The settings the container was built from
	private ServiceProvider? provider;             // The container built last, or null before the first

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanServices"/> class.
	/// </summary>
	/// <param name="loggerFactory">The demo's logging, which Latiprimere logs through.</param>
	public ScanServices(ILoggerFactory loggerFactory)
	{
		ArgumentNullException.ThrowIfNull(loggerFactory);

		this.loggerFactory = loggerFactory;
	}

	/// <inheritdoc/>
	public IScannerCatalog GetCatalog(ScanningSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		if (this.provider == null || settings != this.builtFrom)
		{
			ServiceProvider built = this.Build(settings);

			this.provider?.Dispose();
			this.provider = built;
			this.builtFrom = settings;
		}

		return this.provider.GetRequiredService<IScannerCatalog>();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.provider?.Dispose();
		this.provider = null;
	}

	/// <summary>
	/// Registers scanning with the settings in a new container.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <returns>The container.</returns>
	private ServiceProvider Build(ScanningSettings settings)
	{
		ServiceCollection services = new ServiceCollection();

		services.AddSingleton(this.loggerFactory);
		services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));

		services.AddLatiprimereScanning();
		services.AddLatiprimereEscl(options =>
		{
			foreach (string address in settings.Scanners)
			{
				options.ScannerUris.Add(Uri.TryCreate(address, UriKind.Absolute, out Uri? uri)
					? uri
					: throw new ArgumentException(DemoStrings.FormatScanAddressInvalid(address)));
			}

			foreach (string fingerprint in settings.TrustedCertificateFingerprints)
			{
				options.TrustedCertificateFingerprints.Add(fingerprint);
			}
		});

		return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
	}
}
