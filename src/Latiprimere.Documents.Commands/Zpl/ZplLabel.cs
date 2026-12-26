using System.Buffers;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using Latiprimere.Documents.Commands.Resources;

namespace Latiprimere.Documents.Commands;

/// <summary>
/// Builds a label in ZPL II, the language of Zebra label printers and of many others' that emulate it: text in the
/// printer's fonts, lines and boxes, barcodes and QR codes in the printer's own commands, and images (ADR 0072).
/// </summary>
/// <remarks>
/// <para>
/// Each method adds a field at a position in dots from the label's top left and returns the label, so calls can be
/// chained; <see cref="ToPrintContent"/> then gives the label to print with <c>PrintContent.FromRaw</c>'s route. Use
/// <see cref="Dots"/> to place things in millimetres at the printer's resolution.
/// </para>
/// <para>
/// Text is escaped, so <c>^</c> and <c>~</c> in it print rather than start commands. Barcode data is checked as it
/// is added, and fields that start off a label of known size are refused, so mistakes show here rather than as a
/// blank label. What can't be checked: text that runs off the edge, and whether the printer has the font or
/// symbology used. The commands are those of Zebra's ZPL II programming guide; printers that emulate ZPL may lack
/// some.
/// </para>
/// </remarks>
public sealed class ZplLabel
{
	/// <summary>The largest position or size ZPL takes, in dots.</summary>
	private const int MaxDots = 32000;

	/// <summary>The most copies <c>^PQ</c> takes.</summary>
	private const int MaxCopies = 99_999_999;

	/// <summary>The most bytes a graphic may have in one <c>^GF</c>, before they are compressed.</summary>
	private const int MaxGraphicBytes = 99_999;

	private readonly ArrayBufferWriter<byte> fields = new ArrayBufferWriter<byte>(); // The fields' commands, in order
	private readonly Encoding encoding;                         // The text's encoding, throwing on what it can't take

	/// <summary>
	/// Initialises a new instance of the <see cref="ZplLabel"/> class.
	/// </summary>
	/// <param name="settings">The label's size, the printer's resolution and the encodings; <see langword="null"/>
	/// for <see cref="ZplLabelSettings.Default"/>.</param>
	/// <exception cref="ArgumentOutOfRangeException">The resolution, a size, the origin or an encoding is out of
	/// range.</exception>
	/// <exception cref="ArgumentException">A side is given both in dots and in millimetres.</exception>
	public ZplLabel(ZplLabelSettings? settings = null)
	{
		settings ??= ZplLabelSettings.Default;

		ArgumentOutOfRangeException.ThrowIfLessThan(settings.Dpi, 100, nameof(settings));
		ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.Dpi, 1200, nameof(settings));
		ArgumentOutOfRangeException.ThrowIfUndefined(settings.Encoding, nameof(settings));
		ArgumentOutOfRangeException.ThrowIfUndefined(settings.ImageEncoding, nameof(settings));
		ZplLabel.CheckRange(settings.HomeX, 0, nameof(settings));
		ZplLabel.CheckRange(settings.HomeY, 0, nameof(settings));

