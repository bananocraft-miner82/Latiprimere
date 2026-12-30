using Latiprimere.Dialogs.Avalonia.Previewing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Dialogs.Avalonia.Tests.Fixtures;
using Latiprimere.Preview;
using Latiprimere.Rendering;
using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Previewing;

/// <summary>
/// The loader opens the newest document and draws the page asked for, on the UI thread it is used from.
/// </summary>
/// <param name="headless">Runs each test on Avalonia's UI thread.</param>
public sealed class PreviewLoaderTests(HeadlessSessionFixture headless) : IDisposable
{
	/// <summary>Portrait A4, in points.</summary>
	private static readonly PageSize A4 = new PageSize(595.28, 841.89);

	/// <summary>Draws documents of three pages.</summary>
	private readonly QuadrantRasterizer rasterizer = new QuadrantRasterizer(PreviewLoaderTests.A4, PreviewLoaderTests.A4, PreviewLoaderTests.A4);

	/// <summary>What each printer has said, kept for all its requests, as the preview's control does.</summary>
	private readonly Dictionary<IPrinter, PrinterFacts> facts = [];

	/// <summary>What is tested, without its wait after a change.</summary>
	private readonly PreviewLoader loader = new PreviewLoader(TimeSpan.Zero);

	/// <inheritdoc/>
	public void Dispose()
	{
		this.loader.Dispose();
	}

	[Fact]
	public async Task GivenADocumentWhenShownThenItsFirstPageFillsTheRoom()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PageMargins margins = new PageMargins { TopMillimeters = 4, RightMillimeters = 3, BottomMillimeters = 5, LeftMillimeters = 3 };
			PrintableArea area = new PrintableArea { Size = MediaSize.A4, Margins = margins };
			this.loader.SetRoom(400, 640);

			// Act
			this.loader.Show(this.Request(printer: new OfficePrinter { Area = area }));
			await this.loader.Work;

