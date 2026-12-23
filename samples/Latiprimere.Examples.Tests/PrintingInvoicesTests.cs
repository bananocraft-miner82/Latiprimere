using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Latiprimere;
using LatiprimereExamples.Tests.Fakes;
using Xunit;

namespace LatiprimereExamples.Tests;

/// <summary>
/// The code of "Print an invoice from your own class": an invoice through its template, to a printer and as PDF, and
/// as sample data for the designer.
/// </summary>
public sealed class PrintingInvoicesTests : IDisposable
{
	/// <summary>The invoice's template, as the designer saves one.</summary>
	private static readonly string Template = Path.Combine(AppContext.BaseDirectory, "Templates", "invoice.lpdt");

	/// <summary>A folder of the test's own.</summary>
	private readonly string folder = Directory.CreateTempSubdirectory("latiprimere-examples-").FullName;

	[Fact]
	public async Task GivenAnInvoiceWhenPrintedThenOnePdfIsSentOnTheTemplatesPaper()
	{
		// Arrange
		FakePrinter printer = new FakePrinter("test:office", "Office");

		// Act
		await PrintingInvoices.PrintAsync(printer, PrintingInvoicesTests.Template, StarterTemplates.SampleInvoice);

		// Assert
		SubmittedJob job = Assert.Single(printer.SubmittedJobs);
		Assert.Equal(DocumentFormat.Pdf, job.Format);
		Assert.Equal(MediaSize.A4, job.Options.MediaSize);
		Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(job.Document.Take(5).ToArray()), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAnInvoiceWhenSavedThenThereIsAPdfAndItsSampleDataHasItsTotals()
	{
		// Arrange
		string pdf = Path.Combine(this.folder, "invoice.pdf");
		string json = Path.Combine(this.folder, "invoice.json");

		// Act
		PrintingInvoices.SavePdf(PrintingInvoicesTests.Template, StarterTemplates.SampleInvoice, pdf);
		PrintingInvoices.SaveSampleData(StarterTemplates.SampleInvoice, json);

		// Assert
		Assert.True(new FileInfo(pdf).Length > 0);
		Assert.Contains("\"Total\":", File.ReadAllText(json), StringComparison.Ordinal);
	}

	/// <summary>
	/// Deletes the test's folder.
	/// </summary>
	public void Dispose()
	{
		Directory.Delete(this.folder, recursive: true);
	}
}
