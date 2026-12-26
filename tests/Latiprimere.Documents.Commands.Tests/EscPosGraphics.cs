using Xunit;

namespace Latiprimere.Documents.Commands.Tests;

/// <summary>
/// Reads the images of an ESC/POS receipt as a printer would, written apart from the builder from Epson's reference:
/// each <c>GS v 0</c>, one under another from the paper's left.
/// </summary>
internal static class EscPosGraphics
{
	/// <summary>
	/// Prints a receipt of images alone, which may be cut at its end, on white.
	/// </summary>
	/// <param name="commands">The receipt's commands.</param>
	/// <param name="width">The dots the printer prints across the paper.</param>
	/// <returns>The dots, or <see langword="null"/> if it has no images.</returns>
	public static MonochromeImage? Print(byte[] commands, int width)
	{
		int bytesPerRow = (width + 7) / 8;
		List<byte> paper = [];

		// ESC @, reset, and ESC t n, the code page
		Assert.Equal([0x1B, (byte)'@', 0x1B, (byte)'t'], commands[..4]);
		int at = 5;

		while (at + 8 <= commands.Length && commands[at..(at + 4)] is [0x1D, (byte)'v', (byte)'0', 0])
		{
			int across = commands[at + 4] | (commands[at + 5] << 8);
			int down = commands[at + 6] | (commands[at + 7] << 8);
			Assert.InRange(across, 1, bytesPerRow);
			Assert.InRange(down, 1, 255);
			at += 8;

			for (int row = 0; row < down; row++, at += across)
			{
				paper.AddRange(commands[at..(at + across)]);
				paper.AddRange(new byte[bytesPerRow - across]);
			}
		}

		// Nothing after them but a cut, GS V
		Assert.True(at == commands.Length || commands[at..(at + 2)] is [0x1D, (byte)'V'], $"Something else at {at}.");

		return paper.Count == 0 ? null : MonochromeImage.FromPackedRows([.. paper], width, paper.Count / bytesPerRow);
	}
}
