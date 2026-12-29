using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Printing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Dialogs.Avalonia.Tests.Fixtures;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Printing;

/// <summary>
/// The settings window of a printer's driver, opened from the dialog (ADR 0096, D7).
/// </summary>
/// <param name="headless">Runs each test on Avalonia's UI thread.</param>
public sealed class DriverSettingsTests(HeadlessSessionFixture headless)
{
	private readonly DialogMemory memory = new DialogMemory();

	private readonly OfficePrinter office = new OfficePrinter
	{
		Info = new PrinterInfo { Id = "windows:office", Name = "Office", IsDefault = true },
		Capabilities = new PrinterCapabilities
		{
			DefaultMediaSize = MediaSize.A4,
			MediaSizes = [MediaSize.A4, MediaSize.A5],
			DuplexModes = [DuplexMode.OneSided, DuplexMode.LongEdge],
			MaxReleasePinLength = 8
		}
	};

	[Fact]
	public async Task GivenChangesInTheWindowWhenAcceptedThenTheDialogShowsThemAndPrintsWithThem()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintOptions? started = null;

			this.office.ChangingSettings = (options, _) =>
			{
				started = options;

				return Task.FromResult<PrintOptions?>(WithDriver(options with { MediaSize = MediaSize.A5, Duplex = DuplexMode.LongEdge }));
			};

			PrintDialogModel model = await this.StartAsync();
			model.Form!.Main.Copies.Number = 2;

			// Act
			await model.ShowSettingsCommand.ExecuteAsync(null);
			object? paper = model.Form.Main.Paper.Value;
			object? previewed = model.PreviewOptions?.MediaSize;
			bool isUsed = model.HasDriverSettings;
			await model.SubmitCommand.ExecuteAsync(null);

