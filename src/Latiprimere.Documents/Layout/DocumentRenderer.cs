using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Text;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Writes laid-out pages as PDF, a page at a time (ADR 0078, D9).
/// </summary>
internal static class DocumentRenderer
{
	/// <summary>How far a cubic Bézier curve's control points are along a quarter circle's tangents, for its radius
	/// of 1: 4(√2 − 1)/3.</summary>
	private const double Kappa = 0.5522847498307936;

	/// <summary>
	/// Writes a document's pages.
	/// </summary>
	/// <param name="document">The document, for its page size and information.</param>
	/// <param name="pages">Its pages, laid out.</param>
	/// <param name="output">Where the PDF goes; it needn't seek, and isn't disposed.</param>
	internal static void Write(Document document, IReadOnlyList<PageLayout> pages, Stream output)
	{
		DocumentRenderer.Write(document, pages, document.Page.Width.Points, output);
	}

	/// <summary>
	/// Writes a document's pages at a width of their own, such as a whole number of a printer's dots (ADR 0090, D3).
	/// </summary>
	/// <param name="document">The document, for its information.</param>
	/// <param name="pages">Its pages, laid out.</param>
	/// <param name="width">Each page's width, in points.</param>
	/// <param name="output">Where the PDF goes; it needn't seek, and isn't disposed.</param>
	internal static void Write(Document document, IReadOnlyList<PageLayout> pages, double width, Stream output)
	{
		Dictionary<DocumentImage, PdfImageObject> images = new Dictionary<DocumentImage, PdfImageObject>(ReferenceEqualityComparer.Instance);

		using PdfDocumentWriter writer = new PdfDocumentWriter(output)
		{
			Title   = document.Title,
			Author  = document.Author,
			Subject = document.Subject,
		};

		foreach (PageLayout page in pages)
		{
			double height = page.Height;
			writer.BeginPage(width, height);

			foreach (DrawCommand command in page.Commands)
			{
				switch (command)
				{
					case TextCommand text:
						TextDrawer.Draw(writer, height, text.Block, text.X, text.Y, text.Width, text.Alignment);
						break;

					case FillCommand fill:
						DocumentRenderer.DrawFill(writer, height, fill);
						break;

					case BarcodeCommand barcode:
						foreach (FillCommand bar in barcode.ToFills())
						{
							DocumentRenderer.DrawFill(writer, height, bar);
						}

						break;

					case ImageCommand image:
						DocumentRenderer.DrawImage(writer, height, image, images);
						break;

					case LineCommand line:
						DocumentRenderer.DrawLine(writer, height, line);
						break;

					case ShapeCommand shape:
						DocumentRenderer.DrawShape(writer, height, shape);
						break;
				}
			}

			writer.EndPage();
		}

		writer.Complete();
	}

	/// <summary>
	/// Draws a filled rectangle.
	/// </summary>
	private static void DrawFill(PdfDocumentWriter writer, double pageHeight, FillCommand fill)
	{
		writer.FillRectangle(fill.X, pageHeight - fill.Y - fill.Height, fill.Width, fill.Height, fill.Color.Red / 255.0, fill.Color.Green / 255.0, fill.Color.Blue / 255.0);
	}

	/// <summary>
	/// Draws an image, writing it into the file the first time it is drawn, turned as its orientation says and cut
	/// at its space if it covers more.
	/// </summary>
	private static void DrawImage(PdfDocumentWriter writer, double pageHeight, ImageCommand command, Dictionary<DocumentImage, PdfImageObject> images)
	{
		if (!images.TryGetValue(command.Image, out PdfImageObject written))
		{
			written = writer.AddImage(command.Image.Source.Image);
			images.Add(command.Image, written);
		}

		PdfMatrix matrix = ImageOrientation.Matrix(command.Image.Source.Orientation, command.X, pageHeight - command.Y - command.Height, command.Width, command.Height);

		if (command.Clip is not { } clip)
		{
			writer.DrawImage(written, matrix);

			return;
		}

		writer.SaveState();
		writer.AppendRectangle(clip.X, pageHeight - clip.Y - clip.Height, clip.Width, clip.Height);
		writer.ClipPath();
		writer.DrawImage(written, matrix);
		writer.RestoreState();
	}

	/// <summary>
	/// Draws a straight line.
	/// </summary>
	private static void DrawLine(PdfDocumentWriter writer, double pageHeight, LineCommand line)
	{
		writer.SaveState();
		DocumentRenderer.SetStroke(writer, line.Color, line.Thickness, line.Style, line.Cap);
		writer.MoveTo(line.X1, pageHeight - line.Y1);
		writer.LineTo(line.X2, pageHeight - line.Y2);
		writer.StrokePath();
		writer.RestoreState();
	}

