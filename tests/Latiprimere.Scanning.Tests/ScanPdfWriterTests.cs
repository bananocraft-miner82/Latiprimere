using Latiprimere.FakeEsclScanner;
using Latiprimere.Rendering;
using Latiprimere.Scanning.Tests.Fakes;
using Latiprimere.Scanning.Tests.Fixtures;
using Xunit;

namespace Latiprimere.Scanning.Tests;

/// <summary>
/// Putting several scans, and single pages, in one PDF, read back with PDFium.
/// </summary>
public sealed class ScanPdfWriterTests
{
	[Fact]
	public async Task GivenSeveralScansAndAPageWhenAddedThenOnePdfWithEachUnchangedInOrder()
	{
		// Arrange — two sheets from the feeder, one from the glass at another resolution, and a page kept from before
		byte[] first = FakePages.CreateJpeg(1, 200, 100, 72, 72, isColor: true);
		byte[] second = FakePages.CreateJpeg(2, 200, 100, 72, 72, isColor: false);
		byte[] third = FakePages.CreateJpeg(3, 200, 100, 72, 72, isColor: false);
		byte[] fourth = FakePages.CreateJpeg(4, 200, 100, 72, 72, isColor: false);
		FakeScanJob feeder = ScanPdfWriterTests.CreateJob(200, first, second);
		FakeScanJob glass = ScanPdfWriterTests.CreateJob(100, third);
		AsyncOnlyStream output = new AsyncOnlyStream();
		using MemoryStream kept = new MemoryStream(fourth);
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		await using (ScanPdfWriter pdf = new ScanPdfWriter(output))
		{
			await pdf.AddAsync(feeder, cancellationToken);
			await pdf.AddAsync(glass, cancellationToken);
			await pdf.AddPageAsync(kept, resolution: 50, cancellationToken: cancellationToken);
			Assert.Equal(4, pdf.PageCount);
			await pdf.CompleteAsync(cancellationToken);
		}

		// Assert
		byte[] written = output.ToArray();
		Assert.Equal([(72, 36), (72, 36), (144, 72), (288, 144)], ScannedPdf.GetPageSizes(written));
		Assert.All([first, second, third, fourth], jpeg => Assert.True(written.AsSpan().IndexOf(jpeg) > 0));
		Assert.All
		(
			Enumerable.Range(0, 4),
			index =>
			{
				int shade = FakePages.GetShade(index + 1);
				Assert.InRange(ScannedPdf.GetMiddleGrey(written, index), shade - 2, shade + 2);
			}
		);
		Assert.True(output.IsFlushed);
		Assert.False(feeder.IsDisposed);
		Assert.False(glass.IsDisposed);
		Assert.True(kept.CanRead);
	}

	[Fact]
	public async Task GivenPagesTurnedWhenAddedThenEachShownTurnedAndItsImageUnchanged()
	{
		// Arrange — 64 by 48 pixels: red and green above, blue and white below
		byte[] jpeg = await ScanPdfWriterTests.ReadQuadrantsAsync();
		using MemoryStream output = new MemoryStream();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		await using (ScanPdfWriter pdf = new ScanPdfWriter(output))
		{
			foreach (RasterRotation rotation in Enum.GetValues<RasterRotation>())
			{
				await pdf.AddPageAsync(new MemoryStream(jpeg), 72, rotation, cancellationToken);
			}

			await pdf.CompleteAsync(cancellationToken);
		}

		// Assert — the first row of each is what is then at its top
		byte[] written = output.ToArray();
		Assert.Equal([(64, 48), (48, 64), (64, 48), (48, 64)], ScannedPdf.GetPageSizes(written));
		ScanPdfWriterTests.AssertQuarters(written, 0, "RGBW");
		ScanPdfWriterTests.AssertQuarters(written, 1, "BRWG");
		ScanPdfWriterTests.AssertQuarters(written, 2, "WBGR");
		ScanPdfWriterTests.AssertQuarters(written, 3, "GWRB");
		Assert.True(written.AsSpan().IndexOf(jpeg) > 0);
	}

