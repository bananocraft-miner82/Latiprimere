using System.Buffers.Binary;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using Latiprimere.CloudPrinting.Server.Queue;
using Latiprimere.Outbox.Tests.Fakes;
using Latiprimere.Testing.Fakes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Tests.Fakes;

/// <summary>
/// An application with the cloud end in it, on this machine, with two offices: <c>amsterdam</c> and <c>utrecht</c>.
/// </summary>
internal sealed class CloudTestHost : IAsyncDisposable
{
	/// <summary>
	/// The PDF the tests print.
	/// </summary>
	internal static readonly byte[] Pdf = "%PDF-1.7 a page about nothing much"u8.ToArray();

	private readonly WebApplication application;            // The application
	private readonly List<IDisposable> clients = [];        // Clients to dispose
	private readonly string amsterdamSecret;                // The offices' secrets
	private readonly string utrechtSecret;

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudTestHost"/> class.
	/// </summary>
	/// <param name="application">The application, started.</param>
	/// <param name="offices">Its offices.</param>
	/// <param name="printClients">The clients that can sign in.</param>
	/// <param name="log">What it logs.</param>
	/// <param name="previous">The one it takes the place of, whose offices it has, or <see langword="null"/>.</param>
	private CloudTestHost(WebApplication application, TestOfficeDirectory offices, TestClientDirectory printClients, RecordingLogger log, CloudTestHost? previous)
	{
		this.application = application;
		this.Offices = offices;
		this.PrintClients = printClients;
		this.Log = log;
		this.amsterdamSecret = previous?.amsterdamSecret ?? offices.Add("amsterdam");
		this.utrechtSecret = previous?.utrechtSecret ?? offices.Add("utrecht");
		this.Address = new Uri(application.Urls.Single());
	}

	/// <summary>
	/// Gets the application's address.
	/// </summary>
	internal Uri Address { get; }

	/// <summary>
	/// Gets the offices.
	/// </summary>
	internal TestOfficeDirectory Offices { get; }

	/// <summary>
	/// Gets the clients that can sign in to print.
	/// </summary>
	internal TestClientDirectory PrintClients { get; }

	/// <summary>
	/// Gets or sets what happens to each request, given its operation, the request, and what answers it; or
	/// <see langword="null"/> to answer all.
	/// </summary>
	internal Func<IppOperation, HttpContext, Func<Task>, Task>? Intercept { get; set; }

	/// <summary>
	/// Gets Amsterdam's secret.
	/// </summary>
	internal string AmsterdamSecret
	{
		get
		{
			return this.amsterdamSecret;
		}
	}

	/// <summary>
	/// Gets what is logged.
	/// </summary>
	internal RecordingLogger Log { get; }

	/// <summary>
	/// Gets the application's services.
	/// </summary>
	internal IServiceProvider Services
	{
		get
		{
			return this.application.Services;
		}
	}

	/// <summary>
	/// Gets the application's printers.
	/// </summary>
	internal IPrinterCatalog Catalog
	{
		get
		{
			return this.Services.GetRequiredService<IPrinterCatalog>();
		}
	}

	/// <summary>
	/// Gets the printers and jobs.
	/// </summary>
	internal CloudPrintQueue Queue
	{
		get
		{
			return this.Services.GetRequiredService<CloudPrintQueue>();
		}
	}

