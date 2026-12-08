using System;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.AppSocket;
using Latiprimere.Documents.Commands;
using Microsoft.Extensions.DependencyInjection;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "Printers on port 9100": label and receipt printers reached over AppSocket, with no print
/// queue set up on the computer.
/// </summary>
internal static class PrintersOnPort9100
{
	/// <summary>
	/// Registers the AppSocket print system with two printers: a label printer and a receipt printer, by address.
	/// </summary>
	/// <param name="labelPrinter">The label printer's address, such as <c>socket://192.168.1.30</c>.</param>
	/// <param name="receiptPrinter">The receipt printer's address, such as <c>socket://192.168.1.31</c>.</param>
	/// <returns>The service provider, which the caller disposes.</returns>
	public static ServiceProvider BuildServiceProvider(Uri labelPrinter, Uri receiptPrinter)
	{
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimere();
		services.AddLatiprimereAppSocket(options =>
		{
			options.Printers.Add(new AppSocketPrinterSettings
			{
				Address      = labelPrinter,   // Port 9100 unless the address gives another
				Name         = "Dock 3 labels",
				Location     = "Warehouse, dock 3",
				MakeAndModel = "Zebra ZD421"
			});

			options.Printers.Add(new AppSocketPrinterSettings { Address = receiptPrinter, Name = "Till 1" });

			options.BusyRetryDuration = TimeSpan.FromMinutes(1); // A printer serving another computer refuses for a while
		});

		return services.BuildServiceProvider();
	}

	/// <summary>
	/// Prints a shipping label to the label printer by its address, and says what the job's status means.
	/// </summary>
	/// <param name="labelPrinter">The label printer's address.</param>
	/// <param name="receiptPrinter">The receipt printer's address.</param>
	/// <param name="orderNumber">The order number to print.</param>
	/// <returns>A task that completes when the label has been sent.</returns>
	public static async Task PrintLabelAsync(Uri labelPrinter, Uri receiptPrinter, string orderNumber)
	{
		using ServiceProvider serviceProvider = PrintersOnPort9100.BuildServiceProvider(labelPrinter, receiptPrinter);
		IPrinterCatalog catalog = serviceProvider.GetRequiredService<IPrinterCatalog>();

		// The ID is the address with its port: socket://192.168.1.30:9100
		IPrinter printer = await catalog.GetPrinterAsync($"socket://{labelPrinter.Host}:{(labelPrinter.Port > 0 ? labelPrinter.Port : AppSocketOptions.DefaultPort)}");

		// Is it there? Opening and closing a connection says so, without printing
		PrinterStatus status = await printer.GetStatusAsync();
		Console.WriteLine($"{printer.Info.Name} is {status.State}");

		ZplLabel label = new ZplLabel(new ZplLabelSettings { WidthMillimeters = 102, LengthMillimeters = 152 })
			.Text(50, 50, $"Order {orderNumber}", ZplFont.Scalable(40))
			.Code128(50, 110, orderNumber, heightDots: 100);

		// Sent before this returns; two copies with the label's own count, as the printer applies no options
		IPrintJob job = await printer.SubmitAsync(label.ToPrintContent(copies: 2), new PrintOptions { JobName = $"Order {orderNumber}" });

		// Completed means sent: the printer doesn't say whether it printed
		PrintJobStatus jobStatus = await job.GetStatusAsync();
		Console.WriteLine($"Job {job.Id}: {jobStatus.State}. {jobStatus.StateMessage}");
	}
}