		this.Settings = settings;
		this.WidthDots = this.ResolveSide(settings.WidthDots, settings.WidthMillimeters, nameof(settings));
		this.LengthDots = this.ResolveSide(settings.LengthDots, settings.LengthMillimeters, nameof(settings));
		this.encoding = ZplLabel.CreateEncoding(settings.Encoding);
	}

	/// <summary>
	/// Gets the settings the label was made with.
	/// </summary>
	public ZplLabelSettings Settings { get; }

	/// <summary>
	/// Gets the label's width in dots, from <see cref="ZplLabelSettings.WidthDots"/> or
	/// <see cref="ZplLabelSettings.WidthMillimeters"/>, or <see langword="null"/> for the printer's own.
	/// </summary>
	public int? WidthDots { get; }

	/// <summary>
	/// Gets the label's length in dots, or <see langword="null"/> for the printer's own.
	/// </summary>
	public int? LengthDots { get; }

	/// <summary>
	/// Puts several labels in one job, one after another, each printed once.
	/// </summary>
	/// <param name="labels">The labels.</param>
	/// <returns>The job's content.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="labels"/> or one of them is
	/// <see langword="null"/>.</exception>
	public static PrintContent Combine(IEnumerable<ZplLabel> labels)
	{
		return ZplLabel.Combine(labels, copies: 1);
	}

	/// <summary>
	/// Puts several labels in one job, each printed several times (<c>^PQ</c>): every copy of the first, then every
	/// copy of the second, and so on. For whole sets, one after another, give the labels again for each set.
	/// </summary>
	/// <param name="labels">The labels.</param>
	/// <param name="copies">How many of each to print, 1 to 99,999,999.</param>
	/// <returns>The job's content.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="labels"/> or one of them is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="copies"/> is out of range.</exception>
	public static PrintContent Combine(IEnumerable<ZplLabel> labels, int copies)
	{
		ArgumentNullException.ThrowIfNull(labels);
		ArgumentOutOfRangeException.ThrowIfLessThan(copies, 1);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(copies, ZplLabel.MaxCopies);

		MemoryStream content = new MemoryStream();

		foreach (ZplLabel label in labels)
		{
			ArgumentNullException.ThrowIfNull(label, nameof(labels));
			label.WriteTo(content, copies);
		}

		content.Position = 0;

		return PrintContent.FromRaw(content);
	}

	/// <summary>
	/// Converts millimetres to dots at the label's resolution, rounded to the nearest dot.
	/// </summary>
	/// <param name="millimeters">The length in millimetres.</param>
	/// <returns>The dots.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="millimeters"/> is negative or not a
	/// number.</exception>
	public int Dots(double millimeters)
	{
		return ZplLabel.ToDots(millimeters, this.Settings.Dpi, nameof(millimeters));
	}

	/// <summary>
	/// Adds a line of text in a font (<c>^A</c>, <c>^FD</c>).
	/// </summary>
	/// <param name="x">The left of the text, in dots.</param>
	/// <param name="y">The top of the text, in dots.</param>
	/// <param name="text">The text, on one line; use <see cref="TextBlock"/> for several.</param>
	/// <param name="font">The font and its size.</param>
	/// <param name="rotation">How far the text is turned.</param>
	/// <param name="reverse">Whether to print it white on what is drawn before it, such as a black box
	/// (<c>^FR</c>).</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="font"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The text has a control character, or one the encoding can't
	/// take.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or the turn isn't
	/// defined.</exception>
	public ZplLabel Text(int x, int y, string text, ZplFont font, ZplRotation rotation = ZplRotation.Normal, bool reverse = false)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(font);
		ArgumentException.ThrowIfControlCharacter(text, CodePages.ControlCharacterMessage);

		byte[] data = this.Encode(text, nameof(text));

		this.StartField(x, y);
		this.WriteAscii(reverse ? "^FR" : string.Empty);
		this.WriteAscii(font.ToCommand(rotation));
		this.WriteData(data);

		return this;
	}

	/// <summary>
	/// Adds text wrapped in a block of a width, over as many lines as it needs up to a limit, lined up as asked
	/// (<c>^FB</c>). Line breaks in the text start new lines.
	/// </summary>
	/// <param name="x">The left of the block, in dots.</param>
	/// <param name="y">The top of the block, in dots.</param>
	/// <param name="widthDots">The block's width, in dots.</param>
	/// <param name="maxLines">The most lines; text beyond them overprints the last.</param>
	/// <param name="text">The text.</param>
	/// <param name="font">The font and its size.</param>
	/// <param name="alignment">How the lines line up.</param>
	/// <param name="lineSpacingDots">Extra space between lines, in dots; negative to close them up.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="font"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The text has a control character other than a line break, or one the
	/// encoding can't take.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel TextBlock
	(
		int              x,
		int              y,
		int              widthDots,
		int              maxLines,
		string           text,
		ZplFont          font,
		ZplTextAlignment alignment = ZplTextAlignment.Left,
		int              lineSpacingDots = 0
	)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(font);
		ZplLabel.CheckRange(widthDots, 1, nameof(widthDots));
		ArgumentOutOfRangeException.ThrowIfLessThan(maxLines, 1);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(maxLines, 9999);
		ArgumentOutOfRangeException.ThrowIfLessThan(lineSpacingDots, -9999);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(lineSpacingDots, 9999);

		char justification = alignment switch
		{
			ZplTextAlignment.Left      => 'L',
			ZplTextAlignment.Center    => 'C',
			ZplTextAlignment.Right     => 'R',
			ZplTextAlignment.Justified => 'J',
			_                          => throw new ArgumentOutOfRangeException(nameof(alignment), alignment, null),
		};

		string normalised = text.Replace("\r\n", "\n", StringComparison.Ordinal);

		ArgumentException.ThrowIfControlCharacter(normalised, CodePages.ControlCharacterMessage, allowLineFeeds: true, nameof(text));

		// In a field block a backslash starts a code: \& breaks the line, and \\ is a backslash
		string block = normalised
			.Replace("\\", "\\\\", StringComparison.Ordinal)
			.Replace("\n", "\\&", StringComparison.Ordinal);

		byte[] data = this.Encode(block, nameof(text));

		this.StartField(x, y);
		this.WriteAscii(font.ToCommand(ZplRotation.Normal));
		this.WriteAscii(ZplLabel.Invariant($"^FB{widthDots},{maxLines},{lineSpacingDots},{justification},0"));
		this.WriteData(data);

		return this;
	}

	/// <summary>
	/// Adds a box, its sides a thickness inside its outline, or filled when the thickness is its width or height
	/// (<c>^GB</c>).
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="widthDots">The width, in dots.</param>
	/// <param name="heightDots">The height, in dots.</param>
	/// <param name="thicknessDots">The sides' thickness, in dots.</param>
	/// <param name="color">Black, or white over what is drawn before it.</param>
	/// <param name="rounding">How round the corners are, 0 square to 8 most rounded.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel Box(int x, int y, int widthDots, int heightDots, int thicknessDots = 1, ZplColor color = ZplColor.Black, int rounding = 0)
	{
		ZplLabel.CheckRange(widthDots, 1, nameof(widthDots));
		ZplLabel.CheckRange(heightDots, 1, nameof(heightDots));
		ZplLabel.CheckRange(thicknessDots, 1, nameof(thicknessDots));
		ArgumentOutOfRangeException.ThrowIfNegative(rounding);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(rounding, 8);
		char colorCode = ZplLabel.ToCode(color);

		this.StartField(x, y);
		this.WriteAscii(ZplLabel.Invariant($"^GB{widthDots},{heightDots},{thicknessDots},{colorCode},{rounding}"));
		this.EndField();

		return this;
	}

	/// <summary>
	/// Adds a solid line: a filled box, wide and thin for a horizontal line, narrow and tall for a vertical one
	/// (<c>^GB</c>).
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="widthDots">The width, in dots: the length of a horizontal line.</param>
	/// <param name="heightDots">The height, in dots: the thickness of a horizontal line.</param>
	/// <param name="color">Black, or white over what is drawn before it.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a size is out of
	/// range.</exception>
	public ZplLabel Line(int x, int y, int widthDots, int heightDots, ZplColor color = ZplColor.Black)
	{
		return this.Box(x, y, widthDots, heightDots, Math.Min(widthDots, heightDots), color);
	}

	/// <summary>
	/// Adds a circle (<c>^GC</c>).
	/// </summary>
	/// <param name="x">The left of the circle, in dots.</param>
	/// <param name="y">The top of the circle, in dots.</param>
	/// <param name="diameterDots">The diameter, 3 to 4095 dots.</param>
	/// <param name="thicknessDots">The line's thickness, in dots.</param>
	/// <param name="color">Black, or white over what is drawn before it.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel Circle(int x, int y, int diameterDots, int thicknessDots = 1, ZplColor color = ZplColor.Black)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(diameterDots, 3);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(diameterDots, 4095);
		ZplLabel.CheckRange(thicknessDots, 1, nameof(thicknessDots));
		char colorCode = ZplLabel.ToCode(color);

		this.StartField(x, y);
		this.WriteAscii(ZplLabel.Invariant($"^GC{diameterDots},{thicknessDots},{colorCode}"));
		this.EndField();

		return this;
	}

	/// <summary>
	/// Adds an ellipse (<c>^GE</c>).
	/// </summary>
	/// <param name="x">The left of the ellipse, in dots.</param>
	/// <param name="y">The top of the ellipse, in dots.</param>
	/// <param name="widthDots">The width, 3 to 4095 dots.</param>
	/// <param name="heightDots">The height, 3 to 4095 dots.</param>
	/// <param name="thicknessDots">The line's thickness, in dots.</param>
	/// <param name="color">Black, or white over what is drawn before it.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel Ellipse(int x, int y, int widthDots, int heightDots, int thicknessDots = 1, ZplColor color = ZplColor.Black)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(widthDots, 3);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(widthDots, 4095);
		ArgumentOutOfRangeException.ThrowIfLessThan(heightDots, 3);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(heightDots, 4095);
		ZplLabel.CheckRange(thicknessDots, 1, nameof(thicknessDots));
		char colorCode = ZplLabel.ToCode(color);

		this.StartField(x, y);
		this.WriteAscii(ZplLabel.Invariant($"^GE{widthDots},{heightDots},{thicknessDots},{colorCode}"));
		this.EndField();

		return this;
	}

	/// <summary>
	/// Adds a Code 128 barcode, the printer choosing its subsets (<c>^BC</c>, automatic mode).
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="data">Printable ASCII: space to tilde.</param>
	/// <param name="heightDots">The bars' height, in dots.</param>
	/// <param name="options">The bar width, turn and text; <see langword="null"/> for
	/// <see cref="ZplBarcodeOptions.Default"/>.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> is empty or has another character.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel Code128(int x, int y, string data, int heightDots, ZplBarcodeOptions? options = null)
	{
		string checkedData = BarcodeData.Code128(data, nameof(data));

		return this.AddLinear(x, y, heightDots, options, (o, h, f, g) => $"^BC{o},{h},{f},{g},N,A", checkedData);
	}

	/// <summary>
	/// Adds a Code 39 barcode, without its optional check digit (<c>^B3</c>).
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="data">Digits, capital letters, space and <c>- . $ / + %</c>.</param>
	/// <param name="heightDots">The bars' height, in dots.</param>
	/// <param name="options">The bar width, ratio, turn and text; <see langword="null"/> for
	/// <see cref="ZplBarcodeOptions.Default"/>.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> is empty or has another character.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel Code39(int x, int y, string data, int heightDots, ZplBarcodeOptions? options = null)
	{
		string checkedData = BarcodeData.Code39(data, nameof(data));

		return this.AddLinear(x, y, heightDots, options, (o, h, f, g) => $"^B3{o},N,{h},{f},{g}", checkedData);
	}

	/// <summary>
	/// Adds an EAN-13 barcode (<c>^BE</c>). The printer adds the check digit.
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="data">12 digits, or 13 with a correct check digit.</param>
	/// <param name="heightDots">The bars' height, in dots.</param>
	/// <param name="options">The bar width, turn and text; <see langword="null"/> for
	/// <see cref="ZplBarcodeOptions.Default"/>.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> isn't 12 or 13 digits, or its check digit is
	/// wrong.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel Ean13(int x, int y, string data, int heightDots, ZplBarcodeOptions? options = null)
	{
		string checkedData = BarcodeData.Ean13(data, nameof(data));

		return this.AddLinear(x, y, heightDots, options, (o, h, f, g) => $"^BE{o},{h},{f},{g}", checkedData);
	}

	/// <summary>
	/// Adds an EAN-8 barcode (<c>^B8</c>). The printer adds the check digit.
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="data">7 digits, or 8 with a correct check digit.</param>
	/// <param name="heightDots">The bars' height, in dots.</param>
	/// <param name="options">The bar width, turn and text; <see langword="null"/> for
	/// <see cref="ZplBarcodeOptions.Default"/>.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> isn't 7 or 8 digits, or its check digit is
	/// wrong.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel Ean8(int x, int y, string data, int heightDots, ZplBarcodeOptions? options = null)
	{
		string checkedData = BarcodeData.Ean8(data, nameof(data));

		return this.AddLinear(x, y, heightDots, options, (o, h, f, g) => $"^B8{o},{h},{f},{g}", checkedData);
	}

	/// <summary>
	/// Adds a UPC-A barcode (<c>^BU</c>). The printer adds the check digit, and prints it.
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="data">11 digits, or 12 with a correct check digit.</param>
	/// <param name="heightDots">The bars' height, in dots.</param>
	/// <param name="options">The bar width, turn and text; <see langword="null"/> for
	/// <see cref="ZplBarcodeOptions.Default"/>.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> isn't 11 or 12 digits, or its check digit is
	/// wrong.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel UpcA(int x, int y, string data, int heightDots, ZplBarcodeOptions? options = null)
	{
		string checkedData = BarcodeData.UpcA(data, nameof(data));

		return this.AddLinear(x, y, heightDots, options, (o, h, f, g) => $"^BU{o},{h},{f},{g},Y", checkedData);
	}

	/// <summary>
	/// Adds an interleaved 2 of 5 barcode, as used on cartons (ITF), without a check digit of its own (<c>^B2</c>).
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="data">An even number of digits.</param>
	/// <param name="heightDots">The bars' height, in dots.</param>
	/// <param name="options">The bar width, ratio, turn and text; <see langword="null"/> for
	/// <see cref="ZplBarcodeOptions.Default"/>.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> is empty, has something other than digits, or an
	/// odd number of them.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel Interleaved2Of5(int x, int y, string data, int heightDots, ZplBarcodeOptions? options = null)
	{
		string checkedData = BarcodeData.Interleaved2Of5(data, nameof(data));

		return this.AddLinear(x, y, heightDots, options, (o, h, f, g) => $"^B2{o},{h},{f},{g},N", checkedData);
	}

	/// <summary>
	/// Adds a QR code, model 2, its data in the label's encoding (<c>^BQ</c>).
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="data">The data, such as a URL.</param>
	/// <param name="magnification">The size of each module, 1 to 10 dots.</param>
	/// <param name="errorCorrection">How much damage it survives.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> is empty, too long for a QR code at the error
	/// correction chosen, or has a character the encoding can't take.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel QrCode(int x, int y, string data, int magnification = 4, QrErrorCorrection errorCorrection = QrErrorCorrection.Medium)
	{
		ArgumentNullException.ThrowIfNull(data);
		ArgumentOutOfRangeException.ThrowIfLessThan(magnification, 1);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(magnification, 10);

		char level = errorCorrection switch
		{
			QrErrorCorrection.Low      => 'L',
			QrErrorCorrection.Medium   => 'M',
			QrErrorCorrection.Quartile => 'Q',
			QrErrorCorrection.High     => 'H',
			_                          => throw new ArgumentOutOfRangeException(nameof(errorCorrection), errorCorrection, null),
		};

		byte[] encoded = this.Encode(data, nameof(data));
		BarcodeData.CheckCapacity(encoded.Length, BarcodeData.QrCapacity[(int)errorCorrection], "QR", nameof(data));

		// The field data starts with the error correction and the input mode, automatic
		byte[] field = [.. Encoding.ASCII.GetBytes(ZplLabel.Invariant($"{level}A,")), .. encoded];

		this.StartField(x, y);
		this.WriteAscii(ZplLabel.Invariant($"^BQN,2,{magnification}"));
		this.WriteData(field);

		return this;
	}

	/// <summary>
	/// Adds a Data Matrix symbol, ECC 200 (<c>^BX</c>).
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="data">The data.</param>
	/// <param name="moduleDots">The size of each module, 1 to 100 dots.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> is empty, too long, or has a character the
	/// encoding can't take.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel DataMatrix(int x, int y, string data, int moduleDots = 6)
	{
		ArgumentNullException.ThrowIfNull(data);
		ArgumentOutOfRangeException.ThrowIfLessThan(moduleDots, 1);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(moduleDots, 100);

		byte[] encoded = this.Encode(data, nameof(data));
		BarcodeData.CheckCapacity(encoded.Length, BarcodeData.DataMatrixCapacity, "Data Matrix", nameof(data));

		this.StartField(x, y);
		this.WriteAscii(ZplLabel.Invariant($"^BXN,{moduleDots},200"));
		this.WriteData(encoded);

		return this;
	}

	/// <summary>
	/// Adds a PDF417 symbol, as on shipping labels and identity cards (<c>^B7</c>).
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="data">The data.</param>
	/// <param name="rowHeightDots">Each row's height, in dots.</param>
	/// <param name="securityLevel">The error correction level, 0 to 8.</param>
	/// <param name="columns">The data columns, 1 to 30, or <see langword="null"/> for the printer to choose.</param>
	/// <param name="moduleWidthDots">The narrowest bar's width, 1 to 10 dots.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> is empty, longer than the symbol holds at its
	/// security level and columns (1,101 bytes at level 2 with the printer choosing the columns, 496 at level 8), or
	/// has a character the encoding can't take.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	public ZplLabel Pdf417(int x, int y, string data, int rowHeightDots = 10, int securityLevel = 2, int? columns = null, int moduleWidthDots = 2)
	{
		ArgumentNullException.ThrowIfNull(data);
		ZplLabel.CheckRange(rowHeightDots, 1, nameof(rowHeightDots));
		ArgumentOutOfRangeException.ThrowIfNegative(securityLevel);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(securityLevel, 8);
		ArgumentOutOfRangeException.ThrowIfLessThan(moduleWidthDots, 1);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(moduleWidthDots, 10);

		if (columns is int count)
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(count, 1, nameof(columns));
			ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 30, nameof(columns));
		}

		byte[] encoded = this.Encode(data, nameof(data));
		BarcodeData.CheckCapacity(encoded.Length, BarcodeData.Pdf417Capacity(securityLevel, columns ?? 0), "PDF417", nameof(data));

		this.StartField(x, y);
		this.WriteAscii(ZplLabel.Invariant($"^BY{moduleWidthDots}"));

		this.WriteAscii(columns is int columnCount
			? ZplLabel.Invariant($"^B7N,{rowHeightDots},{securityLevel},{columnCount}")
			: ZplLabel.Invariant($"^B7N,{rowHeightDots},{securityLevel}"));

		this.WriteData(encoded);

		return this;
	}

	/// <summary>
	/// Adds an image, a dot for each pixel (<c>^GFA</c>), compressed as <see cref="ZplLabelSettings.ImageEncoding"/>
	/// says. One of more than 99,999 bytes, eight dots a byte, is more than the command takes, so it is added as
	/// several, each right under the last.
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="image">The image.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="image"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">One row of <paramref name="image"/> has more than 99,999 bytes.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label.</exception>
	public ZplLabel Image(int x, int y, MonochromeImage image)
	{
		ArgumentNullException.ThrowIfNull(image);

		int bytesPerRow = image.BytesPerRow;
		int mostRows = ZplLabel.MaxGraphicBytes / bytesPerRow;

		if (mostRows == 0)
		{
			throw new ArgumentException(ExceptionMessages.FormatZplImageTooWide(image.Width, ZplLabel.MaxGraphicBytes * 8), nameof(image));
		}

		for (int row = 0; row < image.Height; row += mostRows)
		{
			// What is past the label's end doesn't print, and a field can't start there
			if (row > 0 && y + row >= (this.LengthDots ?? ZplLabel.MaxDots))
			{
				break;
			}

			this.AddGraphic(x, y + row, image.Rows.Slice(row * bytesPerRow, Math.Min(mostRows, image.Height - row) * bytesPerRow), bytesPerRow);
		}

		return this;
	}

	/// <summary>
	/// Adds commands as they are, unchecked, for what the builder doesn't have, such as the printer's darkness
	/// (<c>~SD</c>) or a stored format. They are encoded as the label's text is, and go after what was added before
	/// them.
	/// </summary>
	/// <param name="commands">The commands.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="commands"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="commands"/> has a character the encoding can't
	/// take.</exception>
	public ZplLabel Raw(string commands)
	{
		ArgumentNullException.ThrowIfNull(commands);

		this.fields.Write(this.Encode(commands, nameof(commands)));
		this.fields.Write("\n"u8);

		return this;
	}

	/// <summary>
	/// Gives the label's commands, from <c>^XA</c> to <c>^XZ</c>.
	/// </summary>
	/// <param name="copies">How many to print (<c>^PQ</c>), 1 to 99,999,999.</param>
	/// <returns>The commands, as bytes in the label's encoding.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="copies"/> is out of range.</exception>
	public byte[] ToArray(int copies = 1)
	{
		using MemoryStream output = new MemoryStream();
		this.WriteTo(output, copies);

		return output.ToArray();
	}

	/// <summary>
	/// Writes the label's commands, from <c>^XA</c> to <c>^XZ</c>, to a stream.
	/// </summary>
	/// <param name="output">Where to write them.</param>
	/// <param name="copies">How many to print (<c>^PQ</c>), 1 to 99,999,999.</param>
	/// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="copies"/> is out of range.</exception>
	public void WriteTo(Stream output, int copies = 1)
	{
		ArgumentNullException.ThrowIfNull(output);
		ArgumentOutOfRangeException.ThrowIfLessThan(copies, 1);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(copies, ZplLabel.MaxCopies);

		StringBuilder start = new StringBuilder("^XA\n");

		start.Append(this.Settings.Encoding switch
		{
			ZplEncoding.Cp850       => "^CI13\n",
			ZplEncoding.Windows1252 => "^CI27\n",
			_                       => "^CI28\n",
		});

		if (this.WidthDots is int width)
		{
			start.Append(ZplLabel.Invariant($"^PW{width}\n"));
		}

		if (this.LengthDots is int length)
		{
			start.Append(ZplLabel.Invariant($"^LL{length}\n"));
		}

		if (this.Settings.HomeX != 0 || this.Settings.HomeY != 0)
		{
			start.Append(ZplLabel.Invariant($"^LH{this.Settings.HomeX},{this.Settings.HomeY}\n"));
		}

		output.Write(Encoding.ASCII.GetBytes(start.ToString()));
		output.Write(this.fields.WrittenSpan);

		string end = copies > 1 ? ZplLabel.Invariant($"^PQ{copies}\n^XZ\n") : "^XZ\n";
		output.Write(Encoding.ASCII.GetBytes(end));
	}

	/// <summary>
	/// Gives the label to print: raw data, which the printer reads as ZPL. Seekable, so a busy printer can be sent it
	/// again.
	/// </summary>
	/// <param name="copies">How many to print (<c>^PQ</c>), 1 to 99,999,999.</param>
	/// <returns>The content.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="copies"/> is out of range.</exception>
	public PrintContent ToPrintContent(int copies = 1)
	{
		return PrintContent.FromRaw(new MemoryStream(this.ToArray(copies), writable: false));
	}

	/// <summary>
	/// Gets the letter ZPL gives a turn.
	/// </summary>
	/// <param name="rotation">The turn.</param>
	/// <returns><c>N</c>, <c>R</c>, <c>I</c> or <c>B</c>.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The turn isn't defined.</exception>
	internal static char ToCode(ZplRotation rotation)
	{
		return rotation switch
		{
			ZplRotation.Normal     => 'N',
			ZplRotation.Rotated90  => 'R',
			ZplRotation.Inverted   => 'I',
			ZplRotation.Rotated270 => 'B',
			_                      => throw new ArgumentOutOfRangeException(nameof(rotation), rotation, null),
		};
	}

	/// <summary>
	/// Converts millimetres to dots at a resolution.
	/// </summary>
	/// <param name="millimeters">The length.</param>
	/// <param name="dpi">The resolution.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <returns>The dots, rounded.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The length is negative, not a number, or too long.</exception>
	internal static int ToDots(double millimeters, int dpi, string paramName)
	{
		double dots = Units.MillimetresToDots(millimeters, dpi);

		if (!double.IsFinite(millimeters) || millimeters < 0 || dots > int.MaxValue)
		{
			throw new ArgumentOutOfRangeException(paramName, millimeters, null);
		}

		return (int)Math.Round(dots, MidpointRounding.AwayFromZero);
	}

	/// <summary>
	/// Works out a CRC-16 as Z64 checks its data: CCITT's polynomial, 0x1021, from 0, not reflected (XMODEM).
	/// </summary>
	/// <param name="data">The data.</param>
	/// <returns>The CRC.</returns>
	internal static ushort Crc16(ReadOnlySpan<byte> data)
	{
		int crc = 0;

		foreach (byte value in data)
		{
			crc ^= value << 8;

			for (int bit = 0; bit < 8; bit++)
			{
				crc = (crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1;
			}
		}

		return (ushort)crc;
	}

	/// <summary>
	/// Writes packed rows as Z64: zlib-compressed, in Base64, then the CRC of that Base64 in four hexadecimal digits.
	/// </summary>
	/// <param name="rows">The rows.</param>
	/// <returns>The data, from <c>:Z64:</c>.</returns>
	internal static string ToZ64(ReadOnlySpan<byte> rows)
	{
		using MemoryStream compressed = new MemoryStream();

		using (ZLibStream deflater = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
		{
			deflater.Write(rows);
		}

		string base64 = Convert.ToBase64String(compressed.GetBuffer(), 0, (int)compressed.Length);
		ushort crc = ZplLabel.Crc16(Encoding.ASCII.GetBytes(base64));

		return ZplLabel.Invariant($":Z64:{base64}:{crc:X4}");
	}

	/// <summary>
	/// Formats invariantly.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The text formatted with the invariant culture.</returns>
	private static string Invariant(FormattableString text)
	{
		return text.ToString(CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// Gets the letter ZPL gives a colour.
	/// </summary>
	/// <param name="color">The colour.</param>
	/// <returns><c>B</c> or <c>W</c>.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The colour isn't defined.</exception>
	private static char ToCode(ZplColor color)
	{
		return color switch
		{
			ZplColor.Black => 'B',
			ZplColor.White => 'W',
			_              => throw new ArgumentOutOfRangeException(nameof(color), color, null),
		};
	}

	/// <summary>
	/// Checks a number is between a least value and the most ZPL takes.
	/// </summary>
	/// <param name="value">The number.</param>
	/// <param name="least">The least.</param>
	/// <param name="paramName">The argument's name.</param>
	/// <exception cref="ArgumentOutOfRangeException">It isn't.</exception>
	private static void CheckRange(int value, int least, string paramName)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(value, least, paramName);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(value, ZplLabel.MaxDots, paramName);
	}

	/// <summary>
	/// Makes the text encoding, which throws on a character it can't take rather than printing something else.
	/// </summary>
	/// <param name="encoding">The label's encoding.</param>
	/// <returns>The encoding.</returns>
	private static Encoding CreateEncoding(ZplEncoding encoding)
	{
		return encoding switch
		{
			ZplEncoding.Cp850       => CodePages.Get(850, unknownCharacter: null),
			ZplEncoding.Windows1252 => CodePages.Get(1252, unknownCharacter: null),
			_                       => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
		};
	}

	/// <summary>
	/// Works out a side of the label in dots, from dots or millimetres.
	/// </summary>
	/// <param name="dots">The side in dots, or <see langword="null"/>.</param>
	/// <param name="millimeters">The side in millimetres, or <see langword="null"/>.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <returns>The side in dots, or <see langword="null"/> for neither.</returns>
	/// <exception cref="ArgumentException">Both are given.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The side is out of range.</exception>
	private int? ResolveSide(int? dots, double? millimeters, string paramName)
	{
		if (dots is not null && millimeters is not null)
		{
			throw new ArgumentException(ExceptionMessages.ZplSizeGivenTwice, paramName);
		}

		int? side = millimeters is double length ? ZplLabel.ToDots(length, this.Settings.Dpi, paramName) : dots;

		if (side is int value)
		{
			ZplLabel.CheckRange(value, 1, paramName);
		}

		return side;
	}

	/// <summary>
	/// Encodes text in the label's encoding.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <returns>The bytes.</returns>
	/// <exception cref="ArgumentException">The text has a character the encoding can't take.</exception>
	private byte[] Encode(string text, string paramName)
	{
		try
		{
			return this.encoding.GetBytes(text);
		}
		catch (EncoderFallbackException exception)
		{
			throw new ArgumentException(ExceptionMessages.FormatTextCharacterNotEncodable(CodePages.Describe(exception.CharUnknown), this.Settings.Encoding), paramName, exception);
		}
	}

	/// <summary>
	/// Starts a field at a position (<c>^FO</c>), checking it is on the label.
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <exception cref="ArgumentOutOfRangeException">It is off the label.</exception>
	private void StartField(int x, int y)
	{
		ZplLabel.CheckRange(x, 0, nameof(x));
		ZplLabel.CheckRange(y, 0, nameof(y));

		if (this.WidthDots is int width && x >= width)
		{
			throw new ArgumentOutOfRangeException(nameof(x), x, ExceptionMessages.FormatFieldOffLabel(x, y, width, this.LengthDots?.ToString(CultureInfo.InvariantCulture) ?? "?"));
		}

		if (this.LengthDots is int length && y >= length)
		{
			throw new ArgumentOutOfRangeException(nameof(y), y, ExceptionMessages.FormatFieldOffLabel(x, y, this.WidthDots?.ToString(CultureInfo.InvariantCulture) ?? "?", length));
		}

		this.WriteAscii(ZplLabel.Invariant($"^FO{x},{y}"));
	}

	/// <summary>
	/// Adds a graphic's field, of no more bytes than <c>^GF</c> takes.
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="rows">Its packed rows.</param>
	/// <param name="bytesPerRow">The bytes in each.</param>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label.</exception>
	private void AddGraphic(int x, int y, ReadOnlySpan<byte> rows, int bytesPerRow)
	{
		string data = this.Settings.ImageEncoding == ZplImageEncoding.Hex
			? Convert.ToHexString(rows)
			: ZplLabel.ToZ64(rows);

		this.StartField(x, y);
		this.WriteAscii(ZplLabel.Invariant($"^GFA,{rows.Length},{rows.Length},{bytesPerRow},"));
		this.WriteAscii(data);
		this.EndField();
	}

	/// <summary>
	/// Adds a linear barcode's field: the bar width, the barcode command and its data.
	/// </summary>
	/// <param name="x">The left, in dots.</param>
	/// <param name="y">The top, in dots.</param>
	/// <param name="heightDots">The bars' height, in dots.</param>
	/// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
	/// <param name="command">Makes the barcode command from the orientation, height, and whether and where the text
	/// goes.</param>
	/// <param name="data">The checked data.</param>
	/// <returns>The label.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The position is off the label, or a number is out of
	/// range.</exception>
	private ZplLabel AddLinear(int x, int y, int heightDots, ZplBarcodeOptions? options, Func<char, int, char, char, FormattableString> command, string data)
	{
		options ??= ZplBarcodeOptions.Default;

		ZplLabel.CheckRange(heightDots, 1, nameof(heightDots));
		ArgumentOutOfRangeException.ThrowIfLessThan(options.ModuleWidthDots, 1, nameof(options));
		ArgumentOutOfRangeException.ThrowIfGreaterThan(options.ModuleWidthDots, 10, nameof(options));

		if (!(options.WideToNarrowRatio is >= 2.0 and <= 3.0))
		{
			throw new ArgumentOutOfRangeException(nameof(options), options.WideToNarrowRatio, null);
		}

		char orientation = ZplLabel.ToCode(options.Rotation);
		char printText = options.PrintText ? 'Y' : 'N';
		char textAbove = options.TextAbove ? 'Y' : 'N';

		this.StartField(x, y);
		this.WriteAscii(ZplLabel.Invariant($"^BY{options.ModuleWidthDots},{options.WideToNarrowRatio:0.0}"));
		this.WriteAscii(ZplLabel.Invariant(command(orientation, heightDots, printText, textAbove)));
		this.WriteData(Encoding.ASCII.GetBytes(data));

		return this;
	}

	/// <summary>
	/// Writes ASCII commands.
	/// </summary>
	/// <param name="commands">The commands.</param>
	private void WriteAscii(string commands)
	{
		this.fields.Write(Encoding.ASCII.GetBytes(commands));
	}

	/// <summary>
	/// Writes a field's data and ends the field. Bytes ZPL would read as commands, <c>^</c> and <c>~</c>, and control
	/// characters, are written as hexadecimal escapes after <c>_</c>, with <c>^FH</c> before the data to turn them
	/// on, and <c>_</c> itself so too.
	/// </summary>
	/// <param name="data">The encoded data.</param>
	private void WriteData(ReadOnlySpan<byte> data)
	{
		bool needsEscapes = false;

		foreach (byte value in data)
		{
			needsEscapes |= ZplLabel.NeedsEscape(value);
		}

		this.WriteAscii(needsEscapes ? "^FH_^FD" : "^FD");

		foreach (byte value in data)
		{
			if (needsEscapes && ZplLabel.NeedsEscape(value))
			{
				this.WriteAscii(ZplLabel.Invariant($"_{value:X2}"));
			}
			else
			{
				this.fields.Write([value]);
			}
		}

		this.EndField();
	}

	/// <summary>
	/// Tells whether a byte of field data must be escaped.
	/// </summary>
	/// <param name="value">The byte.</param>
	/// <returns>Whether it must.</returns>
	private static bool NeedsEscape(byte value)
	{
		return value is (byte)'^' or (byte)'~' or (byte)'_' or < 0x20 or 0x7F;
	}

	/// <summary>
	/// Ends a field (<c>^FS</c>), on a line of its own in the output so it reads easily.
	/// </summary>
	private void EndField()
	{
		this.WriteAscii("^FS\n");
	}
}
