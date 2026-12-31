using Xunit;

namespace Latiprimere.Common.Tests.Pixels;

/// <summary>
/// <see cref="PageCrop"/>: what is cut off a page, seen another way.
/// </summary>
public sealed class PageCropTests
{
	[Theory]
	[InlineData(0, "1 2 3 4")]
	[InlineData(1, "4 1 2 3")]
	[InlineData(2, "3 4 1 2")]
	[InlineData(3, "2 3 4 1")]
	[InlineData(4, "1 2 3 4")]
	[InlineData(-1, "2 3 4 1")]
	public void GivenACropWhenThePageIsTurnedThenEachSideGoesWithIt(int quarters, string expected)
	{
		// Arrange — a quarter clockwise takes what was at the top, 2, to the right
		PageCrop crop = new PageCrop(1, 2, 3, 4);

		// Act
		PageCrop turned = crop.Turn(quarters);

		// Assert — left, top, right and bottom
		Assert.Equal(expected, FormattableString.Invariant($"{turned.Left} {turned.Top} {turned.Right} {turned.Bottom}"));
		Assert.Equal(crop, turned.Turn(-quarters));
	}
}