	[Fact]
	public async Task GivenAPageTurnedWhenAScanIsAddedAfterItThenThatIsntTurned()
	{
		// Arrange
		byte[] page = FakePages.CreateJpeg(1, 200, 100, 100, 100, isColor: false);
		using MemoryStream output = new MemoryStream();
		await using ScanPdfWriter pdf = new ScanPdfWriter(output);
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		await pdf.AddPageAsync(new MemoryStream(page), 100, RasterRotation.Clockwise90, cancellationToken);
		await pdf.AddAsync(ScanPdfWriterTests.CreateJob(100, page), cancellationToken);
		await pdf.CompleteAsync(cancellationToken);

		// Assert
		Assert.Equal([(72, 144), (144, 72)], ScannedPdf.GetPageSizes(output.ToArray()));
	}

	[Theory]
	[InlineData(100, 144)]
	[InlineData(0, 48)]
	public async Task GivenNoResolutionWhenAPageIsAddedThenTheJpegsOwnOr300(int dpi, int expectedWidth)
	{
		// Arrange
		using MemoryStream page = new MemoryStream(FakePages.CreateJpeg(1, 200, 100, dpi, dpi, isColor: false));
		using MemoryStream output = new MemoryStream();
		await using ScanPdfWriter pdf = new ScanPdfWriter(output);

		// Act
		await pdf.AddPageAsync(page, cancellationToken: TestContext.Current.CancellationToken);
		await pdf.CompleteAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(expectedWidth, Assert.Single(ScannedPdf.GetPageSizes(output.ToArray())).Width);
	}

