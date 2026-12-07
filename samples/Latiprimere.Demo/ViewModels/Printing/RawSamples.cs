using Latiprimere.Demo.Resources;
using Latiprimere.Documents.Commands;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// The raw printer-language samples the demo offers, built when chosen with Latiprimere.Documents.Commands (ADR 0072):
/// a ZPL label and an ESC/POS receipt, with text, a barcode and a QR code.
/// </summary>
internal static class RawSamples
{
	/// <summary>The ZPL label's name.</summary>
	public const string ZplLabel = "zpl-label";

	/// <summary>The ESC/POS receipt's name.</summary>
	public const string EscPosReceipt = "escpos-receipt";

	private const string ProjectAddress = "https://github.com/bananocraft-miner82/Latiprimere"; // What the QR codes hold

	/// <summary>Gets the choices: a file of the user's own, or one of the samples.</summary>
	public static IReadOnlyList<OptionChoice> Choices { get; } =
	[
		new OptionChoice(DemoStrings.RawFromFile, null),
		new OptionChoice(DemoStrings.RawSampleZpl, RawSamples.ZplLabel),
		new OptionChoice(DemoStrings.RawSampleEscPos, RawSamples.EscPosReceipt),
	];

	/// <summary>
	/// Builds a sample.
	/// </summary>
	/// <param name="name">The sample's name, <see cref="ZplLabel"/> or <see cref="EscPosReceipt"/>.</param>
	/// <returns>Its commands.</returns>
	/// <exception cref="ArgumentOutOfRangeException">There's no sample of that name.</exception>
	public static byte[] Read(string name)
	{
		return name switch
		{
			RawSamples.ZplLabel      => RawSamples.BuildLabel(),
			RawSamples.EscPosReceipt => RawSamples.BuildReceipt(),
			_                        => throw new ArgumentOutOfRangeException(nameof(name), name, null),
		};
	}

	/// <summary>
	/// Builds the label: 100 × 60 mm at 203 dpi, with a heading, a Code 128 barcode and a QR code.
	/// </summary>
	/// <returns>The label's ZPL.</returns>
	private static byte[] BuildLabel()
	{
		return new ZplLabel(new ZplLabelSettings { WidthMillimeters = 100, LengthMillimeters = 60 })
			.Text(40, 30, "Latiprimere Demo", ZplFont.Scalable(40))
			.Text(40, 85, "A label built with ZplLabel", ZplFont.Scalable(26))
			.Box(40, 125, 720, 3)
			.Code128(40, 150, "1234567890", heightDots: 80)
			.QrCode(560, 140, RawSamples.ProjectAddress, magnification: 4)
			.ToArray();
	}

	/// <summary>
	/// Builds the receipt: for 80 mm paper, with a heading, priced lines in columns, a total and a QR code, then cut.
	/// </summary>
	/// <returns>The receipt's ESC/POS.</returns>
	private static byte[] BuildReceipt()
	{
		EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { CodePage = EscPosCodePage.Pc858 });

		return receipt
			.Align(EscPosAlignment.Center)
			.Bold()
			.Size(2, 2)
			.Line("Latiprimere Demo")
			.Normal()
			.Line("A receipt built with EscPosReceipt")
			.Line()
			.Align(EscPosAlignment.Left)
			.Columns("Paper roll", "€1.00")
			.Columns("Label stock", "€2.50")
			.Line(new string('-', receipt.CharactersPerLine))
			.Bold()
			.Columns("Total", "€3.50")
			.Bold(on: false)
			.Line()
			.Align(EscPosAlignment.Center)
			.QrCode(RawSamples.ProjectAddress, moduleSize: 5)
			.Feed(4)
			.Cut()
			.ToArray();
	}
}