	/// <summary>
	/// Starts an application.
	/// </summary>
	/// <param name="folder">Where it keeps its jobs, and its keys.</param>
	/// <param name="configure">Changes the settings.</param>
	/// <param name="clock">Its clock, or <see langword="null"/> for the real one.</param>
	/// <param name="allowHttp">Whether offices may connect without encryption, as the tests do.</param>
	/// <param name="previous">One that has stopped, to take the place of at its address, or <see langword="null"/>.</param>
	/// <param name="certificate">The certificate to listen with, or <see langword="null"/> to do so without encryption.</param>
	/// <returns>The application.</returns>
	internal static async Task<CloudTestHost> StartAsync
	(
		TemporaryFolder                  folder,
		Action<CloudPrintServerOptions>? configure = null,
		TimeProvider?                    clock = null,
		bool                             allowHttp = true,
		CloudTestHost?                   previous = null,
		X509Certificate2?                certificate = null
	)
	{
		TestOfficeDirectory offices = previous?.Offices ?? new TestOfficeDirectory();
		TestClientDirectory printClients = previous?.PrintClients ?? new TestClientDirectory();
		RecordingLogger log = new RecordingLogger();

		WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
		builder.WebHost.UseKestrelHttpsConfiguration();

		builder.WebHost.ConfigureKestrel
		(
			kestrel => kestrel.Listen
			(
				IPAddress.Loopback,
				previous?.Address.Port ?? 0,
				listen =>
				{
					if (certificate is not null)
					{
						listen.UseHttps(certificate);
					}
				}
			)
		);

		builder.Logging.ClearProviders().SetMinimumLevel(LogLevel.Debug).AddProvider(new RecordingLoggerProvider(log));

		if (clock is not null)
		{
			builder.Services.AddSingleton(clock);
		}

		builder.Services.AddDataProtection().SetApplicationName("tests").PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(folder.Path, "keys")));
		builder.Services.AddSingleton<ICloudPrintOfficeDirectory>(offices);
		builder.Services.AddSingleton<ICloudPrintClientDirectory>(printClients);
		builder.Services.AddLatiprimere();

		builder.Services.AddLatiprimereCloudPrintServer
		(
			options =>
			{
				options.Directory = Path.Combine(folder.Path, "jobs");
				options.AllowHttp = allowHttp;
				options.UserName = "webshop";
				configure?.Invoke(options);
			}
		);

		builder.Services.AddLatiprimereCloudPrintOfficeSignIn<TestOfficeDirectory>();
		builder.Services.AddLatiprimereCloudPrintClientSignIn<TestClientDirectory>();

		CloudTestHost? host = null;
		WebApplication application = builder.Build();
		application.Use((context, next) => host?.Intercept is { } intercept ? CloudTestHost.InterceptAsync(intercept, context, next) : next(context));
		application.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedProto });
		application.UseAuthentication();
		application.UseAuthorization();
		application.MapLatiprimereCloudPrintOffices();
		application.MapLatiprimereCloudPrintClients();
		await application.StartAsync().ConfigureAwait(false);

		host = new CloudTestHost(application, offices, printClients, log, previous);

		return host;
	}

	/// <summary>
	/// Creates an office's client.
	/// </summary>
	/// <param name="officeId">The office, <c>amsterdam</c> or <c>utrecht</c>.</param>
	/// <param name="device">The device it says it is.</param>
	/// <returns>The client.</returns>
	internal OfficeClient Connect(string officeId = "amsterdam", string device = OfficeClient.DeviceId)
	{
		return this.Connect(officeId, officeId == "utrecht" ? this.utrechtSecret : this.amsterdamSecret, device);
	}

	/// <summary>
	/// Creates a client with a secret that may be wrong.
	/// </summary>
	/// <param name="officeId">The office, or <see langword="null"/> to give no credentials.</param>
	/// <param name="secret">The secret.</param>
	/// <param name="device">The device it says it is.</param>
	/// <returns>The client.</returns>
	internal OfficeClient Connect(string? officeId, string secret, string device)
	{
		OfficeClient client = new OfficeClient(this.Address, officeId, secret, device);
		this.clients.Add(client);

		return client;
	}

	/// <summary>
	/// Adds a client that prints with IPP, and connects as it.
	/// </summary>
	/// <param name="name">Its name.</param>
	/// <param name="printers">The printers it can use.</param>
	/// <returns>The client, which is disposed with the host.</returns>
	internal PrintClient ConnectClient(string name, params string[] printers)
	{
		return this.ConnectClientWith(name, this.PrintClients.Add(name, printers));
	}

	/// <summary>
	/// Connects as a client.
	/// </summary>
	/// <param name="name">Its name, or <see langword="null"/> to send no credentials.</param>
	/// <param name="secret">Its secret.</param>
	/// <returns>The client, which is disposed with the host.</returns>
	internal PrintClient ConnectClientWith(string? name, string secret)
	{
		PrintClient client = new PrintClient(this.Address, name, secret);
		this.clients.Add(client);

		return client;
	}

	/// <summary>
	/// Prints the test PDF.
	/// </summary>
	/// <param name="printerId">The printer.</param>
	/// <param name="options">The job's settings.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The job.</returns>
	internal async Task<IPrintJob> PrintAsync(string printerId = "cloud:amsterdam/labels", PrintOptions? options = null, CancellationToken cancellationToken = default)
	{
		IPrinter printer = await this.Catalog.GetPrinterAsync(printerId, cancellationToken).ConfigureAwait(false);
		using MemoryStream document = new MemoryStream(CloudTestHost.Pdf);

		return await printer.SubmitAsync(PrintContent.FromPdf(document), options ?? new PrintOptions(), cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		this.clients.ForEach(client => client.Dispose());
		await this.application.StopAsync().ConfigureAwait(false);
		await this.application.DisposeAsync().ConfigureAwait(false);
	}

	/// <summary>
	/// Has a request intercepted, once its operation is read.
	/// </summary>
	/// <param name="intercept">What happens to it.</param>
	/// <param name="context">The request.</param>
	/// <param name="next">What answers it.</param>
	/// <returns>A task that completes once it is answered.</returns>
	private static async Task InterceptAsync(Func<IppOperation, HttpContext, Func<Task>, Task> intercept, HttpContext context, RequestDelegate next)
	{
		context.Request.EnableBuffering();
		byte[] start = new byte[4];
		await context.Request.Body.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false, context.RequestAborted).ConfigureAwait(false);
		context.Request.Body.Position = 0;

		await intercept((IppOperation)BinaryPrimitives.ReadInt16BigEndian(start.AsSpan(2)), context, () => next(context)).ConfigureAwait(false);
	}
}
