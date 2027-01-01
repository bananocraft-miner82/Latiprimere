using System.Globalization;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Printing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Choices.Builders;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Dialogs.Avalonia.Tests.Fixtures;
using Latiprimere.Preview;
using Latiprimere.Rendering;
using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests;

/// <summary>
/// The dialog as an app uses it, in its window, with the keyboard.
/// </summary>
/// <param name="headless">Runs each test on Avalonia's UI thread.</param>
public sealed class PrintDialogTests(HeadlessSessionFixture headless)
{
	/// <summary>The printer, which has every setting.</summary>
	private readonly OfficePrinter office = new OfficePrinter
	{
		Info = new PrinterInfo { Id = "test:office", Name = "Office", IsDefault = true },
		Capabilities = PrintFormSetupBuilder.EverythingPrinter
	};

	[Fact]
	public async Task GivenCopiesTypedWhenEnterIsPressedThenTheyArePrinted()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintDialog dialog = new PrintDialog(new OfficeCatalog(this.office)) { JobName = "Invoice" };
			(Window owner, PrintDialogWindow window, Task<IPrintJob?> printing) = await OpenAsync(dialog);
			NumericUpDown copies = window.GetVisualDescendants().OfType<NumericUpDown>().First();
			copies.Focus();

			// Act
			window.KeyPressQwerty(PhysicalKey.A, RawInputModifiers.Control);
			window.KeyTextInput("12");
			window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			IPrintJob? job = await printing;

			// Assert
			Assert.NotNull(job);
			Assert.Equal((12, "Invoice"), (this.office.Submitted[0].Options.Copies, this.office.Submitted[0].Options.JobName));
			Assert.Equal("test:office", dialog.PrinterId);
			Assert.Empty(owner.OwnedWindows);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheDialogWhenEscapeIsPressedThenNothingIsPrintedAndItCanBeOpenedAgain()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintDialog dialog = new PrintDialog(new OfficeCatalog(this.office));
			(Window owner, PrintDialogWindow window, Task<IPrintJob?> printing) = await OpenAsync(dialog);

			// Act
			Exception? second = await Record.ExceptionAsync(() => dialog.PrintAsync(owner, MakeSource(), TestContext.Current.CancellationToken));
			window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
			IPrintJob? job = await printing;
			(_, PrintDialogWindow again, Task<IPrintJob?> printingAgain) = await OpenAsync(dialog, owner);
			again.Close();

			// Assert
			Assert.IsType<InvalidOperationException>(second);
			Assert.Null(job);
			Assert.Null(await printingAgain);
			Assert.Empty(this.office.Submitted);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheAppsTokenWhenCancelledThenTheDialogClosesAndSaysSo()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			using CancellationTokenSource cancellation = new CancellationTokenSource();
			Window owner = new Window();
			owner.Show();
			Task<PrintChoice?> choosing = new PrintDialog(new OfficeCatalog(this.office)).ChooseAsync(owner, null, cancellation.Token);

			// Act
			await cancellation.CancelAsync();

			// Assert
			await Assert.ThrowsAnyAsync<OperationCanceledException>(() => choosing);
			Assert.Empty(owner.OwnedWindows);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenADocumentWhenChosenThenItIsOpenedWithTheOptionsAndPaperOfThePreview()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — the paper is left to the printer
			List<PrintOptions> given = [];

			PrintSource source = PrintSource.Create
			(
				(options, _) =>
				{
					given.Add(options);

					return Task.FromResult(PrintContent.FromPdf(new MemoryStream([1])));
				}
			);

			Window owner = new Window();
			owner.Show();
			Task<PrintChoice?> choosing = new PrintDialog(new OfficeCatalog(this.office)).ChooseAsync(owner, source, TestContext.Current.CancellationToken);
			Window window = Assert.Single(owner.OwnedWindows);
			await WaitAsync(() => ((PrintDialogModel)window.DataContext!).CanChange);

			// Act
			window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			PrintChoice? choice = await choosing;
			PrintContent? document = choice is null ? null : await choice.OpenDocumentAsync(TestContext.Current.CancellationToken);

