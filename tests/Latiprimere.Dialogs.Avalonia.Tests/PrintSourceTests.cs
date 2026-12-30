using System.Text;
using Latiprimere.Dialogs.Avalonia.Sources;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests;

public sealed class PrintSourceTests
{
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenAStreamWhenOpenedTwiceThenTheWholeDocumentIsReadEachTime(bool canSeek)
	{
		// Arrange — a stream already read past its first two bytes, where the document starts
		byte[] bytes = Encoding.UTF8.GetBytes("--document");
		Stream stream = canSeek ? new MemoryStream(bytes) : new ForwardOnlyStream(bytes);
		await stream.ReadExactlyAsync(new byte[2], TestContext.Current.CancellationToken);
		PrintSource source = PrintSource.FromContent(PrintContent.FromText(stream, Encoding.Latin1));

		// Act
		(string first, PrintContent content) = await PrintSourceTests.ReadAsync(source);
		(string second, _) = await PrintSourceTests.ReadAsync(source);

		// Assert
		Assert.Equal("document", first);
		Assert.Equal("document", second);
		Assert.Equal(DocumentFormat.Text, content.Format);
		Assert.Equal(Encoding.Latin1, content.TextEncoding);
		Assert.True(stream.CanRead);
	}

	[Fact]
	public async Task GivenAStreamBeingReadWhenOpenedAgainThenItWaitsForItsTurn()
	{
		// Arrange
		PrintSource source = PrintSource.FromContent(PrintContent.FromPdf(new MemoryStream([1, 2, 3])));
		OpenedDocument first = await source.OpenAsync(PrintOptions.Default, null, TestContext.Current.CancellationToken);
		using CancellationTokenSource givenUp = new CancellationTokenSource();

		// Act
		Task<OpenedDocument> second = source.OpenAsync(PrintOptions.Default, null, TestContext.Current.CancellationToken);
		Task<OpenedDocument> third = source.OpenAsync(PrintOptions.Default, null, givenUp.Token);
		bool hasWaited = !second.IsCompleted;
		await givenUp.CancelAsync();
		await first.DisposeAsync();
		await first.DisposeAsync();
		OpenedDocument opened = await second.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

		// Assert — disposing twice lets in one reader, not two
		Assert.True(hasWaited);
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => third);
		Assert.False(source.OpenAsync(PrintOptions.Default, null, TestContext.Current.CancellationToken).IsCompleted);
		await opened.DisposeAsync();
	}

	[Fact]
	public async Task GivenAStreamThatCannotSeekWhenAReaderGivesUpThenTheNextStillGetsTheWholeDocument()
	{
		// Arrange
		SlowStream stream = new SlowStream(Encoding.UTF8.GetBytes("a whole document"), canSeek: false);
		PrintSource source = PrintSource.FromContent(PrintContent.FromText(stream, Encoding.UTF8));
		using CancellationTokenSource givenUp = new CancellationTokenSource();
		Task<OpenedDocument> first = source.OpenAsync(PrintOptions.Default, null, givenUp.Token);

		while (stream.Reads < 3)
		{
			await Task.Delay(1, TestContext.Current.CancellationToken);
		}

		// Act
		await givenUp.CancelAsync();
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
		(bool isBeingRead, int reads) = (stream.IsBeingRead, stream.Reads);
		(string text, _) = await PrintSourceTests.ReadAsync(source);

		// Assert
		Assert.False(isBeingRead);
		Assert.InRange(reads, 3, 16);
		Assert.Equal("a whole document", text);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenAStreamThatCannotSeekWhenAReadFailsThenNoReaderGetsPartOfTheDocument(bool isReadBefore)
	{
		// Arrange
		FailingStream stream = new FailingStream([1, 2, 3], isReadBefore ? 1 : 0);
		PrintSource source = PrintSource.FromContent(PrintContent.FromPdf(stream));

		// Act
		Exception? first = await Record.ExceptionAsync(() => source.OpenAsync(PrintOptions.Default, null, TestContext.Current.CancellationToken));
		Exception? second = await Record.ExceptionAsync(() => source.OpenAsync(PrintOptions.Default, null, TestContext.Current.CancellationToken));

		// Assert — the stream would go on after the failure
		Assert.IsType<IOException>(first);
		Assert.IsType<IOException>(second);
	}

	[Fact]
	public async Task GivenAStreamThatFailsWhenOpenedThenEveryReaderIsTold()
	{
		// Arrange
		DetachedStream stream = new DetachedStream([1, 2, 3]);
		PrintSource source = PrintSource.FromContent(PrintContent.FromPdf(stream));
		(_, _) = await PrintSourceTests.ReadAsync(source);
		stream.IsDetached = true;

		// Act
		Task<OpenedDocument> first = source.OpenAsync(PrintOptions.Default, null, TestContext.Current.CancellationToken);
		Task<OpenedDocument> second = source.OpenAsync(PrintOptions.Default, null, TestContext.Current.CancellationToken);

		// Assert — the second isn't left waiting for the first, which failed
		await Assert.ThrowsAsync<IOException>(() => first.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
		await Assert.ThrowsAsync<IOException>(() => second.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GivenAFunctionWhenOpenedThenItGetsTheOptionsAndPaperAndItsStreamIsDisposed()
	{
		// Arrange
		List<PrintOptions> given = [];
		List<MemoryStream> streams = [];

		PrintSource source = PrintSource.Create
		(
			(options, _) =>
			{
				given.Add(options);
				streams.Add(new MemoryStream([1]));

				return Task.FromResult(PrintContent.FromPdf(streams[^1]));
			}
		);

		// Act
		for (int copies = 1; copies <= 2; copies++)
		{
			OpenedDocument opened = await source.OpenAsync(new PrintOptions { Copies = copies }, MediaSize.A5, TestContext.Current.CancellationToken);
			await opened.DisposeAsync();
		}

		// Assert
		Assert.Equal([1, 2], given.Select(options => options.Copies));
		Assert.All(given, options => Assert.Equal(MediaSize.A5, options.MediaSize));
		Assert.Equal(2, streams.Count);
		Assert.All(streams, stream => Assert.False(stream.CanRead));
	}

	[Fact]
	public async Task GivenAFunctionThatGivesAnotherFormatWhenOpenedThenItIsRefusedAndItsStreamDisposed()
	{
		// Arrange
		MemoryStream stream = new MemoryStream([1]);
		PrintSource source = PrintSource.Create((_, _) => Task.FromResult(PrintContent.FromRaw(stream)));

		// Act
		Exception? refusal = await Record.ExceptionAsync(() => source.OpenAsync(PrintOptions.Default, null, TestContext.Current.CancellationToken));

		// Assert
		Assert.IsType<InvalidOperationException>(refusal);
		Assert.False(stream.CanRead);
	}

	/// <summary>Opens the document and reads it all.</summary>
	private static async Task<(string Text, PrintContent Content)> ReadAsync(PrintSource source)
	{
		// With a limit, as a stream that isn't handed back would be waited for without end
		OpenedDocument opened = await source.OpenAsync(PrintOptions.Default, null, TestContext.Current.CancellationToken)
			.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

		await using (opened)
		{
			using StreamReader reader = new StreamReader(opened.Content.Content, Encoding.UTF8, leaveOpen: true);

			return (await reader.ReadToEndAsync(TestContext.Current.CancellationToken), opened.Content);
		}
	}
}
