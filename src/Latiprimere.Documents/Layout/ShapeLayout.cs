using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Lays out what is drawn rather than written: images (ADR 0078, D7), lines, boxes and ellipses (D5). None of them
/// splits across pages.
/// </summary>
internal static class ShapeLayout
{
	/// <summary>
	/// Lays an image out: as wide as its space and as tall as its shape makes it, kept to a space whose height is
	/// fixed, or filling that space.
	/// </summary>
	/// <param name="image">The image.</param>
	/// <param name="region">Its space.</param>
	/// <param name="context">The layout's state.</param>
	/// <returns>How it went.</returns>
	internal static LayoutResult LayoutImage(ImageElement image, LayoutRegion region, LayoutContext context)
	{
		// A document's images are checked to be there: only a template's may be placeholders
		DocumentImage picture = image.Image!;
		double pixelWidth = picture.PixelWidth;
		double pixelHeight = picture.PixelHeight;
		double width = region.Width;

		if (width <= 0)
		{
			return LayoutResult.Complete(0, 0);
		}

		if (image.Fit == ImageFit.Contain)
		{
			double height = width * pixelHeight / pixelWidth;

			// Where nothing more can go on another page, the image is made smaller to fit
			if (!region.CanSplit && height > region.MaxHeight)
			{
				height = Math.Max(0, region.MaxHeight);
				width = height * pixelWidth / pixelHeight;
			}

			if (height > region.MaxHeight + ElementLayout.Tolerance)
			{
				return LayoutResult.NothingFits;
			}

			ShapeLayout.Add(context, new ImageCommand(picture, region.X, region.Y, width, height, null), width, height);

			return LayoutResult.Complete(height, width);
		}

		// Covering or stretched over the space: as tall as it is made, or as the image's shape where it isn't
		double boxHeight = region.MinHeight > 0 ? Math.Min(region.MinHeight, region.MaxHeight) : width * pixelHeight / pixelWidth;

		if (boxHeight > region.MaxHeight + ElementLayout.Tolerance)
		{
			return LayoutResult.NothingFits;
		}

		if (image.Fit == ImageFit.Stretch)
		{
			ShapeLayout.Add(context, new ImageCommand(picture, region.X, region.Y, width, boxHeight, null), width, boxHeight);
		}
		else
		{
			double scale = Math.Max(width / pixelWidth, boxHeight / pixelHeight);
			double drawnWidth = pixelWidth * scale;
			double drawnHeight = pixelHeight * scale;
			ImageCommand command = new ImageCommand(picture, region.X + ((width - drawnWidth) / 2), region.Y + ((boxHeight - drawnHeight) / 2), drawnWidth, drawnHeight, (region.X, region.Y, width, boxHeight));
			ShapeLayout.Add(context, command, width, boxHeight);
		}

		return LayoutResult.Complete(boxHeight, width);
	}

	/// <summary>
	/// Lays a line out: across its space, as tall as it is thick, or down it, as tall as the space is made.
	/// </summary>
	/// <param name="line">The line.</param>
	/// <param name="region">Its space.</param>
	/// <param name="context">The layout's state.</param>
	/// <returns>How it went.</returns>
	internal static LayoutResult LayoutLine(LineElement line, LayoutRegion region, LayoutContext context)
	{
		double thickness = line.Thickness.Points;

		if (line.Direction == LineDirection.Vertical)
		{
			double height = Math.Max(0, Math.Min(region.MinHeight, region.MaxHeight));
			double x = region.X + (thickness / 2);

			if (thickness > 0 && height > 0)
			{
				context.Commands.Add(new LineCommand(x, region.Y, x, region.Y + height, thickness, line.Color, line.Style, line.Cap));
			}

			return LayoutResult.Complete(height, Math.Min(thickness, region.Width));
		}

		if (thickness > region.MaxHeight + ElementLayout.Tolerance)
		{
			return LayoutResult.NothingFits;
		}

		double y = region.Y + (thickness / 2);

		if (thickness > 0 && region.Width > 0)
		{
			context.Commands.Add(new LineCommand(region.X, y, region.X + region.Width, y, thickness, line.Color, line.Style, line.Cap));
		}

		return LayoutResult.Complete(thickness, region.Width);
	}

	/// <summary>
	/// Lays a box or an ellipse out, filling its space as tall as the space is made.
	/// </summary>
	/// <param name="shape">The shape.</param>
	/// <param name="region">Its space.</param>
	/// <param name="context">The layout's state.</param>
	/// <returns>How it went.</returns>
	internal static LayoutResult LayoutShape(ShapeElement shape, LayoutRegion region, LayoutContext context)
	{
		double width = region.Width;
		double height = Math.Max(0, Math.Min(region.MinHeight, region.MaxHeight));

		if (width > 0 && height > 0 && (shape.Fill is not null || (shape.Stroke is not null && shape.StrokeThickness.Points > 0)))
		{
			double radius = shape is BoxElement box ? Math.Min(box.CornerRadius.Points, Math.Min(width, height) / 2) : 0;
			context.Commands.Add(new ShapeCommand(shape is EllipseElement, region.X, region.Y, width, height, shape.Fill, shape.Stroke, shape.StrokeThickness.Points, shape.StrokeStyle, radius));
		}

		return LayoutResult.Complete(height, width);
	}

	/// <summary>
	/// Adds an image, if it has any size.
	/// </summary>
	private static void Add(LayoutContext context, ImageCommand command, double width, double height)
	{
		if (width > 0 && height > 0)
		{
			context.Commands.Add(command);
		}
	}
}
