using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// The names a template's JSON gives values of enumerations: fixed in the format, not taken from the C# names, so
/// renaming one in code never breaks a file (ADR 0079, T2).
/// </summary>
internal static class TemplateNames
{
	/// <summary>Text alignments.</summary>
	public static readonly (TextAlignment Value, string Name)[] TextAlignments =
		[(TextAlignment.Left, "left"), (TextAlignment.Center, "center"), (TextAlignment.Right, "right"), (TextAlignment.Justify, "justify")];

	/// <summary>Horizontal alignments.</summary>
	public static readonly (HorizontalAlignment Value, string Name)[] HorizontalAlignments =
		[(HorizontalAlignment.Left, "left"), (HorizontalAlignment.Center, "center"), (HorizontalAlignment.Right, "right")];

	/// <summary>Vertical alignments.</summary>
	public static readonly (VerticalAlignment Value, string Name)[] VerticalAlignments =
		[(VerticalAlignment.Top, "top"), (VerticalAlignment.Middle, "middle"), (VerticalAlignment.Bottom, "bottom")];

	/// <summary>Image fits.</summary>
	public static readonly (ImageFit Value, string Name)[] ImageFits =
		[(ImageFit.Contain, "contain"), (ImageFit.Cover, "cover"), (ImageFit.Stretch, "stretch")];

	/// <summary>How panels place their items.</summary>
	public static readonly (PanelMode Value, string Name)[] PanelModes =
		[(PanelMode.StackVertically, "stackVertically"), (PanelMode.StackHorizontally, "stackHorizontally"), (PanelMode.Absolute, "absolute"), (PanelMode.FlowHorizontally, "flowHorizontally"), (PanelMode.FlowVertically, "flowVertically")];

	/// <summary>Line directions.</summary>
	public static readonly (LineDirection Value, string Name)[] LineDirections =
		[(LineDirection.Horizontal, "horizontal"), (LineDirection.Vertical, "vertical")];

	/// <summary>Line styles.</summary>
	public static readonly (LineStyle Value, string Name)[] LineStyles =
		[(LineStyle.Solid, "solid"), (LineStyle.Dashed, "dashed"), (LineStyle.Dotted, "dotted")];

	/// <summary>Line caps.</summary>
	public static readonly (LineCap Value, string Name)[] LineCaps =
		[(LineCap.Butt, "butt"), (LineCap.Round, "round"), (LineCap.Square, "square")];

	/// <summary>Barcode symbologies.</summary>
	public static readonly (BarcodeKind Value, string Name)[] BarcodeKinds =
	[
		(BarcodeKind.Code128, "code128"), (BarcodeKind.Code39, "code39"), (BarcodeKind.Ean13, "ean13"), (BarcodeKind.Ean8, "ean8"),
		(BarcodeKind.UpcA, "upcA"), (BarcodeKind.Interleaved2Of5, "interleaved2of5"), (BarcodeKind.QrCode, "qrCode"),
		(BarcodeKind.DataMatrix, "dataMatrix"), (BarcodeKind.Pdf417, "pdf417"),
	];

	/// <summary>QR codes' error correction levels.</summary>
	public static readonly (QrErrorCorrection Value, string Name)[] QrErrorCorrections =
		[(QrErrorCorrection.Low, "low"), (QrErrorCorrection.Medium, "medium"), (QrErrorCorrection.Quartile, "quartile"), (QrErrorCorrection.High, "high")];

	/// <summary>The standard fonts.</summary>
	public static readonly (FontFamily Value, string Name)[] Families =
	[
		(FontFamily.Helvetica, "Helvetica"), (FontFamily.Times, "Times"), (FontFamily.Courier, "Courier"),
		(FontFamily.Symbol, "Symbol"), (FontFamily.ZapfDingbats, "ZapfDingbats"),
	];

	/// <summary>
	/// Gives a value's name.
	/// </summary>
	/// <typeparam name="T">The enumeration.</typeparam>
	/// <param name="names">Its names.</param>
	/// <param name="value">The value.</param>
	/// <returns>The name.</returns>
	public static string Of<T>((T Value, string Name)[] names, T value)
	{
		foreach ((T known, string name) in names)
		{
			if (EqualityComparer<T>.Default.Equals(known, value))
			{
				return name;
			}
		}

		throw new ArgumentOutOfRangeException(nameof(value), value, null);
	}
}
