using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Latiprimere.Demo.Views;

/// <summary>
/// Draws a paper size to scale, with the area inside its margins where the printer can print.
/// </summary>
public sealed class PrintableAreaView : Control
{
	/// <summary>The paper's width in millimetres.</summary>
	public static readonly StyledProperty<double> PaperWidthProperty =
		AvaloniaProperty.Register<PrintableAreaView, double>(nameof(PaperWidth));

	/// <summary>The paper's height in millimetres.</summary>
	public static readonly StyledProperty<double> PaperHeightProperty =
		AvaloniaProperty.Register<PrintableAreaView, double>(nameof(PaperHeight));

	/// <summary>The paper's margins, or null when the printer doesn't say.</summary>
	public static readonly StyledProperty<PageMargins?> PaperMarginsProperty =
		AvaloniaProperty.Register<PrintableAreaView, PageMargins?>(nameof(PaperMargins));

	private const double Padding = 8;      // Room around the paper, in pixels
	private const double DashLength = 4;   // The printable area's outline's dashes, in pixels

	private static readonly IPen PaperPen = new Pen(Brushes.Gray, 1);
	private static readonly IBrush AreaFill = new SolidColorBrush(Colors.DodgerBlue, 0.15);
	private static readonly IPen AreaPen = new Pen(Brushes.DodgerBlue, 1, new DashStyle([PrintableAreaView.DashLength, PrintableAreaView.DashLength], 0));

	/// <summary>
	/// Initialises static members of the <see cref="PrintableAreaView"/> class: any change redraws it.
	/// </summary>
	static PrintableAreaView()
	{
		Control.AffectsRender<PrintableAreaView>(
			PrintableAreaView.PaperWidthProperty,
			PrintableAreaView.PaperHeightProperty,
			PrintableAreaView.PaperMarginsProperty);
	}

	/// <summary>Gets or sets the paper's width in millimetres.</summary>
	public double PaperWidth
	{
		get
		{
			return this.GetValue(PrintableAreaView.PaperWidthProperty);
		}

		set
		{
			this.SetValue(PrintableAreaView.PaperWidthProperty, value);
		}
	}

	/// <summary>Gets or sets the paper's height in millimetres.</summary>
	public double PaperHeight
	{
		get
		{
			return this.GetValue(PrintableAreaView.PaperHeightProperty);
		}

		set
		{
			this.SetValue(PrintableAreaView.PaperHeightProperty, value);
		}
	}

	/// <summary>Gets or sets the paper's margins, or null when the printer doesn't say.</summary>
	public PageMargins? PaperMargins
	{
		get
		{
			return this.GetValue(PrintableAreaView.PaperMarginsProperty);
		}

		set
		{
			this.SetValue(PrintableAreaView.PaperMarginsProperty, value);
		}
	}

	/// <inheritdoc/>
	public override void Render(DrawingContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		base.Render(context);

		double width = this.PaperWidth;
		double height = this.PaperHeight;
		double roomWidth = this.Bounds.Width - (2 * PrintableAreaView.Padding);
		double roomHeight = this.Bounds.Height - (2 * PrintableAreaView.Padding);

		if (width <= 0 || height <= 0 || roomWidth <= 0 || roomHeight <= 0)
		{
			return;
		}

		// The paper to scale, as big as fits, in the middle
		double scale = Math.Min(roomWidth / width, roomHeight / height);
		Rect paper = new Rect(
			(this.Bounds.Width - (width * scale)) / 2,
			(this.Bounds.Height - (height * scale)) / 2,
			width * scale,
			height * scale);

		context.DrawRectangle(Brushes.White, PrintableAreaView.PaperPen, paper);

		// The printable area inside the margins, when the printer says what they are
		if (this.PaperMargins is PageMargins margins)
		{
			Rect area = new Rect(
				paper.X + (margins.LeftMillimeters * scale),
				paper.Y + (margins.TopMillimeters * scale),
				Math.Max(0, paper.Width - ((margins.LeftMillimeters + margins.RightMillimeters) * scale)),
				Math.Max(0, paper.Height - ((margins.TopMillimeters + margins.BottomMillimeters) * scale)));

			context.DrawRectangle(PrintableAreaView.AreaFill, PrintableAreaView.AreaPen, area);
		}
	}
}
