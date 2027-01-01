using Latiprimere.FakeEsclScanner;
using Latiprimere.Scanning.Tests.Fakes;
using Latiprimere.Scanning.Tests.Fixtures;
using Xunit;

namespace Latiprimere.Scanning.Tests;

/// <summary>
/// Saving a scan as one PDF, read back with PDFium.
/// </summary>
public sealed class ScanJobExtensionsTests
{
	[Fact]
	public async Task GivenJpegPagesWhenSavedThenOnePdfWithEachUnchangedAtItsOwnSize()
	{
		// Arrange — A4 at 300 dpi and A5 lying sideways, in JPEGs that say 72 dpi, to a stream that can't seek
		byte[] first = FakePages.CreateJpeg(1, 2480, 3508, 72, 72, isColor: true);
		byte[] second = FakePages.CreateJpeg(2, 2480, 1748, 72, 72, isColor: false);
		FakeScanJob job = ScanJobExtensionsTests.CreateJob(300, first, second);
		AsyncOnlyStream output = new AsyncOnlyStream();

		// Act
		await job.SaveAsPdfAsync(output, TestContext.Current.CancellationToken);

		// Assert
		byte[] pdf = output.ToArray();
		Assert.Equal([(595, 842), (595, 420)], ScannedPdf.GetPageSizes(pdf));
		Assert.True(pdf.AsSpan().IndexOf(first) > 0);
		Assert.True(pdf.AsSpan().IndexOf(second) > pdf.AsSpan().IndexOf(first));
		Assert.True(output.IsFlushed);
		Assert.False(job.IsDisposed);
		Assert.InRange(ScannedPdf.GetMiddleGrey(pdf, 0), FakePages.GetShade(1) - 2, FakePages.GetShade(1) + 2);
		Assert.InRange(ScannedPdf.GetMiddleGrey(pdf, 1), FakePages.GetShade(2) - 2, FakePages.GetShade(2) + 2);
	}

	[Theory]
	[InlineData(150, 595)]
	[InlineData(0, 298)]
	public async Task GivenNoResolutionInTheOptionsWhenSavedThenTheJpegsOwnOr300(int dpi, int expectedWidth)
	{
		// Arrange — a scan system that didn't say what it settled on
		FakeScanJob job = ScanJobExtensionsTests.CreateJob(null, FakePages.CreateJpeg(1, 1240, 1754, dpi, dpi, isColor: false));
		using MemoryStream output = new MemoryStream();

		// Act
		await job.SaveAsPdfAsync(output, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(expectedWidth, Assert.Single(ScannedPdf.GetPageSizes(output.ToArray())).Width);
	}

	[Fact]
	public async Task GivenAPageStoredOnItsSideWhenSavedThenItsPageStandsUp()
	{
		// Arrange — EXIF orientation 6, a quarter turn
		byte[] jpeg = FakePages.CreateJpeg(1, 400, 200, 100, 100, isColor: false);
		byte[] tiff = [(byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8, 0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, 6, 0, 0, 0, 0, 0, 0];
		byte[] exif = [0xFF, 0xE1, 0, (byte)(tiff.Length + 8), .. "Exif\0\0"u8, .. tiff];
		FakeScanJob job = ScanJobExtensionsTests.CreateJob(100, [.. jpeg[..2], .. exif, .. jpeg[2..]]);
		using MemoryStream output = new MemoryStream();

		// Act
		await job.SaveAsPdfAsync(output, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([(144, 288)], ScannedPdf.GetPageSizes(output.ToArray()));
	}

	[Fact]
	public async Task GivenAPdfFromTheScannerWhenSavedThenItIsWrittenAsItIs()
	{
		// Arrange
		byte[] pdf = [.. "%PDF-1.7 the scanner's own"u8];
		FakeScanJob job = new FakeScanJob { Documents = [(ScanFormat.Pdf, pdf)] };
		AsyncOnlyStream output = new AsyncOnlyStream();

		// Act
		await job.SaveAsPdfAsync(output, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(pdf, output.ToArray());
		Assert.True(output.IsFlushed);
	}

	[Theory]
	[InlineData(ScanFormat.Pdf, ScanFormat.Pdf)]
	[InlineData(ScanFormat.Pdf, ScanFormat.Jpeg)]
	[InlineData(ScanFormat.Jpeg, ScanFormat.Pdf)]
	public async Task GivenAPdfAmongSeveralDocumentsWhenSavedThenItFailsRatherThanLosingOne(ScanFormat first, ScanFormat second)
	{
		// Arrange
		byte[] jpeg = FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false);
		FakeScanJob job = new FakeScanJob { Documents = [(first, jpeg), (second, jpeg)] };
		using MemoryStream output = new MemoryStream();

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => job.SaveAsPdfAsync(output, TestContext.Current.CancellationToken));

		// Assert
		Assert.Contains("more than one document", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAJamAfterTwoPagesWhenSavedThenAWholePdfOfTheTwoThenTheFailure()
	{
		// Arrange
		ScanException jam = new ScanException("Paper is stuck.") { Reason = ScanFailureReason.FeederJam };
		byte[] page = FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false);
		FakeScanJob job = new FakeScanJob { Documents = [(ScanFormat.Jpeg, page), (ScanFormat.Jpeg, page)], FailureAfterPages = jam };
		AsyncOnlyStream output = new AsyncOnlyStream();

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => job.SaveAsPdfAsync(output, TestContext.Current.CancellationToken));

		// Assert
		Assert.Same(jam, exception);
		Assert.Equal(2, ScannedPdf.GetPageSizes(output.ToArray()).Count);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(20)]
	public async Task GivenAPageThatIsntAWholeJpegWhenSavedThenThePagesBeforeItThenAScanException(int length)
	{
		// Arrange — cut off within its header, or empty
		byte[] page = FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false);
		FakeScanJob job = ScanJobExtensionsTests.CreateJob(100, page, page[..length]);
		using MemoryStream output = new MemoryStream();

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => job.SaveAsPdfAsync(output, TestContext.Current.CancellationToken));

		// Assert
		Assert.IsType<PrintException>(exception.InnerException);
		Assert.Contains("Page 2", exception.Message, StringComparison.Ordinal);
		Assert.Single(ScannedPdf.GetPageSizes(output.ToArray()));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenNoPageWhenSavedThenItFailsAndNothingIsWritten(bool isFailing)
	{
		// Arrange
		ScanException? failure = isFailing ? new ScanException("Paper is stuck.") : null;
		FakeScanJob job = new FakeScanJob { Pages = 0, FailureAfterPages = failure };
		using MemoryStream output = new MemoryStream();

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => job.SaveAsPdfAsync(output, TestContext.Current.CancellationToken));

		// Assert
		Assert.True(failure is null || ReferenceEquals(failure, exception));
		Assert.Equal(0, output.Length);
	}

