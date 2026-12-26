using Latiprimere.Documents.Layout;
using Latiprimere.Documents.Text;

namespace Latiprimere.Documents.Tests.Layout;

/// <summary>
/// Reads laid-out pages back: each line of text with where it sits, and each filled rectangle, so layout is tested
/// before anything is drawn (ADR 0078, D12).
/// </summary>
internal static class LaidOut
{
	/// <summary>
	/// Makes page settings whose content is a size in points, from the page's top left. Paper sizes are kept to a
	/// hundredth of a millimetre, so the page is a little larger, and the right and bottom margins take the rest.
	/// </summary>
	/// <param name="width">The content's width, in points.</param>
	/// <param name="height">Its height, in points.</param>
	/// <returns>The settings.</returns>
	public static PageSettings Page(double width, double height)
	{
		double widthMillimeters = Math.Ceiling(Length.FromPoints(width).Millimeters * 100) / 100 + 0.01;
		double heightMillimeters = Math.Ceiling(Length.FromPoints(height).Millimeters * 100) / 100 + 0.01;
		PageSettings settings = PageSettings.For(MediaSize.Custom(widthMillimeters, heightMillimeters));

		return settings.WithMargins(new Edges(Length.Zero, Length.Zero, settings.Width - Length.FromPoints(width), settings.Height - Length.FromPoints(height)));
	}

	/// <summary>
	/// Gets a page's lines of text, in the order drawn.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>Each line's text, its left and top as drawn, and its width, in points.</returns>
	public static List<Line> Lines(PageLayout page)
	{
		List<Line> lines = new List<Line>();

		foreach (TextCommand command in page.Commands.OfType<TextCommand>())
		{
			double top = command.Y;

			foreach (TextLine line in command.Block.Lines)
			{
				double spare = Math.Max(0, command.Width - line.Width);
				double left = command.X + command.Alignment switch
				{
					TextAlignment.Center => spare / 2,
					TextAlignment.Right  => spare,
					_                    => 0,
				};
				string text = string.Concat(line.Fragments.SelectMany(fragment => fragment.Codes).Select(code => code == 0x85 ? '\u2026' : (char)code));
				lines.Add(new Line(text, left, top, line.Width));
				top += line.Height;
			}
		}

		return lines;
	}

	/// <summary>
	/// Gets the text of every line of a page.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>The lines' text.</returns>
	public static string[] Texts(PageLayout page)
	{
		return LaidOut.Lines(page).Select(line => line.Text).ToArray();
	}

	/// <summary>
	/// Gets a page's filled rectangles, in the order drawn, each barcode's bars among them.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>The rectangles.</returns>
	public static List<FillCommand> Fills(PageLayout page)
	{
		return page.Commands.SelectMany(command => command switch
		{
			FillCommand fill       => [fill],
			BarcodeCommand barcode => barcode.ToFills(),
			_                      => []
		}).ToList();
	}

	/// <summary>
	/// Makes text of numbered lines, one under another: "L1", "L2" and so on.
	/// </summary>
	/// <param name="count">How many.</param>
	/// <param name="prefix">What each line starts with.</param>
	/// <returns>The text.</returns>
	public static string NumberedLines(int count, string prefix = "L")
	{
		return string.Join('\n', Enumerable.Range(1, count).Select(number => prefix + number));
	}

	/// <summary>
	/// A line of text as laid out.
	/// </summary>
	/// <param name="Text">Its text.</param>
	/// <param name="Left">Its left as drawn, alignment included, in points.</param>
	/// <param name="Top">Its top, in points.</param>
	/// <param name="Width">Its width, in points.</param>
	public sealed record Line(string Text, double Left, double Top, double Width);
}
