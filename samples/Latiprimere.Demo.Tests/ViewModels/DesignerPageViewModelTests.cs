using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.ViewModels.Printers;
using Latiprimere.Demo.ViewModels.Printing;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels;

/// <summary>
/// The Designer page (ADR 0081, D1): the demo's samples opened in the designer, and what's designed handed to a
/// printer's Print tab.
/// </summary>
public sealed class DesignerPageViewModelTests
{
	[Fact]
	public void GivenThePageShownWhenTheDesignerIsReadyThenThePackingSlipOpensWithItsSampleDataOnce()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		FakeDesignerHost designer = new FakeDesignerHost();
		DesignerPageViewModel page = new DesignerPageViewModel(new DemoPaths(folder.FullPath), new FakeViewServices(), new DesignHandoff()) { Designer = designer };

		// Act
		page.OnDesignerShown();
		page.OnDesignerShown();

		// Assert
		DocumentTemplate opened = Assert.Single(designer.Opened);
		Assert.Contains("Lines", opened.Paths);
		Assert.Single(designer.SampleData);
		Assert.Equal(DocumentSamples.PackingSlip, page.SelectedSample.Value);
	}

	/// <summary>
	/// The built samples open as templates without placeholders, and need no sample data.
	/// </summary>
	/// <param name="name">The sample.</param>
	[Theory]
	[InlineData(DocumentSamples.Invoice)]
	[InlineData(DocumentSamples.ShippingLabel)]
	[InlineData(DocumentSamples.ThankYouNote)]
	public void GivenABuiltSampleChosenWhenOpenedThenItOpensWithoutPlaceholders(string name)
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		FakeDesignerHost designer = new FakeDesignerHost();
		DesignerPageViewModel page = new DesignerPageViewModel(new DemoPaths(folder.FullPath), new FakeViewServices(), new DesignHandoff()) { Designer = designer };
		page.SelectedSample = page.Samples.Single(choice => (string?)choice.Value == name);

		// Act
		page.OpenSampleCommand.Execute(null);

		// Assert
		DocumentTemplate opened = Assert.Single(designer.Opened);
		Assert.Empty(opened.Paths);
		Assert.Empty(designer.SampleData);
	}

	[Fact]
	public void GivenATemplateFileThatIsntOneWhenOpenedThenThePageSaysWhy()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		string path = Path.Combine(folder.FullPath, "broken.lpdt");
		File.WriteAllText(path, "not a template");
		FakeDesignerHost designer = new FakeDesignerHost();
		DesignerPageViewModel page = new DesignerPageViewModel(new DemoPaths(folder.FullPath), new FakeViewServices { FileToPrint = path }, new DesignHandoff()) { Designer = designer };

		// Act
		page.OpenFileCommand.Execute(null);

		// Assert
		Assert.Empty(designer.Opened);
		Assert.Contains("broken.lpdt", page.Problem, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenADesignWhenPrintedThenItIsSavedAndOffered()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		FakeDesignerHost designer = new FakeDesignerHost();
		DesignHandoff handoff = new DesignHandoff();
		int offered = 0;
		handoff.Offered += (sender, e) => offered++;
		DesignerPageViewModel page = new DesignerPageViewModel(new DemoPaths(folder.FullPath), new FakeViewServices(), handoff) { Designer = designer };
		page.OnDesignerShown();

		// Act
		page.PrintCommand.Execute(null);

		// Assert
		string saved = Path.Combine(folder.FullPath, DesignerPageViewModel.DesignedFileName);
		Assert.Equal(1, offered);
		Assert.Equal(saved, handoff.Pending);
		using FileStream stream = File.OpenRead(saved);
		Assert.Equal(designer.Opened[0].Paths, DocumentTemplate.Load(stream).Paths);
	}

	[Fact]
	public async Task GivenADesignOfferedWhenAPrinterOpensThenItsPrintTabOpensWithTheTemplateOnce()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		string path = Path.Combine(folder.FullPath, DesignerPageViewModel.DesignedFileName);
		using (FileStream stream = File.Create(path))
		{
			DocumentSamples.CreateTemplate().Save(stream);
		}

		DesignHandoff handoff = new DesignHandoff();
		handoff.Offer(path);
		FakePrinter printer = TestPrinters.Printer("office");
		PrinterViewServices services = TestPrinters.ViewServices(new FakeViewServices()) with { Handoff = handoff };
		using PrinterDetailViewModel detail = new PrinterDetailViewModel(new PrinterItemViewModel(printer.Info), printer, services);

		// Act
		detail.Activate();
		await detail.ActivationTask;
		PrintTabViewModel printTab = Assert.IsType<PrintTabViewModel>(detail.SelectedTab);
		await printTab.ActivationTask;

		// Assert
		Assert.True(printTab.IsActive);
		Assert.Equal(path, printTab.Content.FilePath);
		Assert.Null(handoff.Pending);
	}
}
