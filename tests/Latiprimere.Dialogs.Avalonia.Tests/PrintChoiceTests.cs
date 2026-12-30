using System.Text;
using Latiprimere.Dialogs.Avalonia.Sources;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests;

/// <summary>
/// The document of a choice, which the app prints or queues after the preview has read it.
/// </summary>
public sealed class PrintChoiceTests
{
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenAStreamThePreviewHasReadWhenOpenedThenTheAppGetsAllOfIt(bool canSeek)
	{
		// Arrange
		byte[] bytes = Encoding.UTF8.GetBytes("document");
		await using Stream stream = canSeek ? new MemoryStream(bytes) : new ForwardOnlyStream(bytes);
		PrintSource source = PrintSource.FromContent(PrintContent.FromText(stream, Encoding.Latin1));

		await using (OpenedDocument preview = await source.OpenAsync(PrintOptions.Default, null, TestContext.Current.CancellationToken))
		{
			await preview.Content.Content.CopyToAsync(Stream.Null, TestContext.Current.CancellationToken);
		}

		PrintChoice choice = new PrintChoice(new OfficePrinter(), PrintOptions.Default, source);

		// Act
		List<string> read = [];

		for (int times = 0; times < 2; times++)
		{

			// With a limit, as a stream that isn't handed back would be waited for without end
			PrintContent document = await choice.OpenDocumentAsync(TestContext.Current.CancellationToken)
				.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

			using StreamReader reader = new StreamReader(document.Content, document.TextEncoding!); // Text has one
			read.Add(await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
		}

		// Assert — the reader disposes what it was given, not the app's own stream
		Assert.Equal(["document", "document"], read);
		Assert.True(stream.CanRead);
	}

	[Fact]
	public async Task GivenNoDocumentWhenOpenedThenItSaysSo()
	{
		// Arrange
		PrintChoice choice = new PrintChoice(new OfficePrinter(), PrintOptions.Default);

		// Act
		Exception? exception = await Record.ExceptionAsync(() => choice.OpenDocumentAsync(TestContext.Current.CancellationToken));

		// Assert
		Assert.Contains("ChooseAsync", Assert.IsType<InvalidOperationException>(exception).Message, StringComparison.Ordinal);
	}
}
