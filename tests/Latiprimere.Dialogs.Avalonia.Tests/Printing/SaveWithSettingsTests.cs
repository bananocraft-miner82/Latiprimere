using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Printing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Choices.Builders;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Dialogs.Avalonia.Tests.Fixtures;
using Latiprimere.Preview;
using Latiprimere.Rendering;
using Latiprimere.Testing.Fakes;
using Latiprimere.Testing.Fixtures;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Printing;

/// <summary>
/// The dialog without its window, saving the document with the print settings chosen: when it can, and which settings
/// count (ADR 0098, D2 and D3).
/// </summary>
/// <param name="headless">Runs each test on Avalonia's UI thread.</param>
public sealed class SaveWithSettingsTests(HeadlessSessionFixture headless)
{
	/// <summary>An A4 page.</summary>
	private static readonly PageSize Page = new PageSize(595.28, 841.89);

	/// <summary>Lays out and places the pages: each document has four.</summary>
	private readonly ComposingRasterizer rasterizer = new ComposingRasterizer(Page, Page, Page, Page);

	/// <summary>The save window.</summary>
	private readonly MemoryPdfFilePicker picker = new MemoryPdfFilePicker();

	/// <summary>The papers the document was made for.</summary>
	private readonly List<MediaSize?> papers = [];

	/// <summary>The printer, which has every setting.</summary>
	private readonly OfficePrinter office = new OfficePrinter
	{
		Info = new PrinterInfo { Id = "test:office", Name = "Office", IsDefault = true },
		Capabilities = PrintFormSetupBuilder.EverythingPrinter
	};

	[Fact]
	public async Task GivenSettingsWhenSavedWithThemThenThoseThatShowOnAPageAreUsed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange: two pages to a sheet, of pages 2 to 4, in grey; and copies, typed wrong, which show on no page
			PrintDialogModel model = await this.StartAsync(new PrintOptions
			{
				JobName       = "Invoice",
				MediaSize     = MediaSize.Letter,
				PageRanges    = [new PageRange(2, 4)],
				PagesPerSheet = 2,
				ColorMode     = ColorMode.Monochrome
			});

			model.Form!.Main.Copies.Number = 100_000;

			// Act
			await model.SavePdfWithSettingsCommand.ExecuteAsync(null);