			// Assert — as wide as the room, stepped up to a multiple of 32
			PagePicture picture = Assert.IsType<PagePicture>(this.loader.Picture);
			Assert.Equal((416, 588), (picture.PixelWidth, picture.PixelHeight));
			Assert.Equal(416 * 588 * 4, picture.Pixels.Length);
			Assert.Equal(210, picture.PaperWidth, 0.01);
			Assert.Equal(margins, picture.Margins);
			Assert.Equal((1, 3), (this.loader.PageNumber, this.loader.PageCount));
			Assert.Equal(DialogStrings.FormatPreviewPage(1, 3), this.loader.PageText);
			Assert.False(this.loader.IsBusy);
		});
	}

	[Fact]
	public async Task GivenPagesWhenTurnedThenTheyStayInsideTheDocument()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — only page 2 is printed
			this.loader.SetRoom(100, 100);
			this.loader.Show(this.Request(new PrintOptions { MediaSize = MediaSize.A4, PageRanges = [new PageRange(2, 2)] }));
			await this.loader.Work;
			bool isFirstPrinted = this.loader.Picture!.IsPrinted;

			// Act
			this.loader.ShowNextCommand.Execute(null);
			await this.loader.Work;
			bool isSecondPrinted = this.loader.Picture!.IsPrinted;
			this.loader.PageNumber = 9;
			await this.loader.Work;
			int last = this.loader.PageNumber;
			this.loader.PageNumber = 9;

			// Assert
			Assert.False(isFirstPrinted);
			Assert.True(isSecondPrinted);
			Assert.Equal(3, last);
			Assert.Equal(3, this.loader.PageNumber);
			Assert.Equal(DialogStrings.FormatPreviewPageNotPrinted(3, 3), this.loader.PageText);
			Assert.False(this.loader.ShowNextCommand.CanExecute(null));
			Assert.True(this.loader.ShowPreviousCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenManyChangesWhenShownThenOnlyTheLastIsKeptAndEveryDocumentIsClosed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficePrinter printer = new OfficePrinter();
			PrintSource source = PreviewLoaderTests.MakeSource();
			this.loader.SetRoom(100, 100);

			// Act — some while the one before is being opened, some while it is drawn
			for (int change = 0; change < 40; change++)
			{
				MediaSize paper = change % 2 == 0 ? MediaSize.A5 : MediaSize.Letter;
				this.loader.Show(this.Request(new PrintOptions { MediaSize = paper }, source, printer));
				await Task.Delay(change % 4, TestContext.Current.CancellationToken);
			}

			await this.loader.Work;

			// Assert
			Assert.Equal(MediaSize.Letter.WidthMillimeters, this.loader.Picture!.PaperWidth, 0.01);
			Assert.Equal(1, printer.CapabilityReads);
			Assert.Equal(2, printer.AreaReads);
			Assert.Single(this.rasterizer.Documents, document => !document.IsDisposed);

			this.loader.Dispose();
			await this.loader.Work;
			Assert.All(this.rasterizer.Documents, document => Assert.True(document.IsDisposed));
			Assert.Equal((null, 0), (this.loader.Picture, this.loader.PageCount));
		});
	}

	[Fact]
	public async Task GivenADocumentThatOpensTooLateWhenAnotherIsWantedThenItIsClosed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — held at its last page, past where it can still be cancelled
			TaskCompletionSource opening = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			using ManualResetEventSlim goOn = new ManualResetEventSlim();

			this.rasterizer.PageSizeRead = page =>
			{
				if (page == 2 && !goOn.IsSet)
				{
					opening.TrySetResult();
					goOn.Wait(TimeSpan.FromSeconds(20));
				}
			};

			this.loader.SetRoom(100, 100);
			this.loader.Show(this.Request());
			await opening.Task;

			// Act
			this.loader.Show(this.Request(new PrintOptions { MediaSize = MediaSize.A5 }));
			goOn.Set();
			await this.loader.Work;

			// Assert
			Assert.Equal([true, false], this.rasterizer.Documents.Select(document => document.IsDisposed));
			Assert.Equal(MediaSize.A5.WidthMillimeters, this.loader.Picture!.PaperWidth, 0.01);
		});
	}

	[Fact]
	public async Task GivenAPageBeingDrawnWhenClosedThenTheDocumentIsClosedOnlyAfter()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource drawing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			using ManualResetEventSlim goOn = new ManualResetEventSlim();

			this.rasterizer.Rendering = _ =>
			{
				drawing.TrySetResult();
				goOn.Wait(TimeSpan.FromSeconds(20));
			};

			this.loader.SetRoom(100, 100);
			this.loader.Show(this.Request());
			await drawing.Task;

			// Act
			this.loader.Dispose();
			bool wasOpen = !this.rasterizer.Opened!.IsDisposed;
			goOn.Set();
			await this.loader.Work;

			// Assert
			Assert.True(wasOpen);
			Assert.True(this.rasterizer.Opened.IsDisposed);
			Assert.Null(this.loader.Picture);
		});
	}

	[Fact]
	public async Task GivenAnotherDocumentWhenShownThenItStartsAtItsFirstPageAndOtherOptionsDoNot()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintSource source = PreviewLoaderTests.MakeSource();
			this.loader.SetRoom(100, 100);
			this.loader.PageNumber = 3;
			this.loader.Show(this.Request(source: source));
			await this.loader.Work;
			int first = this.loader.PageNumber;

			// Act
			this.loader.Show(this.Request(new PrintOptions { MediaSize = MediaSize.A5 }, source));
			bool isKept = this.loader.Picture is not null;
			await this.loader.Work;
			int afterOptions = this.loader.PageNumber;
			this.loader.Show(this.Request());
			bool isKeptForAnother = this.loader.Picture is not null;
			await this.loader.Work;

			// Assert
			Assert.Equal((3, 3, 1), (first, afterOptions, this.loader.PageNumber));
			Assert.True(isKept);
			Assert.False(isKeptForAnother);
		});
	}

	[Fact]
	public async Task GivenWhatHasNoPreviewWhenShownThenItSaysWhy()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintSource raw = PrintSource.FromContent(PrintContent.FromRaw(new MemoryStream([1])));
			PrintSource broken = PrintSource.Create((_, _) => throw new InvalidOperationException("The invoice is gone."));
			PrinterUnreachableException unreachable = new PrinterUnreachableException("The printer is off.");
			PrintOptions pages = new PrintOptions { MediaSize = MediaSize.A4, PageRanges = [new PageRange(8, 9)] };
			OfficePrinter silent = new OfficePrinter { Capabilities = new PrinterCapabilities() };

			PreviewRequest[] requests =
			[
				this.Request(source: raw),
				this.Request(source: broken),
				this.Request(PrintOptions.Default, printer: silent),
				this.Request(PrintOptions.Default, printer: new OfficePrinter { Failure = unreachable }),
				this.Request(pages)
			];

			List<(string? Message, Exception? Error)> said = [];
			this.loader.SetRoom(100, 100);

			// Act
			foreach (PreviewRequest request in requests)
			{
				this.loader.Show(request);
				await this.loader.Work;
				said.Add((this.loader.Message, this.loader.Error));
			}

			// Assert
			Assert.Equal((DialogStrings.PreviewRaw, null), said[0]);
			Assert.Equal("The invoice is gone.", said[1].Message);
			Assert.IsType<InvalidOperationException>(said[1].Error);
			Assert.Equal((DialogStrings.PreviewNoPaper, null), said[2]);
			Assert.Equal((unreachable.Message, unreachable), said[3]);
			Assert.DoesNotContain("Parameter", said[4].Message, StringComparison.Ordinal);
			Assert.IsType<ArgumentException>(said[4].Error);
			Assert.Null(this.loader.Picture);
		});
	}

	[Fact]
	public async Task GivenAPrinterThatIsOffWhenThePaperIsChosenThenThereIsAPreview()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficePrinter off = new OfficePrinter { Failure = new PrinterUnreachableException("The printer is off.") };
			this.loader.SetRoom(100, 100);
			this.loader.Show(this.Request(PrintOptions.Default, printer: off));
			await this.loader.Work;
			bool hadMessage = this.loader.Message is not null;

			// Act
			this.loader.Show(this.Request(new PrintOptions { MediaSize = MediaSize.A4 }, printer: off));
			await this.loader.Work;

			// Assert
			Assert.True(hadMessage);
			Assert.NotNull(this.loader.Picture);
			Assert.Equal((null, null), (this.loader.Message, this.loader.Error));
			Assert.Equal(1, off.CapabilityReads);
		});
	}

	[Fact]
	public async Task GivenAPageThatCannotBeDrawnWhenShownThenItSaysWhyAndTheOthersAreStillShown()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.rasterizer.Rendering = page =>
			{
				if (page == 0)
				{
					throw new PrintException("Page 1 is damaged.");
				}
			};

			this.loader.SetRoom(100, 100);

			// Act
			this.loader.Show(this.Request());
			await this.loader.Work;
			string? message = this.loader.Message;
			this.loader.ShowNextCommand.Execute(null);
			await this.loader.Work;

			// Assert
			Assert.Equal("Page 1 is damaged.", message);
			Assert.NotNull(this.loader.Picture);
			Assert.Null(this.loader.Message);
		});
	}

	/// <summary>Makes a document that is opened as three pages.</summary>
	private static PrintSource MakeSource()
	{
		return PrintSource.FromContent(PrintContent.FromPdf(new MemoryStream([1, 2, 3])));
	}

	/// <summary>Makes a request, for A4 and a new document unless given others.</summary>
	private PreviewRequest Request(PrintOptions? options = null, PrintSource? source = null, IPrinter? printer = null)
	{
		PrinterFacts? known = printer is null ? null : this.facts.GetValueOrDefault(printer) ?? new PrinterFacts(printer);

		if (known is not null)
		{
			this.facts[known.Printer] = known;
		}

		return new PreviewRequest
		(
			new PrintPreview(this.rasterizer),
			source ?? PreviewLoaderTests.MakeSource(),
			known,
			options ?? new PrintOptions { MediaSize = MediaSize.A4 }
		);
	}
}