	/// <summary>
	/// Draws a box or an ellipse: filled to its edges, and outlined inside them.
	/// </summary>
	private static void DrawShape(PdfDocumentWriter writer, double pageHeight, ShapeCommand shape)
	{
		double bottom = pageHeight - shape.Y - shape.Height;

		writer.SaveState();

		if (shape.Fill is Color fill)
		{
			writer.SetFillColor(fill.Red / 255.0, fill.Green / 255.0, fill.Blue / 255.0);
			DocumentRenderer.AppendShape(writer, shape.IsEllipse, shape.X, bottom, shape.Width, shape.Height, shape.CornerRadius);
			writer.FillPath();
		}

		double thickness = Math.Min(shape.StrokeThickness, Math.Min(shape.Width, shape.Height) / 2);

		if (shape.Stroke is Color stroke && thickness > 0)
		{
			double half = thickness / 2;
			DocumentRenderer.SetStroke(writer, stroke, thickness, shape.StrokeStyle, LineCap.Butt);
			DocumentRenderer.AppendShape(writer, shape.IsEllipse, shape.X + half, bottom + half, shape.Width - thickness, shape.Height - thickness, Math.Max(0, shape.CornerRadius - half));
			writer.StrokePath();
		}

		writer.RestoreState();
	}

	/// <summary>
	/// Sets how lines are stroked: their colour, thickness, dashes and ends.
	/// </summary>
	private static void SetStroke(PdfDocumentWriter writer, Color color, double thickness, LineStyle style, LineCap cap)
	{
		writer.SetStrokeColor(color.Red / 255.0, color.Green / 255.0, color.Blue / 255.0);
		writer.SetLineWidth(thickness);

		writer.SetLineCap(cap switch
		{
			LineCap.Round  => PdfLineCap.Round,
			LineCap.Square => PdfLineCap.ProjectingSquare,
			_              => PdfLineCap.Butt,
		});

		// Caps reach half the thickness past each dash's ends, so dashes are drawn shorter to look the same length
		bool capped = cap != LineCap.Butt;

		switch (style)
		{
			case LineStyle.Dashed:
				writer.SetDash(capped ? [2 * thickness, 4 * thickness] : [3 * thickness, 3 * thickness], 0);
				break;

			case LineStyle.Dotted:
				writer.SetDash(capped ? [0, 2 * thickness] : [thickness, thickness], 0);
				break;
		}
	}

	/// <summary>
	/// Appends a rectangle, with rounded corners if asked, or an ellipse, to the path.
	/// </summary>
	private static void AppendShape(PdfDocumentWriter writer, bool ellipse, double x, double y, double width, double height, double radius)
	{
		if (ellipse)
		{
			double rx = width / 2;
			double ry = height / 2;
			double cx = x + rx;
			double cy = y + ry;
			double kx = rx * DocumentRenderer.Kappa;
			double ky = ry * DocumentRenderer.Kappa;

			writer.MoveTo(cx + rx, cy);
			writer.CurveTo(cx + rx, cy + ky, cx + kx, cy + ry, cx, cy + ry);
			writer.CurveTo(cx - kx, cy + ry, cx - rx, cy + ky, cx - rx, cy);
			writer.CurveTo(cx - rx, cy - ky, cx - kx, cy - ry, cx, cy - ry);
			writer.CurveTo(cx + kx, cy - ry, cx + rx, cy - ky, cx + rx, cy);
			writer.ClosePath();

			return;
		}

		if (radius <= 0)
		{
			writer.AppendRectangle(x, y, width, height);

			return;
		}

		double r = Math.Min(radius, Math.Min(width, height) / 2);
		double k = r * DocumentRenderer.Kappa;
		double right = x + width;
		double top = y + height;

		writer.MoveTo(x + r, y);
		writer.LineTo(right - r, y);
		writer.CurveTo(right - r + k, y, right, y + r - k, right, y + r);
		writer.LineTo(right, top - r);
		writer.CurveTo(right, top - r + k, right - r + k, top, right - r, top);
		writer.LineTo(x + r, top);
		writer.CurveTo(x + r - k, top, x, top - r + k, x, top - r);
		writer.LineTo(x, y + r);
		writer.CurveTo(x, y + r - k, x + r - k, y, x + r, y);
		writer.ClosePath();
	}
}