			// Assert
			IReadOnlyList<PdfSheet> sheets = Assert.Single(this.rasterizer.Sheets);
			Assert.Equal([1, 2, 3], sheets.SelectMany(sheet => sheet.Placements).Select(placement => placement.PageIndex));
			Assert.Equal([2, 1], sheets.Select(sheet => sheet.Placements.Count));
			Assert.Equal(612, Math.Min(sheets[0].Size.WidthPoints, sheets[0].Size.HeightPoints), 1.0);
			Assert.True(Assert.Single(this.rasterizer.Options)?.IsGrayscale);
			Assert.Equal(MediaSize.Letter, Assert.Single(this.papers));
			Assert.Equal("Invoice.pdf", Assert.Single(this.picker.Suggested));
			Assert.Equal(ComposingRasterizer.Composed, this.picker.File!.Content);
			Assert.NotNull(model.Job?.GetFeature<SavedPdf>());
			Assert.Empty(this.office.Submitted);
			Assert.True(model.Saving.IsCompletedSuccessfully);
		});
	}

	[Fact]
	public async Task GivenASaveWithSettingsUnderWayWhenWaitedForThenItIsNotOverYet()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource picking = new TaskCompletionSource();
			this.picker.Picking = picking.Task;
			PrintDialogModel model = await this.StartAsync();

			// Act
			Task saving = model.SavePdfWithSettingsCommand.ExecuteAsync(null);
			(bool IsOver, bool CanChange, bool CanSave) during = (model.Saving.IsCompleted, model.CanChange, model.SavePdfCommand.CanExecute(null));
			picking.SetResult();
			await saving;

			// Assert
			Assert.Equal((false, false, false), during);
			Assert.True(model.Saving.IsCompletedSuccessfully);
		});
	}

	[Fact]
	public async Task GivenPagesTypedWrongWhenSavedWithSettingsThenTheyArePointedOutFirst()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintDialogModel model = await this.StartAsync();
			List<PrintOptionKinds> found = [];
			model.ProblemFound += (sender, e) => found.Add(e);
			model.Form!.Main.Pages.Text = "3-1";

			// Act
			await model.SavePdfWithSettingsCommand.ExecuteAsync(null);
			DialogMessage? wrong = model.Message;
			model.Form.Main.Pages.Text = "1-3";

			// Assert
			Assert.Equal([PrintOptionKinds.PageRanges], found);
			Assert.NotNull(wrong);
			Assert.Null(model.Message);
			Assert.Empty(this.picker.Suggested);
		});
	}

	[Fact]
	public async Task GivenAPrinterThatGivesNoPaperWhenSavedWithSettingsThenTheUserIsAskedForIt()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficePrinter vague = new OfficePrinter { Info = this.office.Info, Capabilities = new PrinterCapabilities { MediaSizes = [MediaSize.A4] } };
			PrintDialogModel model = await this.StartAsync(printer: vague);
			List<PrintOptionKinds> found = [];
			model.ProblemFound += (sender, e) => found.Add(e);

			// Act
			await model.SavePdfWithSettingsCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(new DialogMessage(DialogStrings.SettingsPdfNoPaper), model.Message);
			Assert.Equal([PrintOptionKinds.MediaSize], found);
			Assert.Empty(this.picker.Suggested);
		});
	}

	[Fact]
	public async Task GivenNoPrinterWhenSavingIsOfferedThenItIsOnlyWithoutSettings()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(), PrintOptions.Default, null, new PrintPreview(this.rasterizer));

			// Act
			await model.StartAsync();

			// Assert
			Assert.Equal((true, false), (model.SavePdfCommand.CanExecute(null), model.SavePdfWithSettingsCommand.CanExecute(null)));
			Assert.Equal(DialogStrings.SettingsPdfNoPrinter, model.SettingsPdfProblem);
			Assert.Equal($"In its menu, “Save with selected print settings” isn't available. {DialogStrings.SettingsPdfNoPrinter}", model.SavePdfHelp);
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenNothingToPlacePagesWithWhenSavingIsOfferedThenItIsOnlyWithoutSettings(bool hasPreview)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange: no rasteriser at all, or one that only draws
			PrintPreview? preview = hasPreview ? new PrintPreview(new QuadrantRasterizer(Page)) : null;
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(this.office), PrintOptions.Default, null, preview);

			// Act
			await model.StartAsync();
			await model.Reading;

			// Assert
			Assert.Equal((true, false), (model.SavePdfCommand.CanExecute(null), model.SavePdfWithSettingsCommand.CanExecute(null)));
			Assert.Equal(DialogStrings.SettingsPdfUnavailable, model.SettingsPdfProblem);
		});
	}

	[Fact]
	public async Task GivenAPdfWithAPasswordWhenSavingIsOfferedThenItIsOnlyWithoutSettings()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintSource source = PrintSource.FromContent(PrintContent.FromPdf(new MemoryStream([1]), "secret"));

			// Act
			PrintDialogModel model = await this.StartAsync(source: source);

			// Assert
			Assert.Equal((true, false), (model.SavePdfCommand.CanExecute(null), model.SavePdfWithSettingsCommand.CanExecute(null)));
			Assert.Equal(DialogStrings.SettingsPdfPassword, model.SettingsPdfProblem);
		});
	}

	[Fact]
	public async Task GivenADocumentMadeWithAPasswordWhenSavedWithSettingsThenItIsRefusedAndTheFileIsAsItWas()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange: nobody knows before it is made
			PrintSource source = PrintSource.Create((_, _) => Task.FromResult(PrintContent.FromPdf(new MemoryStream([1]), "secret")));
			PrintDialogModel model = await this.StartAsync(source: source);

			// Act
			await model.SavePdfWithSettingsCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(new DialogMessage(DialogStrings.FailureSaving, DialogStrings.SettingsPdfPassword), model.Message);
			Assert.Equal(0, this.picker.File!.Opened);
			Assert.Empty(this.rasterizer.Sheets);
			Assert.Null(model.Job);
		});
	}

	[Fact]
	public async Task GivenAPdfThatCannotBeLaidOutWhenSavedWithSettingsThenTheDialogSaysWhyAndTheFileIsAsItWas()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.rasterizer.Failure = new PrintException("Page 1 of the PDF has a hidden layer.");
			PrintDialogModel model = await this.StartAsync();

			// Act
			await model.SavePdfWithSettingsCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(new DialogMessage(DialogStrings.FailureSaving, "Page 1 of the PDF has a hidden layer."), model.Message);
			Assert.Equal(0, this.picker.File!.Opened);
			Assert.True(model.CanChange);
		});
	}

	[Fact]
	public async Task GivenAPrinterThatSaysWhereItPrintsOnlyWhenAskedWhenAnImageIsSavedThenItsMarginsAreUsed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange: a Windows queue is asked for each paper; another printer lists its margins, or says nothing of them
			PageMargins wide = new PageMargins { TopMillimeters = 20, RightMillimeters = 20, BottomMillimeters = 20, LeftMillimeters = 20 };
			PrintableArea area = new PrintableArea { Size = MediaSize.A4, Margins = wide };
			PrinterCapabilities capabilities = new PrinterCapabilities { DefaultMediaSize = MediaSize.A4 };

			OfficePrinter[] printers =
			[
				new OfficePrinter { Info = this.office.Info, Capabilities = capabilities, Area = area },
				new OfficePrinter { Info = this.office.Info, Capabilities = capabilities with { PrintableAreas = [area] } },
				new OfficePrinter { Info = this.office.Info, Capabilities = capabilities }
			];

			// Act
			foreach (OfficePrinter printer in printers)
			{
				using FileStream photo = TestDocuments.Open(TestDocuments.PhotoPng);
				PrintDialogModel model = await this.StartAsync(new PrintOptions { Scaling = ScalingMode.Fit }, PrintSource.FromContent(PrintContent.FromPng(photo)), printer);
				await model.SavePdfWithSettingsCommand.ExecuteAsync(null);
			}

			// Assert
			List<byte[]> made = this.rasterizer.Documents;
			Assert.Equal(3, made.Count);
			Assert.Equal(made[1], made[0]);
			Assert.NotEqual(made[2], made[0]);
		});
	}

	/// <summary>Makes the dialog, and reads its printer.</summary>
	private async Task<PrintDialogModel> StartAsync(PrintOptions? options = null, PrintSource? source = null, OfficePrinter? printer = null)
	{
		PrintDialogModel model = this.MakeModel(new OfficeCatalog(printer ?? this.office), options ?? PrintOptions.Default, source, new PrintPreview(this.rasterizer));
		await model.StartAsync();
		await model.Reading;

		return model;
	}

	/// <summary>Makes the dialog, for a document made for each paper unless given another.</summary>
	private PrintDialogModel MakeModel(OfficeCatalog catalog, PrintOptions options, PrintSource? source, PrintPreview? preview)
	{
		PrintSource made = PrintSource.Create((asked, _) =>
		{
			this.papers.Add(asked.MediaSize);

			return Task.FromResult(PrintContent.FromPdf(new MemoryStream([1, 2, 3])));
		});

		return new PrintDialogModel(new PrintDialogSetup
		{
			Catalog = catalog,
			Source = source ?? made,
			Options = options,
			Offered = OptionGroups.Usual,
			IsPrinting = true,
			Preview = preview,
			Memory = new DialogMemory()
		})
		{
			FilePicker = this.picker
		};
	}
}