			// Assert
			Assert.NotNull(document);
			Assert.Null(choice!.Options.MediaSize); // Not null, or there would be no document
			Assert.Equal(this.office.Capabilities!.DefaultMediaSize, Assert.Single(given).MediaSize); // Set above
			Assert.NotNull(given[0].MediaSize);
			owner.Close();
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenAJobBeingSentWhenTheWindowIsClosedThenTheAppHearsWhatBecameOfIt(bool closesOwner)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — a printer that takes the job in spite of the cancel, and can't cancel it later
			TaskCompletionSource taken = new TaskCompletionSource();
			OfficeJob job = new OfficeJob { CanCancel = false };
			CancellationToken sending = default;

			this.office.Submitting = async cancellationToken =>
			{
				sending = cancellationToken;
				await taken.Task;

				return job;
			};

			(Window owner, PrintDialogWindow window, Task<IPrintJob?> printing) = await OpenAsync(new PrintDialog(new OfficeCatalog(this.office)));
			window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			await WaitAsync(() => this.office.Submitted.Count > 0);

			// Act
			(closesOwner ? owner : window).Close();
			await Task.Delay(50, TestContext.Current.CancellationToken);
			(bool, bool, bool) during = (sending.IsCancellationRequested, window.IsVisible, printing.IsCompleted);
			taken.SetResult();

			// Assert — the dialog's own window stays until it is known, but doesn't keep the app's from closing
			Assert.Equal((true, !closesOwner, false), during);
			Assert.Same(job, await printing);
			Assert.False(window.IsVisible);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenAWrongSettingUnderMoreSettingsWhenPrintedThenTheKeyboardGoesToIt()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintDialog dialog = new PrintDialog(new OfficeCatalog(this.office)) { OfferedOptions = OptionGroups.All };
			(Window owner, PrintDialogWindow window, _) = await OpenAsync(dialog);
			PrintDialogModel model = (PrintDialogModel)window.DataContext!;
			model.Form!.Office.Account.Text = new string('1', 300);
			bool wasOpen = model.IsMoreOpen;

			// Act
			window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			await WaitAsync(() => window.FocusManager?.GetFocusedElement() is TextBox);
			TextBox focused = (TextBox)window.FocusManager!.GetFocusedElement()!;

