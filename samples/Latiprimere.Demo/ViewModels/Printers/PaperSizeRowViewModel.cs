using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// One of the printer's paper sizes, with where on it the printer can print: from the capabilities, or, where they
/// don't say, as Windows queues' don't, asked for with <see cref="IPrinter.GetPrintableAreaAsync"/> once it is chosen.
/// </summary>
internal sealed partial class PaperSizeRowViewModel : ObservableObject
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PaperSizeRowViewModel"/> class.
	/// </summary>
	/// <param name="size">The paper size.</param>
	/// <param name="area">Its printable area from the capabilities, or null when they don't say.</param>
	/// <param name="isDefault">Whether it is the printer's default size.</param>
	public PaperSizeRowViewModel(MediaSize size, PrintableArea? area, bool isDefault)
	{
		ArgumentNullException.ThrowIfNull(size);

		this.Size = size;
		this.Area = area;
		this.IsDefault = isDefault;
		this.AreaAsked = area != null;
	}

	/// <summary>Gets the paper size.</summary>
	public MediaSize Size { get; }

	/// <summary>Gets a value indicating whether it is the printer's default size.</summary>
	public bool IsDefault { get; }

	/// <summary>Gets or sets a value indicating whether the printer has been asked for its printable area.</summary>
	public bool AreaAsked { get; set; }

	/// <summary>Gets or sets its printable area, or null when the printer doesn't say.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(Margins), nameof(MarginsText), nameof(BorderlessText))]
	public partial PrintableArea? Area { get; set; }

	/// <summary>Gets the size's name to show.</summary>
	public string DisplayName
	{
		get
		{
			return this.IsDefault ? DemoStrings.FormatDefaultMarked(this.Size.DisplayName) : this.Size.DisplayName;
		}
	}

	/// <summary>Gets the size's PWG name, such as <c>iso_a4_210x297mm</c>.</summary>
	public string Name
	{
		get
		{
			return this.Size.Name;
		}
	}

	/// <summary>Gets its width in millimetres, for the drawing.</summary>
	public double WidthMillimeters
	{
		get
		{
			return this.Size.WidthMillimeters;
		}
	}

	/// <summary>Gets its height in millimetres, for the drawing.</summary>
	public double HeightMillimeters
	{
		get
		{
			return this.Size.HeightMillimeters;
		}
	}

	/// <summary>Gets its margins, for the drawing, or null when the printer doesn't say.</summary>
	public PageMargins? Margins
	{
		get
		{
			return this.Area?.Margins;
		}
	}

	/// <summary>Gets its width by height, in millimetres.</summary>
	public string SizeText
	{
		get
		{
			return DisplayNames.Size(this.Size.WidthMillimeters, this.Size.HeightMillimeters);
		}
	}

	/// <summary>Gets its margins, or that the printer doesn't say.</summary>
	public string MarginsText
	{
		get
		{
			return this.Area == null ? DemoStrings.NotReported : DisplayNames.Margins(this.Area.Margins);
		}
	}

	/// <summary>Gets whether it can be printed to the edge, or that the printer doesn't say.</summary>
	public string BorderlessText
	{
		get
		{
			return DisplayNames.ForYesNo(this.Area?.CanPrintBorderless);
		}
	}
}