			// Assert
			PrintOptions sent = Assert.Single(this.office.Submitted).Options;
			Assert.Equal(2, started?.Copies);
			Assert.Equal((MediaSize.A5, MediaSize.A5, true), (paper, previewed, isUsed));
			Assert.Equal((MediaSize.A5, DuplexMode.LongEdge, 2), (sent.MediaSize, sent.Duplex, sent.Copies));
			Assert.Equal("chosen", sent.VendorOptions["windows:devmode"]);
		});
	}

	[Fact]
	public async Task GivenDriverSettingsWhenResetThenOnlyWhatTheDialogShowsStays()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.office.ChangingSettings = (options, _) =>
				Task.FromResult<PrintOptions?>(WithDriver(options with { MediaSize = MediaSize.A5 }));
			PrintDialogModel model = await this.StartAsync();
			await model.ShowSettingsCommand.ExecuteAsync(null);

			// Act
			model.ResetSettingsCommand.Execute(null);

			// Assert
			PrintOptions options = model.Form!.Build().Options!;
			Assert.False(model.HasDriverSettings);
			Assert.Empty(options.VendorOptions);
			Assert.Equal(MediaSize.A5, options.MediaSize);
		});
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenTheWindowWhenCancelledOrUnchangedThenNothingChanges(bool isCancelled)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.office.ChangingSettings = (options, _) => Task.FromResult(isCancelled ? null : options);
			PrintDialogModel model = await this.StartAsync();
			PrintForm form = model.Form!;

			// Act
			await model.ShowSettingsCommand.ExecuteAsync(null);

			// Assert
			Assert.Same(form, model.Form);
			Assert.False(model.HasDriverSettings);
			Assert.Null(model.Message);
			Assert.True(model.CanChange);
		});
	}

	[Fact]
	public async Task GivenAPinWhenDriverSettingsAreChosenThenTheDialogSaysTheyCannotGoTogether()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.office.ChangingSettings = (options, _) => Task.FromResult<PrintOptions?>(WithDriver(options));
			PrintDialogModel model = await this.StartAsync(OptionGroups.Usual | PrintOptionKinds.ReleasePin);
			model.Form!.Office.Pin.Text = "1234";

			// Act
			await model.ShowSettingsCommand.ExecuteAsync(null);
			DialogMessage? conflict = model.Message;
			model.ResetSettingsCommand.Execute(null);

			// Assert — and the PIN is still there once they are reset
			Assert.NotNull(conflict);
			Assert.Null(model.Message);
			Assert.Equal("1234", model.Form.Build().Options?.ReleasePin);
		});
	}

	[Fact]
	public async Task GivenASettingTheAppInsistsOnWhenChangedInTheWindowThenItStaysAndTheUserIsTold()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — two-sided is set and not offered; the size is neither
			this.office.ChangingSettings = (options, _) =>
				Task.FromResult<PrintOptions?>(WithDriver(options with { Duplex = DuplexMode.OneSided, MediaSize = MediaSize.A5 }));
			PrintDialogModel model = await this.StartAsync(PrintOptionKinds.Copies, new PrintOptions { Duplex = DuplexMode.LongEdge });

			// Act
			await model.ShowSettingsCommand.ExecuteAsync(null);
			PrintOptions options = model.Form!.Build().Options!;

			// Assert
			Assert.Equal((DuplexMode.LongEdge, MediaSize.A5), (options.Duplex, options.MediaSize));
			Assert.Equal(DialogStrings.FormatSettingsKept(OptionNames.GetTitle(PrintOptionKinds.Duplex)), model.Message?.Title);
		});
	}

	[Fact]
	public async Task GivenAFailingDriverWhenTheWindowIsAskedForThenTheDialogSaysWhyAndGoesOn()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.office.ChangingSettings = (_, _) => throw new PrintException("The driver failed.");
			PrintDialogModel model = await this.StartAsync();

			// Act
			await model.ShowSettingsCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(new DialogMessage(DialogStrings.FailureSettings, "The driver failed."), model.Message);
			Assert.True(model.SubmitCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenTheWindowOpenWhenTheDialogIsCancelledThenItIsClosedFirst()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource<PrintOptions?> window = new TaskCompletionSource<PrintOptions?>();
			bool isAskedToClose = false;

			this.office.ChangingSettings = (_, cancellationToken) =>
			{
				cancellationToken.Register(() => isAskedToClose = true);

				return window.Task;
			};

			PrintDialogModel model = await this.StartAsync();
			int closed = 0;
			model.CloseRequested += (sender, e) => closed++;

			// Act
			Task showing = model.ShowSettingsCommand.ExecuteAsync(null);
			(bool, bool, bool, bool) during =
				(model.CanChange, model.CanChoosePrinter, model.SubmitCommand.CanExecute(null), model.SearchCommand.CanExecute(null));
			await Task.Delay(20, TestContext.Current.CancellationToken);
			model.Abandon();
			(bool, int) before = (isAskedToClose, closed);
			window.SetResult(null);
			await showing;

			// Assert
			Assert.Equal((false, false, false, false), during);
			Assert.Equal((true, 0), before);
			Assert.Equal(1, closed);
		});
	}

	[Fact]
	public async Task GivenPrintersOrDocumentsWithoutDriverSettingsWhenShownThenThereIsNoButton()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintSource raw = PrintSource.FromContent(PrintContent.FromRaw(new MemoryStream([1])));

			// Act
			bool withoutWindow = (await this.StartAsync()).HasSettingsWindow;
			this.office.ChangingSettings = (options, _) => Task.FromResult<PrintOptions?>(options);
			bool withWindow = (await this.StartAsync()).HasSettingsWindow;
			bool forRaw = (await this.StartAsync(source: raw)).HasSettingsWindow;
			bool notOffered = (await this.StartAsync(offersSettings: false)).HasSettingsWindow;

			// Assert
			Assert.Equal((false, true, false, false), (withoutWindow, withWindow, forRaw, notOffered));
		});
	}

	[Fact]
	public async Task GivenDriverSettingsPrintedWithWhenTheDialogIsOpenedAgainThenTheyAreGoneButWhatTheDialogShowsIsNot()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.office.ChangingSettings = (options, _) =>
				Task.FromResult<PrintOptions?>(WithDriver(options with { Duplex = DuplexMode.LongEdge }));
			PrintDialogModel first = await this.StartAsync();
			await first.ShowSettingsCommand.ExecuteAsync(null);
			await first.SubmitCommand.ExecuteAsync(null);

			// Act
			PrintDialogModel second = await this.StartAsync();
			PrintOptions options = second.Form!.Build().Options!;

			// Assert — a PIN typed in the driver's window would be among them
			Assert.Equal("chosen", Assert.Single(this.office.Submitted).Options.VendorOptions["windows:devmode"]);
			Assert.False(second.HasDriverSettings);
			Assert.Empty(options.VendorOptions);
			Assert.Empty(this.memory.VendorOptions);
			Assert.Equal(DuplexMode.LongEdge, options.Duplex);
		});
	}

	[Fact]
	public async Task GivenDriverSettingsPrintedWithWhenTheAppStopsOfferingThemThenTheNextJobHasNone()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.office.ChangingSettings = (options, _) => Task.FromResult<PrintOptions?>(WithDriver(options));
			PrintDialogModel first = await this.StartAsync();
			await first.ShowSettingsCommand.ExecuteAsync(null);
			await first.SubmitCommand.ExecuteAsync(null);

			// Act
			PrintDialogModel second = await this.StartAsync(offersSettings: false);
			await second.SubmitCommand.ExecuteAsync(null);

			// Assert — there would be no button to reset them with
			Assert.False(second.HasDriverSettings);
			Assert.Empty(this.office.Submitted[1].Options.VendorOptions);
		});
	}

	[Fact]
	public async Task GivenPaperChosenInTheWindowWhenSetBackToTheDefaultThenTheJobNamesThatPaper()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.office.ChangingSettings = (options, _) =>
				Task.FromResult<PrintOptions?>(WithDriver(options with { MediaSize = MediaSize.A5 }));
			PrintDialogModel model = await this.StartAsync();
			await model.ShowSettingsCommand.ExecuteAsync(null);
			ListOption paper = model.Form!.Main.Paper;

			// Act
			paper.Selected = paper.Choices.First(choice => choice.Value is null);
			object? previewed = model.PreviewOptions?.MediaSize;
			await model.SubmitCommand.ExecuteAsync(null);

			// Assert — the driver's settings may still have the other
			Assert.Null(previewed);
			Assert.Equal(MediaSize.A4, Assert.Single(this.office.Submitted).Options.MediaSize);
		});
	}

	/// <summary>Adds what a driver keeps to itself.</summary>
	private static PrintOptions WithDriver(PrintOptions options)
	{
		return options with { VendorOptions = new Dictionary<string, string> { ["windows:devmode"] = "chosen" } };
	}

	/// <summary>Makes the dialog, and reads its printer.</summary>
	private async Task<PrintDialogModel> StartAsync
	(
		PrintOptionKinds offered        = OptionGroups.Usual,
		PrintOptions?    options        = null,
		PrintSource?     source         = null,
		bool             offersSettings = true
	)
	{
		PrintDialogModel model = new PrintDialogModel(new PrintDialogSetup
		{
			Catalog = new OfficeCatalog(this.office),
			Source = source ?? PrintSource.FromContent(PrintContent.FromPdf(new MemoryStream([1, 2, 3]))),
			Options = options ?? PrintOptions.Default,
			Offered = offered,
			OffersPrinterSettings = offersSettings,
			IsPrinting = true,
			Memory = this.memory
		});

		await model.StartAsync();
		await model.Reading;

		return model;
	}
}