	[Fact]
	public async Task GivenMorePagesThanOnePdfHoldsWhenSavedThenThoseThatFitThenAFailure()
	{
		// Arrange — with a small limit in place of nearly 10 GB
		byte[] page = FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false);
		FakeScanJob job = ScanJobExtensionsTests.CreateJob(100, page, page, page, page);
		using MemoryStream output = new MemoryStream();

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>
		(
			() => ScanPdf.SaveAsync(job, output, (page.Length * 2) + 800, TestContext.Current.CancellationToken)
		);

		// Assert
		int pages = ScannedPdf.GetPageSizes(output.ToArray()).Count;
		Assert.InRange(pages, 1, 3);
		Assert.Contains("before page " + (pages + 1), exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenArgumentsThatCantBeUsedWhenSavedThenRefusedBeforeAPageIsTaken()
	{
		// Arrange
		FakeScanJob job = new FakeScanJob();
		using MemoryStream readOnly = new MemoryStream([], writable: false);
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act and assert
		await Assert.ThrowsAsync<ArgumentNullException>(() => ScanJobExtensions.SaveAsPdfAsync(null!, readOnly, cancellationToken));
		await Assert.ThrowsAsync<ArgumentNullException>(() => job.SaveAsPdfAsync(null!, cancellationToken));
		await Assert.ThrowsAsync<ArgumentException>(() => job.SaveAsPdfAsync(readOnly, cancellationToken));
		Assert.Empty(job.Given);
	}

	[Fact]
	public async Task GivenTheCallerCancellingWhenSavedThenCancelled()
	{
		// Arrange
		FakeScanJob job = ScanJobExtensionsTests.CreateJob(100, FakePages.CreateJpeg(1, 100, 100, 100, 100, isColor: false));
		using MemoryStream output = new MemoryStream();

		// Act
		Func<Task> save = () => job.SaveAsPdfAsync(output, new CancellationToken(canceled: true));

		// Assert
		await Assert.ThrowsAnyAsync<OperationCanceledException>(save);
	}

	/// <summary>
	/// Creates a scan that gives JPEGs.
	/// </summary>
	/// <param name="resolution">The resolution it was settled on, or <see langword="null"/>.</param>
	/// <param name="pages">The JPEGs.</param>
	/// <returns>The scan.</returns>
	private static FakeScanJob CreateJob(int? resolution, params byte[][] pages)
	{
		return new FakeScanJob
		{
			Options   = new ScanOptions { Resolution = resolution },
			Documents = pages.Select(page => (ScanFormat.Jpeg, page)).ToList()
		};
	}
}
