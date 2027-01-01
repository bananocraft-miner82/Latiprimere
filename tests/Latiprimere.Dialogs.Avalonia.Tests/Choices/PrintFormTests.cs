using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Choices.Builders;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Choices;

public sealed class PrintFormTests
{
	/// <summary>What is offered on a printer that says nothing about itself (ADR 0096, D5).</summary>
	private const PrintOptionKinds OfferedUnsaid = PrintOptionKinds.Copies | PrintOptionKinds.Collate | PrintOptionKinds.PageRanges
												   | PrintOptionKinds.MediaSize | PrintOptionKinds.Orientation | PrintOptionKinds.Scaling;

	/// <summary>Gets every setting the dialog can offer.</summary>
	public static TheoryData<PrintOptionKinds> Kinds
	{
		get
		{
			return new TheoryData<PrintOptionKinds>
			(
				Enum.GetValues<PrintOptionKinds>().Where(kind => kind != PrintOptionKinds.None && OptionGroups.All.HasFlag(kind))
			);
		}
	}

	[Theory]
	[MemberData(nameof(Kinds))]
	public void GivenAPrinterThatHasTheSettingWhenMadeThenItIsOffered(PrintOptionKinds kind)
	{
		// Arrange — each setting in turn, on a printer that has them all, and an image, which can be scaled
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithFormat(DocumentFormat.Png);

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		Assert.True(PrintFormTests.Find(form, kind).IsOffered);
	}

	[Theory]
	[MemberData(nameof(Kinds))]
	public void GivenAPrintSystemThatDoesNotApplyTheSettingWhenMadeThenItIsLeftOut(PrintOptionKinds kind)
	{
		// Arrange — each setting in turn, on a printer that has them all, behind a print system that applies all but it
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithApplied(PrintFormSetupBuilder.AllKinds & ~kind)
			.WithFormat(DocumentFormat.Png);

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		Assert.False(PrintFormTests.Find(form, kind).IsOffered);
		Assert.Null(form.Notice);
	}

	[Theory]
	[MemberData(nameof(Kinds))]
	public void GivenAPrinterThatDoesNotSayWhenMadeThenOnlyTheUsualSettingsAreOffered(PrintOptionKinds kind)
	{
		// Arrange — each setting in turn, on a printer that says nothing about itself
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder().WithFormat(DocumentFormat.Png);

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		Assert.Equal(PrintFormTests.OfferedUnsaid.HasFlag(kind), PrintFormTests.Find(form, kind).IsOffered);
	}

	[Theory]
	[MemberData(nameof(Kinds))]
	public void GivenAStartingValueThePrinterTakesWhenBuiltThenTheJobHasIt(PrintOptionKinds kind)
	{
		// Arrange — each setting in turn, with everything set but a booklet, which excludes some of the others
		PrintOptions start = PrintFormTests.SetFor(kind);
		PrintForm form = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithFormat(DocumentFormat.Png)
			.WithStart(start)
			.BuildForm();

		// Act
		PrintFormResult result = form.Build();

		// Assert
		Assert.Empty(result.Problems);
		Assert.Null(form.Notice);
		Assert.Equal(OptionReader.Read(start, kind), OptionReader.Read(result.Options!, kind));
	}

	[Theory]
	[MemberData(nameof(Kinds))]
	public void GivenAStartingValueThatIsNotPossibleWhenBuiltThenItIsThePrintersDefaultAndSaysSo(PrintOptionKinds kind)
	{
		// Arrange — each setting in turn, set, behind a print system that applies all but it
		PrintForm form = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithApplied(PrintFormSetupBuilder.AllKinds & ~kind)
			.WithFormat(DocumentFormat.Png)
			.WithStart(PrintFormTests.SetFor(kind))
			.BuildForm();

		// Act
		PrintFormResult result = form.Build();

		// Assert
		Assert.Equal(kind, form.Unavailable);
		Assert.Contains(OptionNames.GetTitle(kind), form.Notice, StringComparison.Ordinal);
		Assert.Equal(OptionReader.Read(PrintOptions.Default, kind), OptionReader.Read(result.Options!, kind));
	}

	[Theory]
	[MemberData(nameof(Kinds))]
	public void GivenAValueForASettingTheAppDoesNotOfferWhenBuiltThenItIsKeptWhateverThePrinter(PrintOptionKinds kind)
	{
		// Arrange — each setting in turn, set but not offered, on a print system that applies none of them
		PrintOptions start = PrintFormTests.SetFor(kind);
		PrintForm form = new PrintFormSetupBuilder()
			.WithApplied(PrintOptionKinds.None)
			.WithOffered(OptionGroups.All & ~kind)
			.WithStart(start)
			.BuildForm();

		// Act
		PrintFormResult result = form.Build();

		// Assert
		Assert.False(PrintFormTests.Find(form, kind).IsOffered);
		Assert.Equal(OptionReader.Read(start, kind), OptionReader.Read(result.Options!, kind));
	}

