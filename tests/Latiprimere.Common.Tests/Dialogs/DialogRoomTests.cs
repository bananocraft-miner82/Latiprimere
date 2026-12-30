using Xunit;

namespace Latiprimere.Common.Tests.Dialogs;

/// <summary>
/// <see cref="DialogRoom"/>: how large a dialog may open.
/// </summary>
public sealed class DialogRoomTests
{
	[Theory]
	[InlineData(960, 492, 944, 444)]
	[InlineData(10, 20, 0, 0)]
	public void GivenAScreenWhenAskedForItsRoomThenTheWindowsFrameIsLeftOut(double width, double height, double expectedWidth, double expectedHeight)
	{
		// Act
		(double Width, double Height) room = DialogRoom.Find(width, height);

		// Assert
		Assert.Equal((expectedWidth, expectedHeight), room);
	}
}
