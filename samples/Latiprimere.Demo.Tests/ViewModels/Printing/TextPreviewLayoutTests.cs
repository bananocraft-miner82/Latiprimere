using Latiprimere.Demo.ViewModels.Printing;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printing;

public sealed class TextPreviewLayoutTests
{
	// A4 in points: 595 by 842, so 87 columns of Courier and 64 lines within half-inch margins
	private const double Width = 595;
	private const double Height = 842;

	[Fact]
	public void GivenALongLineWhenLaidOutThenWrapsAtASpace()
	{
		// Arrange
		string line = new string('a', 80) + " " + new string('b', 20);

		// Act
		IReadOnlyList<IReadOnlyList<string>> pages = TextPreviewLayout.Layout(line, TextPreviewLayoutTests.Width, TextPreviewLayoutTests.Height);

		// Assert
		Assert.Equal([new string('a', 80), new string('b', 20)], pages[0]);
	}

	[Fact]
	public void GivenALineWithoutSpacesWhenLaidOutThenBreaksItAtTheEdge()
	{
		// Arrange
		string line = new string('x', 100);

		// Act
		IReadOnlyList<IReadOnlyList<string>> pages = TextPreviewLayout.Layout(line, TextPreviewLayoutTests.Width, TextPreviewLayoutTests.Height);

		// Assert
		Assert.Equal([87, 13], pages[0].Select(wrapped => wrapped.Length));
	}

	[Fact]
	public void GivenTabsWhenLaidOutThenTheyStopEveryEightColumns()
	{
		// Arrange
		const string line = "ab\tc";

		// Act
		IReadOnlyList<IReadOnlyList<string>> pages = TextPreviewLayout.Layout(line, TextPreviewLayoutTests.Width, TextPreviewLayoutTests.Height);

		// Assert
		Assert.Equal("ab      c", pages[0][0]);
	}

	[Fact]
	public void GivenMoreLinesThanAPageHoldsWhenLaidOutThenStartsAnotherPage()
	{
		// Arrange
		string text = string.Join('\n', Enumerable.Range(1, 70));

		// Act
		IReadOnlyList<IReadOnlyList<string>> pages = TextPreviewLayout.Layout(text, TextPreviewLayoutTests.Width, TextPreviewLayoutTests.Height);

		// Assert
		Assert.Equal([64, 6], pages.Select(page => page.Count));
	}

	[Fact]
	public void GivenAFormFeedAndAFinalCtrlZWhenLaidOutThenStartsAPageAndDropsTheCtrlZ()
	{
		// Arrange
		const string text = "one\r\ntwo\fthree\u001A";

		// Act
		IReadOnlyList<IReadOnlyList<string>> pages = TextPreviewLayout.Layout(text, TextPreviewLayoutTests.Width, TextPreviewLayoutTests.Height);

		// Assert
		Assert.Equal(["one", "two"], pages[0]);
		Assert.Equal(["three"], pages[1]);
	}
}