	[Fact]
	public void GivenAnAppThatDoesNotSayWhatToOfferWhenMadeThenOfficeLabelAndVendorSettingsAreHidden()
	{
		// Arrange
		PrintFormSetup setup = new PrintFormSetup
		{
			Capabilities = PrintFormSetupBuilder.EverythingPrinter,
			Applied = PrintFormSetupBuilder.AllKinds,
			Format = DocumentFormat.Png
		};

		// Act
		PrintForm form = new PrintForm(setup);

		// Assert
		Assert.All(form.Main.All.Concat(form.More.All), option => Assert.True(option.IsOffered));
		Assert.All(form.Office.All.Concat(form.Label.All).Append(form.VendorSettings), option => Assert.False(option.IsOffered));
	}

	[Fact]
	public void GivenNothingChosenWhenBuiltThenTheOptionsAreTheDefaults()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithFormat(DocumentFormat.Png)
			.BuildForm();

		// Act
		PrintOptions options = form.Build().Options!;

		// Assert
		Assert.All
		(
			PrintFormTests.Kinds,
			row => Assert.Equal(OptionReader.Read(PrintOptions.Default, row.Data), OptionReader.Read(options, row.Data))
		);
	}

	[Fact]
	public void GivenAJobNameWhenThePrintSystemHasNoUseForItThenItIsLeftOutWithoutANotice()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder()
			.WithApplied(PrintFormSetupBuilder.AllKinds & ~PrintOptionKinds.JobName)
			.WithStart(new PrintOptions { JobName = "Invoice", OutputFile = "out.prn" })
			.BuildForm();

		// Act
		PrintFormResult result = form.Build();

		// Assert
		Assert.Null(result.Options!.JobName);
		Assert.Equal("out.prn", result.Options.OutputFile);
		Assert.Null(form.Notice);
	}

	[Fact]
	public void GivenRawDataWhenMadeThenOnlyCopiesAreOffered()
	{
		// Arrange
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithFormat(DocumentFormat.Raw);

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		FormOption option = Assert.Single(form.All, option => option.IsOffered);
		Assert.Equal(PrintOptionKinds.Copies, option.Kind);
	}

	[Fact]
	public void GivenRawDataWhenTheAppSetsWhatIsRefusedForItThenThatIsLeftOutAndTheRestKept()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithFormat(DocumentFormat.Raw)
			.WithStart(new PrintOptions { PageRanges = [new PageRange(1, 2)], PagesPerSheet = 2, Booklet = true, Duplex = DuplexMode.LongEdge })
			.BuildForm();

		// Act
		PrintFormResult result = form.Build();

		// Assert
		Assert.Equal(OptionGroups.NeverForRawData, form.Unavailable);
		Assert.Empty(result.Options!.PageRanges);
		Assert.Equal(1, result.Options.PagesPerSheet);
		Assert.False(result.Options.Booklet);
		Assert.Equal(DuplexMode.LongEdge, result.Options.Duplex);
	}

	[Theory]
	[InlineData(DocumentFormat.Jpeg, true)]
	[InlineData(DocumentFormat.Png, true)]
	[InlineData(DocumentFormat.Pdf, false)]
	[InlineData(DocumentFormat.Text, false)]
	[InlineData(null, false)]
	public void GivenADocumentWhenMadeThenScalingIsOfferedForImagesOnly(DocumentFormat? format, bool expected)
	{
		// Arrange — the document's format, null for a dialog with no document, and whether scaling is offered
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder().WithFormat(format);

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		Assert.Equal(expected, form.More.Scaling.IsOffered);
	}

	[Fact]
	public void GivenABookletWhenBuiltThenSidesPagesPerSheetAndCollatingAreLeftToIt()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithStart(new PrintOptions { Copies = 2, Duplex = DuplexMode.LongEdge, PagesPerSheet = 4, Collate = false })
			.BuildForm();

		// Act
		form.More.Booklet.IsTicked = true;
		PrintOptions booklet = form.Build().Options!;
		bool[] enabled = [form.Main.Sides.IsEnabled, form.More.PagesPerSheet.IsEnabled, form.Main.Collate.IsEnabled];
		form.More.Booklet.IsTicked = false;
		PrintOptions sheets = form.Build().Options!;

		// Assert
		Assert.True(booklet.Booklet);
		Assert.Equal(DuplexMode.PrinterDefault, booklet.Duplex);
		Assert.Equal(1, booklet.PagesPerSheet);
		Assert.Null(booklet.Collate);
		Assert.Equal([false, false, false], enabled);
		Assert.Equal(DuplexMode.LongEdge, sheets.Duplex);
		Assert.Equal(4, sheets.PagesPerSheet);
		Assert.False(sheets.Collate);
	}

	[Theory]
	[InlineData(1, false)]
	[InlineData(2, true)]
	public void GivenCopiesWhenChangedThenCollatingCanBeChosenForMoreThanOne(int copies, bool expected)
	{
		// Arrange — the copies typed, and whether collating can be chosen
		PrintForm form = new PrintFormSetupBuilder().WithStart(new PrintOptions { Collate = true }).BuildForm();

		// Act
		form.Main.Copies.Number = copies;

		// Assert
		Assert.Equal(expected, form.Main.Collate.IsEnabled);
		Assert.Equal(expected ? true : null, form.Build().Options!.Collate);
	}

	[Theory]
	[InlineData(1, false)]
	[InlineData(2, true)]
	[InlineData(null, true)]
	public void GivenAPrinterWhenItMakesNoCopiesThenCollatingIsNotOfferedEither(int? maxCopies, bool expected)
	{
		// Act
		PrintForm form = new PrintFormSetupBuilder().WithCapabilities(new PrinterCapabilities { MaxCopies = maxCopies }).BuildForm();

		// Assert
		Assert.Equal((expected, expected), (form.Main.Copies.IsOffered, form.Main.Collate.IsOffered));
	}

	[Fact]
	public void GivenCopiesWhenCollatingIsLeftAloneThenItIsNamedAsCollatedAndLeftUnset()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder().WithStart(new PrintOptions { Copies = 2 }).BuildForm();

		// Act
		string label = form.Main.Collate.Choices[0].Label;

		// Assert
		Assert.Equal(DialogStrings.CollateDefault, label);
		Assert.Null(form.Build().Options!.Collate);
	}

	[Fact]
	public void GivenBorderlessTickedWhenThePaperCannotBePrintedToTheEdgeThenItIsNotUsedAndSaysSo()
	{
		// Arrange — A4 can be printed to the edge, A5 can't
		PrintForm form = new PrintFormSetupBuilder().WithCapabilities(PrintFormSetupBuilder.EverythingPrinter).BuildForm();
		form.More.Borderless.IsTicked = true;

		// Act
		form.Main.Paper.Selected = form.Main.Paper.Choices.Single(choice => Equals(choice.Value, MediaSize.A5));
		bool isOffered = form.More.Borderless.IsOffered;
		PrintOptions onA5 = form.Build().Options!;
		PrintOptionKinds unavailable = form.Unavailable;
		form.Main.Paper.Selected = form.Main.Paper.Choices[0];

		// Assert
		Assert.False(isOffered);
		Assert.False(onA5.Borderless);
		Assert.Equal(PrintOptionKinds.Borderless, unavailable);
		Assert.True(form.Build().Options!.Borderless);
		Assert.Null(form.Notice);
	}

	[Fact]
	public void GivenAPrinterThatGivesAreasOnlyWhenAskedWhenTheAreaArrivesThenBorderlessIsOffered()
	{
		// Arrange — as a Windows printer, whose capabilities have no areas
		PrintForm form = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter with { PrintableAreas = [] })
			.BuildForm();
		bool isOfferedBefore = form.More.Borderless.IsOffered;

		// Act
		form.Area = PrintFormSetupBuilder.MakeArea(MediaSize.A4, true);

		// Assert
		Assert.False(isOfferedBefore);
		Assert.True(form.More.Borderless.IsOffered);
	}

	[Fact]
	public void GivenBorderlessTickedWhenTheNewPapersAreaIsNotReadYetThenItIsKept()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter with { PrintableAreas = [] })
			.BuildForm();
		form.Area = PrintFormSetupBuilder.MakeArea(MediaSize.A4, true);
		form.More.Borderless.IsTicked = true;

		// Act
		form.Main.Paper.Selected = form.Main.Paper.Choices.Single(choice => Equals(choice.Value, MediaSize.A5));

		// Assert
		Assert.Null(form.Area);
		Assert.True(form.More.Borderless.IsOffered);
		Assert.True(form.Build().Options!.Borderless);
	}

	[Theory]
	[InlineData("windows:Office", "tray", true)]
	[InlineData("windows:Office", "driver", true)]
	[InlineData("windows:Office", "file", true)]
	[InlineData("windows:Office", "nothing", false)]
	[InlineData("ipp:ipp://printer.example/ipp/print", "tray", false)]
	[InlineData("ipp:ipp://printer.example/ipp/print", "driver", false)]
	public void GivenAPinWhenTheJobMustGoThroughAWindowsQueueThenItIsAProblem(string printerId, string with, bool isProblem)
	{
		// Arrange — the printer, what else is set, and whether a PIN can't go with it
		PrintOptions pin = new PrintOptions { ReleasePin = "1234" };
		PrintOptions start = with switch
		{
			"tray" => pin with { InputTray = new InputTray { Id = "tray-1", Name = "Tray 1" } },
			"driver" => pin with { VendorOptions = new Dictionary<string, string> { ["windows:devmode"] = "AAAA" } },
			"file" => pin with { OutputFile = "out.prn" },
			_ => pin
		};
		PrintForm form = new PrintFormSetupBuilder()
			.WithPrinterId(printerId)
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithStart(start)
			.BuildForm();

		// Act
		PrintFormResult result = form.Build();

		// Assert
		Assert.Equal(isProblem ? [PrintOptionKinds.ReleasePin] : [], result.Problems.Select(problem => problem.Kind));
		Assert.Equal(isProblem, result.Options is null);
	}

	[Fact]
	public void GivenSeveralThingsWrongWhenBuiltThenEachIsNamed()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder().WithCapabilities(PrintFormSetupBuilder.EverythingPrinter).BuildForm();
		form.Main.Copies.Number = null;
		form.Main.Pages.Text = "seven";
		form.Office.Pin.Text = "12345";
		form.Label.Speed.Speed = 500;

		// Act
		PrintFormResult result = form.Build();

		// Assert
		Assert.Null(result.Options);
		Assert.Equal
		(
			[PrintOptionKinds.Copies, PrintOptionKinds.PageRanges, PrintOptionKinds.ReleasePin, PrintOptionKinds.PrintSpeed],
			result.Problems.Select(problem => problem.Kind)
		);
	}

	[Fact]
	public void GivenAKeyPrintOptionsRefusesWhenBuiltThenItIsAProblemRatherThanAnException()
	{
		// Arrange — a print system whose own keys PrintOptions doesn't know
		VendorOption unknown = PrintFormSetupBuilder.InkOption with { Key = "other:ink" };
		PrintForm form = new PrintFormSetupBuilder().WithCapabilities(new PrinterCapabilities { VendorOptions = [unknown] }).BuildForm();
		form.VendorSettings.Settings[0].Selected = form.VendorSettings.Settings[0].Choices[1];

		// Act
		PrintFormResult result = form.Build();

		// Assert
		Assert.Null(result.Options);
		Assert.Equal(PrintOptionKinds.None, Assert.Single(result.Problems).Kind);
	}

	[Fact]
	public void GivenAnyChoiceWhenChangedThenTheFormSaysSo()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder().WithCapabilities(PrintFormSetupBuilder.EverythingPrinter).BuildForm();
		int changes = 0;
		form.Changed += (sender, e) => changes++;

		// Act
		form.Main.Copies.Number = 2;
		form.Main.Sides.Selected = form.Main.Sides.Choices[1];
		form.More.Finishings.Choices[0].IsTicked = true;
		form.VendorSettings.Settings[0].Selected = form.VendorSettings.Settings[0].Choices[1];

		// Assert
		Assert.Equal(4, changes);
	}

	[Fact]
	public void GivenACustomPaperWhenItsAreaIsNeededThenTheEffectivePaperIsTheTypedSize()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder().WithCapabilities(PrintFormSetupBuilder.EverythingPrinter).BuildForm();
		MediaSize? standard = form.EffectivePaper;

		// Act
		form.Main.Paper.Selected = form.Main.Paper.Choices[^1];
		MediaSize? untyped = form.EffectivePaper;
		form.Main.Paper.CustomWidth = 100;
		form.Main.Paper.CustomHeight = 150;

		// Assert
		Assert.Equal(MediaSize.A4, standard);
		Assert.Null(untyped);
		Assert.Equal(MediaSize.Custom(100, 150), form.EffectivePaper);
		Assert.Equal(MediaSize.Custom(100, 150), form.Build().Options!.MediaSize);
	}

	[Fact]
	public void GivenANoticeWhenReadThenItIsInTheDialogsWords()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder()
			.WithCapabilities(new PrinterCapabilities { SupportsBooklet = false, SupportsHoldingJobs = false })
			.WithStart(new PrintOptions { Booklet = true, Hold = true })
			.BuildForm();

		// Act
		string? notice = form.Notice;

		// Assert
		Assert.Equal(DialogStrings.FormatNoticeUnavailable($"{DialogStrings.OptionHold}, {DialogStrings.OptionBooklet}"), notice);
	}

	/// <summary>Finds a setting on the form.</summary>
	private static FormOption Find(PrintForm form, PrintOptionKinds kind)
	{
		return form.All.Single(option => option.Kind == kind);
	}

	/// <summary>Gives options that set a setting: everything at once, or a booklet alone, as it excludes some of the others.</summary>
	private static PrintOptions SetFor(PrintOptionKinds kind)
	{
		return kind == PrintOptionKinds.Booklet ? new PrintOptions { Booklet = true } : PrintFormSetupBuilder.EverythingSet;
	}
}