	[Fact]
	public async Task GivenAScanThatJamsWhenTheRestIsScannedThenEveryPageIsInThePdf()
	{
		// Arrange
		byte[] page = FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false);
		ScanException jam = new ScanException("Paper is stuck.") { Reason = ScanFailureReason.FeederJam };
		FakeScanJob jamming = new FakeScanJob { Documents = [(ScanFormat.Jpeg, page), (ScanFormat.Jpeg, page)], FailureAfterPages = jam };
		using MemoryStream output = new MemoryStream();
		await using ScanPdfWriter pdf = new ScanPdfWriter(output);
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => pdf.AddAsync(jamming, cancellationToken));
		int before = pdf.PageCount;
		await pdf.AddAsync(ScanPdfWriterTests.CreateJob(100, page), cancellationToken);
		await pdf.CompleteAsync(cancellationToken);

		// Assert
		Assert.Same(jam, exception);
		Assert.Equal(2, before);
		Assert.Equal(3, ScannedPdf.GetPageSizes(output.ToArray()).Count);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(20)]
	public async Task GivenAPageCutOffWhenAddedThenRefusedAndThePdfGoesOnWithoutIt(int length)
	{
		// Arrange — cut off within its header, or empty
		byte[] page = FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false);
		using MemoryStream output = new MemoryStream();
		await using ScanPdfWriter pdf = new ScanPdfWriter(output);
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		await pdf.AddPageAsync(new MemoryStream(page), cancellationToken: cancellationToken);
		long before = output.Length;

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>
		(
			() => pdf.AddPageAsync(new MemoryStream(page[..length]), cancellationToken: cancellationToken)
		);
		long after = output.Length;
		await pdf.AddPageAsync(new MemoryStream(page), cancellationToken: cancellationToken);
		await pdf.CompleteAsync(cancellationToken);

		// Assert
		Assert.IsType<PrintException>(exception.InnerException);
		Assert.Equal(before, after);
		Assert.Equal(2, ScannedPdf.GetPageSizes(output.ToArray()).Count);
	}

	[Fact]
	public async Task GivenAPdfFromTheScannerWhenAddedThenRefusedAndThePagesBeforeItStay()
	{
		// Arrange
		byte[] page = FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false);
		FakeScanJob job = new FakeScanJob { Documents = [(ScanFormat.Jpeg, page), (ScanFormat.Pdf, page)] };
		using MemoryStream output = new MemoryStream();
		await using ScanPdfWriter pdf = new ScanPdfWriter(output);

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => pdf.AddAsync(job, TestContext.Current.CancellationToken));
		await pdf.CompleteAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Contains("Scan as JPEG", exception.Message, StringComparison.Ordinal);
		Assert.Single(ScannedPdf.GetPageSizes(output.ToArray()));
	}

	[Fact]
	public async Task GivenAScanWithoutPagesWhenAddedAfterAnotherThenItFails()
	{
		// Arrange
		byte[] page = FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false);
		await using ScanPdfWriter pdf = new ScanPdfWriter(new MemoryStream());
		await pdf.AddAsync(ScanPdfWriterTests.CreateJob(100, page), TestContext.Current.CancellationToken);

		// Act
		Func<Task> add = () => pdf.AddAsync(new FakeScanJob { Pages = 0 }, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<ScanException>(add);
	}

	[Fact]
	public async Task GivenAFullPdfWhenAPageIsAddedThenRefusedAndItCanBeCompleted()
	{
		// Arrange — with a small limit in place of nearly 10 GB, reached over two scans
		byte[] page = FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false);
		using MemoryStream output = new MemoryStream();
		await using ScanPdfWriter pdf = new ScanPdfWriter(output, page.Length + 100);
		await pdf.AddAsync(ScanPdfWriterTests.CreateJob(100, page), TestContext.Current.CancellationToken);

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>
		(
			() => pdf.AddAsync(ScanPdfWriterTests.CreateJob(100, page), TestContext.Current.CancellationToken)
		);
		await pdf.CompleteAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Contains("before page 2", exception.Message, StringComparison.Ordinal);
		Assert.Single(ScannedPdf.GetPageSizes(output.ToArray()));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenWritingFailedWhenGoneOnWithThenRefused(bool isCompleting)
	{
		// Arrange
		byte[] page = FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false);
		using FailingStream output = new FailingStream();
		await using ScanPdfWriter pdf = new ScanPdfWriter(output);
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		await pdf.AddPageAsync(new MemoryStream(page), cancellationToken: cancellationToken);
		output.IsFailing = true;

		// Act
		await Assert.ThrowsAsync<IOException>
		(
			() => isCompleting
				? pdf.CompleteAsync(cancellationToken)
				: pdf.AddPageAsync(new MemoryStream(page), cancellationToken: cancellationToken)
		);
		output.IsFailing = false;

		// Assert — part of it is missing, so what followed would be no PDF
		Assert.Equal(1, pdf.PageCount);
		FakeScanJob job = ScanPdfWriterTests.CreateJob(100, page);
		await Assert.ThrowsAsync<InvalidOperationException>(() => pdf.AddAsync(job, cancellationToken));
		await Assert.ThrowsAsync<InvalidOperationException>(() => pdf.CompleteAsync(cancellationToken));
		Assert.Empty(job.Given);
	}

	[Fact]
	public async Task GivenTheCallerCancellingBeforeAPageIsWrittenThenThePdfCanBeGoneOnWith()
	{
		// Arrange
		byte[] page = FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false);
		using MemoryStream output = new MemoryStream();
		await using ScanPdfWriter pdf = new ScanPdfWriter(output);
		using CancellationTokenSource source = new CancellationTokenSource();
		using CancelingStream canceling = new CancelingStream(page, source);
		await pdf.AddPageAsync(new MemoryStream(page), cancellationToken: TestContext.Current.CancellationToken);

		// Act
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pdf.AddPageAsync(canceling, cancellationToken: source.Token));
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pdf.CompleteAsync(source.Token));
		await pdf.CompleteAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Single(ScannedPdf.GetPageSizes(output.ToArray()));
	}

	[Fact]
	public async Task GivenACompletedPdfWhenUsedThenRefusedBeforeAPageIsTaken()
	{
		// Arrange
		FakeScanJob job = new FakeScanJob();
		using MemoryStream page = new MemoryStream(FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false));
		await using ScanPdfWriter pdf = new ScanPdfWriter(new MemoryStream());
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		await pdf.AddPageAsync(page, cancellationToken: cancellationToken);
		await pdf.CompleteAsync(cancellationToken);

		// Act and assert
		await Assert.ThrowsAsync<InvalidOperationException>(() => pdf.AddAsync(job, cancellationToken));
		await Assert.ThrowsAsync<InvalidOperationException>(() => pdf.AddPageAsync(page, cancellationToken: cancellationToken));
		await Assert.ThrowsAsync<InvalidOperationException>(() => pdf.CompleteAsync(cancellationToken));
		Assert.Empty(job.Given);
	}

	[Fact]
	public async Task GivenNothingAddedWhenCompletedThenRefusedAndAPageCanStillBeAdded()
	{
		// Arrange
		using MemoryStream output = new MemoryStream();
		await using ScanPdfWriter pdf = new ScanPdfWriter(output);

		using MemoryStream page = new MemoryStream(FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false));

		// Act
		await Assert.ThrowsAsync<InvalidOperationException>(() => pdf.CompleteAsync(TestContext.Current.CancellationToken));
		long before = output.Length;
		await pdf.AddPageAsync(page, cancellationToken: TestContext.Current.CancellationToken);
		await pdf.CompleteAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(0, before);
		Assert.Single(ScannedPdf.GetPageSizes(output.ToArray()));
	}

	[Fact]
	public async Task GivenADisposedWriterWhenUsedThenRefusedAndItsStreamStaysOpen()
	{
		// Arrange
		using MemoryStream output = new MemoryStream();
		ScanPdfWriter pdf = new ScanPdfWriter(output);
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		await pdf.DisposeAsync();
		await pdf.DisposeAsync();

		// Assert
		await Assert.ThrowsAsync<ObjectDisposedException>(() => pdf.AddAsync(new FakeScanJob(), cancellationToken));
		await Assert.ThrowsAsync<ObjectDisposedException>(() => pdf.CompleteAsync(cancellationToken));
		Assert.True(output.CanWrite);
	}

	[Fact]
	public async Task GivenArgumentsThatCantBeUsedWhenCalledThenRefused()
	{
		// Arrange
		using MemoryStream readOnly = new MemoryStream([], writable: false);
		await using ScanPdfWriter pdf = new ScanPdfWriter(new MemoryStream());
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act and assert
		Assert.Throws<ArgumentNullException>(() => new ScanPdfWriter(null!));
		Assert.Throws<ArgumentException>(() => new ScanPdfWriter(readOnly));
		await Assert.ThrowsAsync<ArgumentNullException>(() => pdf.AddAsync(null!, cancellationToken));
		await Assert.ThrowsAsync<ArgumentNullException>(() => pdf.AddPageAsync(null!, cancellationToken: cancellationToken));
		await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => pdf.AddPageAsync(readOnly, 0, cancellationToken: cancellationToken));
		await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => pdf.AddPageAsync(readOnly, 300, (RasterRotation)4, cancellationToken));
	}

	/// <summary>
	/// Creates a scan that gives JPEGs.
	/// </summary>
	/// <param name="resolution">The resolution it was settled on.</param>
	/// <param name="pages">The JPEGs.</param>
	/// <returns>The scan.</returns>
	private static FakeScanJob CreateJob(int resolution, params byte[][] pages)
	{
		return new FakeScanJob
		{
			Options   = new ScanOptions { Resolution = resolution },
			Documents = pages.Select(page => (ScanFormat.Jpeg, page)).ToList()
		};
	}

	/// <summary>
	/// Reads the image whose quarters differ.
	/// </summary>
	/// <returns>The JPEG.</returns>
	private static Task<byte[]> ReadQuadrantsAsync()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "Data", "quadrants-64x48.jpg");

		return File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Checks the colours of a page's quarters.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="expected">The top left, top right, bottom left and bottom right: red, green, blue or white, by its
	/// first letter.</param>
	private static void AssertQuarters(byte[] pdf, int pageIndex, string expected)
	{
		for (int quarter = 0; quarter < 4; quarter++)
		{
			(int red, int green, int blue) = ScannedPdf.GetPixel(pdf, pageIndex, quarter % 2 == 0 ? 0.25 : 0.75, quarter < 2 ? 0.25 : 0.75);
			char color = expected[quarter];
			Assert.Equal((color is 'R' or 'W', color is 'G' or 'W', color is 'B' or 'W'), (red > 127, green > 127, blue > 127));
		}
	}
}
