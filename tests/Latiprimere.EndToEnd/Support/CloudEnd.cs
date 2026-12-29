using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Latiprimere.CloudPrinting.Proxy;
using Latiprimere.CloudPrinting.Server;
using Latiprimere.FakeIppPrinter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Latiprimere.EndToEnd.Support;

/// <summary>
/// The cloud end of cloud printing for scenarios: an ASP.NET Core application over HTTPS, on this computer, with one
/// office and one client that may use one of its printers.
/// </summary>
public sealed class CloudEnd : IAsyncDisposable
{
	/// <summary>The office's name.</summary>
	public const string OfficeId = "amsterdam";

	/// <summary>The client's name.</summary>
	public const string ClientName = "shop";

	/// <summary>The printer the client may use.</summary>
	public const string PrinterName = "invoices";

	private readonly WebApplication application;          // The application
	private readonly X509Certificate2 certificate;        // Its certificate
	private readonly string folder;                       // Where both ends keep their jobs
	private readonly Uri address;                         // Where it listens

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudEnd"/> class.
	/// </summary>
	/// <param name="application">The application, running.</param>
	/// <param name="certificate">Its certificate.</param>
	/// <param name="folder">Where both ends keep their jobs.</param>
	/// <param name="officeSecret">The office's secret.</param>
	/// <param name="clientSecret">The client's secret.</param>
	private CloudEnd(WebApplication application, X509Certificate2 certificate, string folder, string officeSecret, string clientSecret)
	{
		this.application = application;
		this.certificate = certificate;
		this.folder = folder;
		this.OfficeSecret = officeSecret;
		this.ClientSecret = clientSecret;
		int port = new Uri(application.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()).Port;
		this.address = new Uri($"https://localhost:{port}/");
	}

	/// <summary>Gets the application's printers.</summary>
	public IPrinterCatalog Catalog
	{
		get
		{
			return this.application.Services.GetRequiredService<IPrinterCatalog>();
		}
	}

	/// <summary>Gets the office's secret.</summary>
	public string OfficeSecret { get; }

	/// <summary>Gets the client's secret.</summary>
	public string ClientSecret { get; }

	/// <summary>Gets the SHA-256 fingerprint of the application's certificate.</summary>
	public string Fingerprint
	{
		get
		{
			return this.certificate.GetCertHashString(HashAlgorithmName.SHA256);
		}
	}

	/// <summary>
	/// Starts the application.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <returns>The application, which the caller disposes.</returns>
	public static async Task<CloudEnd> StartAsync(ScenarioContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		CloudPrintSecret office = CloudPrintSecret.Create();
		CloudPrintSecret client = CloudPrintSecret.Create();
		X509Certificate2 certificate = SelfSignedCertificate.Create();
		string folder = context.GetEvidencePath("cloud-printing");

		WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
		builder.Logging.ClearProviders();
		builder.WebHost.UseKestrelHttpsConfiguration();
		builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(System.Net.IPAddress.Loopback, 0, listen => listen.UseHttps(certificate)));

		builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
		builder.Services.AddSingleton(new CloudAccounts(office.Hash, client.Hash));
		builder.Services.AddLatiprimere();
		builder.Services.AddLatiprimereCloudPrintServer(options => options.Directory = Path.Combine(folder, "cloud"));
		builder.Services.AddLatiprimereCloudPrintOfficeSignIn<CloudOfficeLookup>();
		builder.Services.AddLatiprimereCloudPrintClientSignIn<CloudClientLookup>();

		WebApplication application = builder.Build();
		application.UseAuthentication();
		application.UseAuthorization();
		application.MapLatiprimereCloudPrintOffices();
		application.MapLatiprimereCloudPrintClients();
		await application.StartAsync(context.CancellationToken);

		CloudEnd cloud = new CloudEnd(application, certificate, folder, office.Secret, client.Secret);
		context.Note($"Cloud end at {cloud.address}");

		return cloud;
	}

	/// <summary>
	/// Starts the office end, sharing printers, and waits until each is connected.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <param name="catalog">The office's printers.</param>
	/// <param name="printers">Each printer's name in the cloud, and its ID in the office.</param>
	/// <returns>The office end, which the caller disposes.</returns>
	public async Task<CloudPrintProxy> ShareAsync(ScenarioContext context, IPrinterCatalog catalog, params (string Name, string PrinterId)[] printers)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(printers);

		CloudPrintProxyOptions options = new CloudPrintProxyOptions
		{
			Server    = new Uri(this.address, "ipp/print"),
			OfficeId  = CloudEnd.OfficeId,
			Secret    = this.OfficeSecret,
			Directory = Path.Combine(this.folder, "office")
		};

		options.TrustedCertificateFingerprints.Add(this.Fingerprint);

		foreach ((string name, string printerId) in printers)
		{
			options.Printers[name] = printerId;
		}

		CloudPrintProxy proxy = new CloudPrintProxy(catalog, options);
		await proxy.StartAsync(context.CancellationToken);
		DateTime deadline = DateTime.UtcNow.AddSeconds(30);

		while (DateTime.UtcNow < deadline && proxy.GetPrinters().Any(printer => printer.State != SharedPrinterState.Connected))
		{
			await Task.Delay(TimeSpan.FromMilliseconds(100), context.CancellationToken);
		}

		foreach (SharedPrinter printer in proxy.GetPrinters())
		{
			context.Check($"the office's printer {printer.Name} connects to the cloud end", printer.State == SharedPrinterState.Connected, $"{printer.State}: {printer.Message}");
		}

		return proxy;
	}

	/// <summary>
	/// Gets the address at which a client prints to one of the office's printers.
	/// </summary>
	/// <param name="printerName">The printer's name in the cloud.</param>
	/// <returns>The address.</returns>
	public Uri GetClientUri(string printerName)
	{
		return new Uri($"ipps://localhost:{this.address.Port}/ipp/cloud/{CloudEnd.OfficeId}/{printerName}");
	}

	/// <summary>
	/// Counts the documents still kept by either end.
	/// </summary>
	/// <returns>How many.</returns>
	public int CountDocuments()
	{
		return Directory.EnumerateFiles(this.folder, "*", SearchOption.AllDirectories)
			.Count(file => file.EndsWith(".document", StringComparison.Ordinal) || Path.GetFileName(file).StartsWith("document-", StringComparison.Ordinal));
	}

	/// <summary>
	/// Stops the application.
	/// </summary>
	/// <returns>A task that completes once it has.</returns>
	public async ValueTask DisposeAsync()
	{
		await this.application.DisposeAsync();
		this.certificate.Dispose();
	}
}
