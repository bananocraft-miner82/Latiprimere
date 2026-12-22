using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.Documents;
using Latiprimere.Documents.Templates;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "Print an invoice from your own class": an <see cref="Invoice"/> given to the designer as sample
/// data, then printed, and saved as PDF, through the template designed for it.
/// </summary>
internal static class PrintingInvoices
{
	/// <summary>
	/// Writes an invoice as JSON, for the designer to fill the pages with.
	/// </summary>
	/// <param name="invoice">The invoice.</param>
	/// <param name="path">The <c>.json</c> file to write.</param>
	public static void SaveSampleData(Invoice invoice, string path)
	{
		File.WriteAllText(path, JsonSerializer.Serialize(invoice, SampleDataJson.Default.Invoice));
	}

	/// <summary>
	/// Prints an invoice through its template.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="templatePath">The <c>.lpdt</c> file designed for it.</param>
	/// <param name="invoice">The invoice.</param>
	/// <returns>A task that completes when the invoice has been sent.</returns>
	public static async Task PrintAsync(IPrinter printer, string templatePath, Invoice invoice)
	{
		using FileStream file = File.OpenRead(templatePath);
		DocumentTemplate<Invoice> template = DocumentTemplate.Load(file, InvoiceModels.Default.Invoice);

		IPrintJob job = await printer.PrintAsync(template, invoice);

		Console.WriteLine($"Sent invoice {invoice.Number} as job {job.Id}");
	}

	/// <summary>
	/// Saves an invoice as PDF through its template, such as to send it by email.
	/// </summary>
	/// <param name="templatePath">The <c>.lpdt</c> file designed for it.</param>
	/// <param name="invoice">The invoice.</param>
	/// <param name="pdfPath">The PDF to write.</param>
	public static void SavePdf(string templatePath, Invoice invoice, string pdfPath)
	{
		using FileStream file = File.OpenRead(templatePath);
		DocumentTemplate<Invoice> template = DocumentTemplate.Load(file, InvoiceModels.Default.Invoice);

		using FileStream pdf = File.Create(pdfPath);
		template.Build(invoice).WritePdf(pdf);
	}
}
