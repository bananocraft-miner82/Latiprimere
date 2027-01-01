using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Latiprimere.Designer.Printing;
using Latiprimere.Designer.Tests.Fakes;
using Latiprimere.Dialogs.Avalonia;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Xunit;

namespace Latiprimere.Designer.Tests.Printing;

/// <summary>
/// Printing through Latiprimere's print dialog (ADR 0096, D12), in its own window, on Avalonia's headless platform.
/// </summary>
/// <param name="headless">The headless session, one for all the tests, as Avalonia has one UI thread.</param>
[Collection(HeadlessSession.Name)]
public sealed class DialogPrintingTests(HeadlessSession headless)
{
	/// <summary>A label, a size no printer lists.</summary>
	private static readonly MediaSize Label = MediaSize.Custom(80, 50);

	/// <summary>The labels a printer takes.</summary>
	private static readonly MediaSizeRange Labels = new MediaSizeRange
	{
		MinWidthMillimeters = 20,
		MaxWidthMillimeters = 100,
		MinHeightMillimeters = 20,
		MaxHeightMillimeters = 300
	};

	/// <summary>
	/// The paper the document is designed on is chosen where the printer has it: from its list, or as a custom size.
	/// Otherwise the printer's own is used.
	/// </summary>
	/// <param name="isLabel">Whether it is designed on a label, rather than A5.</param>
	/// <param name="hasIt">Whether the printer has the size.</param>
	[Theory]
	[InlineData(false, true)]
	[InlineData(false, false)]
	[InlineData(true, true)]
	[InlineData(true, false)]
	public async Task GivenADocumentsPaperWhenPrintedThenItIsUsedWhereThePrinterHasIt(bool isLabel, bool hasIt)
	{
		await this.RunAsync(async owner =>
		{
			// Arrange
			OfficePrinter printer = MakePrinter(new PrinterCapabilities
			{
				MediaSizes = hasIt && !isLabel ? [MediaSize.A4, MediaSize.A5] : [MediaSize.A4],
				CustomMediaSizes = hasIt && isLabel ? [DialogPrintingTests.Labels] : [],
				DefaultMediaSize = MediaSize.A4
			});

			DialogPrinting printing = new DialogPrinting(owner, () => new PrintDialog(new OfficeCatalog(printer)));
			MediaSize paper = isLabel ? DialogPrintingTests.Label : MediaSize.A5;

			// Act
			await PrintAsync(printing, owner, paper, "Slip");

			// Assert
			(byte[] document, PrintOptions options) = Assert.Single(printer.Submitted);
			Assert.Equal("%PDF-1.7"u8.ToArray(), document);
			Assert.Equal("Slip", options.JobName);
			Assert.Equal(hasIt ? (paper.WidthMillimeters, paper.HeightMillimeters) : null, Measure(options.MediaSize));
		});
	}

	/// <summary>
	/// What was chosen stays for the next document on the same paper, and not for one on another.
	/// </summary>
	/// <param name="samePaper">Whether the next is on the same paper.</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenPaperChosenWhenPrintedAgainThenItStaysUnlessTheDocumentsPaperChanges(bool samePaper)
	{
		await this.RunAsync(async owner =>
		{
			// Arrange
			int made = 0;
			OfficePrinter printer = MakePrinter(new PrinterCapabilities { MediaSizes = [MediaSize.A3, MediaSize.A4, MediaSize.A5], DefaultMediaSize = MediaSize.A4 });

			DialogPrinting printing = new DialogPrinting(owner, () =>
			{
				made++;

				return new PrintDialog(new OfficeCatalog(printer));
			});

			await PrintAsync(printing, owner, MediaSize.A4, "One", window => Choose(window, MediaSize.A3.DisplayName));

			// Act
			await PrintAsync(printing, owner, samePaper ? MediaSize.A4 : MediaSize.A5, "Two");

			// Assert
			Assert.Equal(1, made);
			Assert.Equal(["One", "Two"], printer.Submitted.Select(job => job.Options.JobName));
			Assert.Equal([MediaSize.A3, samePaper ? MediaSize.A3 : MediaSize.A5], printer.Submitted.Select(job => job.Options.MediaSize));
		});
	}

	/// <summary>
	/// Makes the default printer.
	/// </summary>
	/// <param name="capabilities">What it can do.</param>
	/// <returns>The printer.</returns>
	private static OfficePrinter MakePrinter(PrinterCapabilities capabilities)
	{
		return new OfficePrinter { Info = new PrinterInfo { Id = "test:office", Name = "Office", IsDefault = true }, Capabilities = capabilities };
	}

	/// <summary>
	/// Prints, pressing Enter once the dialog has the printer's settings.
	/// </summary>
	/// <param name="printing">Printing.</param>
	/// <param name="owner">The main window.</param>
	/// <param name="paper">The document's paper.</param>
	/// <param name="jobName">The job's name.</param>
	/// <param name="change">What the user changes first, or <see langword="null"/>.</param>
	/// <returns>A task that completes when the dialog has closed.</returns>
	private static async Task PrintAsync(DialogPrinting printing, Window owner, MediaSize paper, string jobName, Action<Window>? change = null)
	{
		Task closed = printing.PrintAsync("%PDF-1.7"u8.ToArray(), paper, jobName);
		Window window = Assert.Single(owner.OwnedWindows);

		// The copies are there once the printer has said what it can do
		while (!window.GetVisualDescendants().OfType<NumericUpDown>().Any())
		{
			await Task.Delay(10, TestContext.Current.CancellationToken);
		}

		change?.Invoke(window);
		window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
		await closed;
	}

	/// <summary>
	/// Chooses something in the list that has it.
	/// </summary>
	/// <param name="window">The dialog.</param>
	/// <param name="name">Its name.</param>
	private static void Choose(Window window, string name)
	{
		(ComboBox list, object? item) = window.GetVisualDescendants().OfType<ComboBox>()
			.SelectMany(list => list.Items, (list, item) => (list, item))
			.First(entry => entry.item?.ToString()?.Contains(name, StringComparison.Ordinal) == true);
		list.SelectedItem = item;
	}

	/// <summary>
	/// Gives a size's width and height, as a custom one's name says nothing.
	/// </summary>
	/// <param name="size">The size, or <see langword="null"/> for the printer's own.</param>
	/// <returns>Its width and height in millimetres, or <see langword="null"/>.</returns>
	private static (double Width, double Height)? Measure(MediaSize? size)
	{
		return size is null ? null : (size.WidthMillimeters, size.HeightMillimeters);
	}

	/// <summary>
	/// Runs a test on the UI thread with a main window, with a limit, as a dialog that stays open would hang the run.
	/// </summary>
	/// <param name="test">The test.</param>
	/// <returns>A task that completes with the test, with <see langword="true"/>.</returns>
	private Task<bool> RunAsync(Func<Window, Task> test)
	{
		return headless.Session.Dispatch
		(
			async () =>
			{
				Window owner = new Window();
				owner.Show();
				await test(owner).WaitAsync(TimeSpan.FromSeconds(30));
				owner.Close();

				return true;
			},
			TestContext.Current.CancellationToken
		);
	}
}
