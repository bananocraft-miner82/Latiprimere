using System;
using System.IO;
using System.Threading.Tasks;
using Latiprimere;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LatiprimereCloudPrintingOffice;

/// <summary>
/// Shares this office's printers with a web app elsewhere, and prints the jobs it collects there.
/// <c>dotnet run -- list</c> lists the printers there are to share; without arguments it runs until stopped.
/// </summary>
internal static class Program
{
	/// <summary>
	/// Lists the printers, or runs the service.
	/// </summary>
	/// <param name="args"><c>list</c>, or settings.</param>
	/// <returns>A task that completes when it is done.</returns>
	private static async Task Main(string[] args)
	{
		bool isListing = args is ["list"];

		// A Windows service starts in the system's folder, so the settings are read from beside the program
		HostApplicationBuilder builder = Host.CreateApplicationBuilder
		(
			new HostApplicationBuilderSettings { Args = isListing ? null : args, ContentRootPath = AppContext.BaseDirectory }
		);

		// Each does nothing unless it is run that way
		builder.Services.AddWindowsService(options => options.ServiceName = "Latiprimere cloud printing");
		builder.Services.AddSystemd();

		builder.Services.AddLatiprimere();
		builder.Services.AddLatiprimereWindows();
		builder.Services.AddLatiprimereCups();
		builder.Services.AddLatiprimerePdfium();
		builder.Services.AddLatiprimereIpp(options =>
		{
			// Network printers are also found by themselves, where the network lets the search through
			foreach (Uri printer in builder.Configuration.GetSection("NetworkPrinters").Get<Uri[]>() ?? [])
			{
				options.PrinterUris.Add(printer);
			}
		});

		if (!isListing)
		{
			// The secret comes from the environment or user secrets, as CloudPrinting:Secret, not from appsettings.json
			builder.Services.AddLatiprimereCloudPrintProxy(options =>
			{
				builder.Configuration.GetSection("CloudPrinting").Bind(options);
				options.Directory = Path.Combine(builder.Environment.ContentRootPath, options.Directory);
			});
		}

		using IHost host = builder.Build();

		if (isListing)
		{
			foreach (PrinterInfo printer in await host.Services.GetRequiredService<IPrinterCatalog>().GetPrintersAsync())
			{
				Console.WriteLine($"{printer.Id}  ({printer.Name})");
			}

			return;
		}

		await host.RunAsync();
	}
}
