using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Printing;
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