			// Assert
			Assert.False(wasOpen);
			Assert.Same(model.Form.Office.Account, focused.DataContext);
			Assert.NotNull(model.Message);
			owner.Close();
		});
	}

	[Theory]
	[InlineData(false, 460)]
	[InlineData(true, 920)]
	public async Task GivenASmallScreenWhenOpenedThenTheButtonsAreInSightAndTheSettingsScroll(bool hasPreview, double expectedWidth)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — 1920 by 1080 at 200%, less the taskbar
			Size screen = new Size(960, 492);
			string detail = string.Join(' ', Enumerable.Repeat("It could not be reached.", 20));
			this.office.Submitting = _ => Task.FromException<IPrintJob>(new PrintException(detail));
			PrintSource source = MakeSource();
			PrintPreview? preview = hasPreview ? new PrintPreview(new ComposingRasterizer(new PageSize(595, 842))) : null;

			PrintDialogModel model = new PrintDialogModel(new PrintDialogSetup
			{
				Catalog    = new OfficeCatalog(this.office),
				Source     = source,
				IsPrinting = true,
				Offered    = OptionGroups.All,
				Preview    = preview,
				Memory     = new DialogMemory()
			});

			PrintDialogWindow window = new PrintDialogWindow(model, source, preview);

			// Act
			window.LimitTo(screen);
			window.Show();
			await WaitAsync(() => model.CanChange);
			await model.SubmitCommand.ExecuteAsync(null);
			window.UpdateLayout();

			// Assert — with room for the title bar, and the longest message
			Assert.NotNull(model.Message);
			Assert.True(window.Height <= screen.Height - 40, $"{window.Height} high");
			Assert.Equal(expectedWidth, window.Width);
			Assert.All(["SaveButton", "PrintButton", "CancelButton"], name => Assert.InRange(FindPlace(window, name).Bottom, 1, window.ClientSize.Height));
			Assert.True(window.FindControl<ScrollViewer>("Options")!.ScrollBarMaximum.Y > 0); // In the window's own XAML
			window.Close();
		});
	}

	[Theory]
	[InlineData(1, false)]
	[InlineData(30, true)]
	public async Task GivenAMessageWhenItDoesNotFitThenTheKeyboardCanScrollIt(int sentences, bool isScrolled)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			string detail = string.Join(' ', Enumerable.Repeat("It could not be reached.", sentences));
			this.office.Submitting = _ => Task.FromException<IPrintJob>(new PrintException(detail));
			(Window owner, PrintDialogWindow window, _) = await OpenAsync(new PrintDialog(new OfficeCatalog(this.office)));
			PrintDialogModel model = (PrintDialogModel)window.DataContext!;
			await model.SubmitCommand.ExecuteAsync(null);
			await WaitAsync(() => window.FindControl<Button>("PrintButton")!.IsFocused); // It gets the keyboard back
			window.UpdateLayout();
			ScrollViewer message = window.FindControl<ScrollViewer>("MessageBox")!; // In the window's own XAML

			// Act
			bool isFocused = message.Focus(NavigationMethod.Tab);
			window.KeyPressQwerty(PhysicalKey.PageDown, RawInputModifiers.None);

			// Assert
			Assert.NotNull(model.Message);
			Assert.Equal((isScrolled, isScrolled), (isFocused, message.Offset.Y > 0));
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheDriversWindowWhenItClosesThenTheKeyboardIsBackOnItsButton()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.office.ChangingSettings = (_, _) => Task.FromResult<PrintOptions?>(null);
			(Window owner, PrintDialogWindow window, _) = await OpenAsync(new PrintDialog(new OfficeCatalog(this.office)));
			PrintDialogModel model = (PrintDialogModel)window.DataContext!;
			Button settings = window.FindControl<Button>("SettingsButton")!;
			settings.Focus();

			// Act
			window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
			window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
			await (model.ShowSettingsCommand.ExecutionTask ?? Task.CompletedTask);
			await Task.Delay(50, TestContext.Current.CancellationToken);

			// Assert
			Assert.NotNull(model.ShowSettingsCommand.ExecutionTask);
			Assert.Same(settings, window.FocusManager?.GetFocusedElement());
			owner.Close();
		});
	}

	[Theory]
	[InlineData("nl-NL", "12.5", "12,5")]
	[InlineData("nl-NL", "12,5", "12,5")]
	[InlineData("en-GB", "12.5", "12.5")]
	[InlineData("en-GB", "12,5", "12.5")]
	[InlineData("fa-IR", "12\u066B5", "12\u066B5")]
	[InlineData("ar-EG", "12.5", "12\u066B5")]
	public async Task GivenEveryNumberFieldWhenTypedWithEitherSeparatorThenItIsUnderstood(string culture, string typed, string expected)
	{
		await headless.RunAsync(async () =>
		{
			CultureInfo before = CultureInfo.CurrentCulture;

			try
			{
				// Arrange — a paper size of one's own, and a number among the printer's own settings
				CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

				OfficePrinter printer = new OfficePrinter
				{
					Info = this.office.Info,
					Capabilities = PrintFormSetupBuilder.EverythingPrinter with
					{
						VendorOptions = [new VendorOption { Key = "ipp:passes", DisplayName = "Passes", Kind = VendorOptionKind.Number }]
					}
				};

				(Window owner, PrintDialogWindow window, _) = await OpenAsync(new PrintDialog(new OfficeCatalog(printer)) { OfferedOptions = OptionGroups.All });
				PrintDialogModel model = (PrintDialogModel)window.DataContext!;
				PaperOption paper = model.Form!.Main.Paper; // The printer has been read
				paper.Selected = paper.Choices[^1];
				model.IsMoreOpen = true;
				window.UpdateLayout();
				NumericUpDown[] fields = [.. window.GetVisualDescendants().OfType<NumericUpDown>().Where(field => field.IsEffectivelyVisible)];
				List<string?> texts = new List<string?>();

				// Act
				foreach (NumericUpDown field in fields)
				{
					TextBox box = field.GetVisualDescendants().OfType<TextBox>().Single();
					box.Focus();
					box.SelectAll();
					window.KeyTextInput(typed);
					window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
					texts.Add(box.Text);
				}

				// Assert — copies, width, height, priority, darkness, speed and passes
				Assert.Equal(7, fields.Length);
				Assert.All(fields, field => Assert.Equal(12.5m, field.Value));
				Assert.All(texts, text => Assert.Equal(expected, text));
				owner.Close();
			}
			finally
			{
				CultureInfo.CurrentCulture = before;
			}
		});
	}

	[Fact]
	public async Task GivenEverySettingWhenShownThenEachHasANameForAScreenReader()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintDialog dialog = new PrintDialog(new OfficeCatalog(this.office)) { OfferedOptions = OptionGroups.All };
			(Window owner, PrintDialogWindow window, _) = await OpenAsync(dialog);
			PrintDialogModel model = (PrintDialogModel)window.DataContext!;

			// Act
			model.IsMoreOpen = true;
			window.UpdateLayout();

			Control[] inputs =
			[
				.. window.GetVisualDescendants()
					.OfType<Control>()
					.Where(control => control is ComboBox or NumericUpDown or CheckBox or TextBox or Button { IsTabStop: true })
					.Where(control => control.IsEffectivelyVisible)
			];

			// Assert — what a screen reader is given, also for the text box inside a number box, which has the keyboard
			Assert.True(inputs.Length > 25, $"Only {inputs.Length} settings are shown.");
			Assert.All(inputs, input => Assert.NotEmpty(ControlAutomationPeer.CreatePeerForElement(input).GetName()));
			owner.Close();
		});
	}

	[Theory]
	[InlineData(DocumentFormat.Pdf, true)]
	[InlineData(DocumentFormat.Raw, false)]
	public async Task GivenAPreviewWhenShownThenOnlyADocumentWithPagesHasOne(DocumentFormat format, bool isShown)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			QuadrantRasterizer rasterizer = new QuadrantRasterizer(new PageSize(595.28, 841.89));
			PrintDialog dialog = new PrintDialog(new OfficeCatalog(this.office), new PrintPreview(rasterizer));

			PrintSource source = PrintSource.Create
			(
				(_, _) => Task.FromResult
				(
					format == DocumentFormat.Raw
						? PrintContent.FromRaw(new MemoryStream([1]))
						: PrintContent.FromPdf(new MemoryStream([1]))
				),
				format
			);

			// Act
			(Window owner, PrintDialogWindow window, _) = await OpenAsync(dialog, source: source);
			PrintPreviewView view = window.GetVisualDescendants().OfType<PrintPreviewView>().Single();
			await WaitAsync(() => !isShown || view.PageCount > 0);

			// Assert — the printer is asked once, for the settings and the preview together
			Assert.Equal((isShown, isShown ? 1 : 0), (view.IsVisible, view.PageCount));
			Assert.Equal(1, this.office.CapabilityReads);
			owner.Close();
		});
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenAPreviewStillReadingWhenCancelledThenTheAppsStreamIsLeftAloneOnceTheDialogReturns(bool canSeek)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — it takes some ten seconds to read
			SlowStream stream = new SlowStream(new byte[1000], canSeek);
			PrintSource source = PrintSource.FromContent(PrintContent.FromPdf(stream));
			QuadrantRasterizer rasterizer = new QuadrantRasterizer(new PageSize(595.28, 841.89));
			PrintDialog dialog = new PrintDialog(new OfficeCatalog(this.office), new PrintPreview(rasterizer));
			(Window owner, PrintDialogWindow window, Task<IPrintJob?> printing) = await OpenAsync(dialog, source: source);
			await WaitAsync(() => stream.Reads > 2);

			// Act
			window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
			await printing;
			(bool isBeingRead, int reads) = (stream.IsBeingRead, stream.Reads);
			await Task.Delay(100, TestContext.Current.CancellationToken);

			// Assert
			Assert.False(isBeingRead);
			Assert.Equal(reads, stream.Reads);
			Assert.InRange(reads, 3, 999);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenSaveAsPdfWhenUsedWithTheKeyboardThenTheAppGetsTheFile()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — the user cancels the save window the first time
			MemoryPdfFilePicker picker = new MemoryPdfFilePicker { File = null };
			PrintDialog dialog = new PrintDialog(new OfficeCatalog(this.office)) { JobName = "Invoice" };
			(Window owner, PrintDialogWindow window, Task<IPrintJob?> printing) = await OpenAsync(dialog);
			PrintDialogModel model = (PrintDialogModel)window.DataContext!; // Every dialog's window has one
			model.FilePicker = picker;
			SplitButton save = window.FindControl<SplitButton>("SaveButton")!; // In the window's own XAML
			save.Focus();

			// Act
			window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
			window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
			await model.Saving;
			await Task.Delay(50, TestContext.Current.CancellationToken);
			object? focused = window.FocusManager?.GetFocusedElement();
			picker.File = new MemoryPdfFile();
			window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
			window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
			IPrintJob? job = await printing;

			// Assert
			Assert.Same(save, focused);
			Assert.Equal("Invoice.pdf", job?.GetFeature<SavedPdf>()?.FileName);
			Assert.Equal([1, 2, 3], picker.File.Content);
			Assert.Empty(this.office.Submitted);
			Assert.False(window.IsVisible);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheMenuOfSaveAsPdfWhenUsedWithTheKeyboardThenThePdfHasTheSettings()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ComposingRasterizer rasterizer = new ComposingRasterizer(new PageSize(595.28, 841.89));
			PrintDialog dialog = new PrintDialog(new OfficeCatalog(this.office), new PrintPreview(rasterizer));
			(Window owner, PrintDialogWindow window, Task<IPrintJob?> printing) = await OpenAsync(dialog);
			MemoryPdfFilePicker picker = new MemoryPdfFilePicker();
			((PrintDialogModel)window.DataContext!).FilePicker = picker; // Likewise
			SplitButton save = window.FindControl<SplitButton>("SaveButton")!; // Likewise
			save.Focus();

			// Act: as Windows' own split buttons open theirs
			window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.Alt);
			window.KeyReleaseQwerty(PhysicalKey.ArrowDown, RawInputModifiers.Alt);
			await WaitAsync(() => save.Flyout!.IsOpen); // It has one
			window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
			window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			IPrintJob? job = await printing;

			// Assert
			Assert.NotNull(job?.GetFeature<SavedPdf>());
			Assert.Equal(ComposingRasterizer.Composed, picker.File!.Content);
			Assert.Empty(this.office.Submitted);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenNoRasterizerWhenTheMenuIsOpenedThenItsEntryIsGreyedOutAndTheButtonSaysWhy()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, PrintDialogWindow window, _) = await OpenAsync(new PrintDialog(new OfficeCatalog(this.office)));
			((PrintDialogModel)window.DataContext!).FilePicker = new MemoryPdfFilePicker(); // Likewise
			SplitButton save = window.FindControl<SplitButton>("SaveButton")!; // Likewise

			// Act
			save.Flyout!.ShowAt(save); // It has one
			window.UpdateLayout();

			// Assert
			MenuItem entry = Assert.IsType<MenuItem>(Assert.Single(((MenuFlyout)save.Flyout).Items));
			Assert.Equal((true, false), (save.IsEffectivelyEnabled, entry.IsEffectivelyEnabled));
			Assert.Equal(DialogStrings.FormatSavePdfMenuUnavailable(DialogStrings.SettingsPdfUnavailable), ControlAutomationPeer.CreatePeerForElement(save).GetHelpText());
			Assert.Equal(DialogStrings.SettingsPdfUnavailable, ControlAutomationPeer.CreatePeerForElement(entry).GetHelpText());
			Assert.Equal(DialogStrings.DialogSavePdfSettings, ControlAutomationPeer.CreatePeerForElement(entry).GetName());
			owner.Close();
		});
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenAnAppWhenItTurnsSaveAsPdfOffThenThereIsNoButton(bool isOffered)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintDialog dialog = new PrintDialog(new OfficeCatalog(this.office)) { OffersSaveAsPdf = isOffered };
			(Window owner, PrintDialogWindow window, _) = await OpenAsync(dialog);

			// Act
			((PrintDialogModel)window.DataContext!).FilePicker = new MemoryPdfFilePicker(); // Likewise
			bool isShown = window.FindControl<SplitButton>("SaveButton")!.IsEffectivelyVisible; // Likewise

			// Assert
			Assert.Equal(isOffered, isShown);
			owner.Close();
		});
	}

	[Theory]
	[InlineData("en", 460, true, false)]
	[InlineData("en", 400, false, false)]
	[InlineData("nl", 400, true, true)]
	[InlineData("nl", 700, true, false)]
	public async Task GivenAWindowWhenItIsTooNarrowForTheButtonsThenSaveAsPdfGoesAboveTheOthers(string language, double width, bool canSave, bool isAbove)
	{
		await headless.RunAsync(async () =>
		{
			CultureInfo before = CultureInfo.CurrentUICulture;

			try
			{
				// Arrange — the tests' font is some twice as wide as a real one, as large text is
				CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
				(Window owner, PrintDialogWindow window, _) = await OpenAsync(new PrintDialog(new OfficeCatalog(this.office)));
				((PrintDialogModel)window.DataContext!).FilePicker = canSave ? new MemoryPdfFilePicker() : null; // Likewise

				// Act
				window.Width = width;
				await WaitAsync(() => window.Bounds.Width == width);
				window.UpdateLayout();
				Rect save = FindPlace(window, "SaveButton");
				Rect print = FindPlace(window, "PrintButton");
				Rect cancel = FindPlace(window, "CancelButton");

				// Assert — every button is whole and in the window, and the last two are where they were without the first
				Assert.Equal((canSave, isAbove), (save.Width > 0, canSave && save.Bottom <= print.Top));
				Assert.Equal(16, canSave ? save.X : 16);
				Assert.True(isAbove || save.Right + 8 <= print.X, $"Save as PDF ends at {save.Right}, and Print starts at {print.X}.");
				Assert.Equal(print.Right + 8, cancel.X);
				Assert.True(cancel.Right <= width - 16, $"Cancel ends at {cancel.Right}.");
				Assert.True(isAbove || cancel.Right == width - 16, $"Cancel ends at {cancel.Right}.");
				owner.Close();
			}
			finally
			{
				CultureInfo.CurrentUICulture = before;
			}
		});
	}

	[Fact]
	public async Task GivenOtherOptionsWhenSetThenTheLastChoicesAreForgotten()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintDialog dialog = new PrintDialog(new OfficeCatalog(this.office));
			(Window owner, PrintDialogWindow window, Task<IPrintJob?> printing) = await OpenAsync(dialog);
			ListOption sides = ((PrintDialogModel)window.DataContext!).Form!.Main.Sides;
			sides.Selected = sides.Choices[^1];
			window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			await printing;

			// Act
			(_, PrintDialogWindow second, Task<IPrintJob?> again) = await OpenAsync(dialog, owner);
			object? remembered = ((PrintDialogModel)second.DataContext!).Form!.Main.Sides.Value;
			second.Close();
			await again;
			dialog.Options = PrintOptions.Default;
			(_, PrintDialogWindow third, _) = await OpenAsync(dialog, owner);
			object? forgotten = ((PrintDialogModel)third.DataContext!).Form!.Main.Sides.Value;

			// Assert
			Assert.Equal(sides.Choices[^1].Value, remembered);
			Assert.Null(forgotten);
			owner.Close();
		});
	}

	/// <summary>Makes a document.</summary>
	private static PrintSource MakeSource()
	{
		return PrintSource.FromContent(PrintContent.FromPdf(new MemoryStream([1, 2, 3])));
	}

	/// <summary>Finds where a button is in the window.</summary>
	private static Rect FindPlace(Window window, string name)
	{
		Control button = window.FindControl<Control>(name)!; // In the window's own XAML

		return new Rect(button.TranslatePoint(default, window) ?? default, button.Bounds.Size);
	}

	/// <summary>Opens the dialog, and waits until its printer can be used.</summary>
	private static async Task<(Window Owner, PrintDialogWindow Window, Task<IPrintJob?> Printing)> OpenAsync
	(
		PrintDialog  dialog,
		Window?      owner  = null,
		PrintSource? source = null
	)
	{
		if (owner is null)
		{
			owner = new Window { Width = 300, Height = 200 };
			owner.Show();
		}

		Task<IPrintJob?> printing = dialog.PrintAsync(owner, source ?? MakeSource(), TestContext.Current.CancellationToken);
		PrintDialogWindow window = Assert.IsType<PrintDialogWindow>(Assert.Single(owner.OwnedWindows));
		await WaitAsync(() => ((PrintDialogModel)window.DataContext!).CanChange);
		window.UpdateLayout();

		return (owner, window, printing);
	}

	/// <summary>Waits for something another thread does. The fixture limits how long.</summary>
	private static async Task WaitAsync(Func<bool> condition)
	{
		while (!condition())
		{
			await Task.Delay(5, TestContext.Current.CancellationToken);
		}
	}
}
