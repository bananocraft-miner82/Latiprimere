using System.Buffers;
using System.Text;
using Latiprimere.Documents.Commands.Resources;

namespace Latiprimere.Documents.Commands;

/// <summary>
/// Builds a receipt in ESC/POS, the command set of Epson's receipt printers and of most others': styled text in the
/// printer's fonts, columns, barcodes and QR codes in the printer's own commands, images, feeding, cutting and the
/// cash drawer (ADR 0072).
/// </summary>
/// <remarks>
/// <para>
/// A receipt flows down the paper: each method adds to it and returns the receipt, so calls can be chained, and
/// <see cref="ToPrintContent"/> gives it to print. It starts by resetting the printer (<c>ESC @</c>) and choosing the
/// code page (<c>ESC t</c>).
/// </para>
/// <para>
/// Text is encoded in the code page chosen, and a character it lacks is refused, unless
/// <see cref="EscPosSettings.UnknownCharacter"/> is set. Control characters are refused too, so text can't send
/// commands. Barcode data is checked as it is added. The commands are those of Epson's ESC/POS reference; printers of
/// other makes may lack some, or number their code pages differently.
/// </para>
/// </remarks>
public sealed class EscPosReceipt
{
	private const byte Esc = 0x1B; // ESC
	private const byte Gs = 0x1D;  // GS
	private const byte Lf = 0x0A;  // LF, print and feed a line

	/// <summary>The most rows sent in one <c>GS v 0</c>, as some printers take no more at once.</summary>
	private const int MaxImageBandRows = 255;

	private readonly ArrayBufferWriter<byte> commands = new ArrayBufferWriter<byte>(); // Every command, in order
	private readonly Encoding encoding;                          // The code page, throwing or replacing as set
	private EscPosFont font = EscPosFont.A;                      // The font in use, for laying out columns
	private int widthMultiplier = 1;                             // The character width in use, for laying out columns

	/// <summary>
	/// Initialises a new instance of the <see cref="EscPosReceipt"/> class, which starts by resetting the printer and
	/// choosing the code page.
	/// </summary>
	/// <param name="settings">The paper, the characters across it and the code page; <see langword="null"/> for
	/// <see cref="EscPosSettings.Default"/>.</param>
	/// <exception cref="ArgumentOutOfRangeException">A setting is out of range.</exception>
	/// <exception cref="ArgumentException">The replacement character isn't in the code page.</exception>
	public EscPosReceipt(EscPosSettings? settings = null)
	{
		settings ??= EscPosSettings.Default;

		ArgumentOutOfRangeException.ThrowIfLessThan(settings.PaperWidthDots, 8, nameof(settings));
		ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.PaperWidthDots, 65535, nameof(settings));
		ArgumentOutOfRangeException.ThrowIfLessThan(settings.CharactersPerLine, 1, nameof(settings));
		ArgumentOutOfRangeException.ThrowIfLessThan(settings.CharactersPerLineFontB, 1, nameof(settings));
		ArgumentOutOfRangeException.ThrowIfLessThan(settings.Dpi, 100, nameof(settings));
		ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.Dpi, 1200, nameof(settings));

		byte table = EscPosReceipt.ToTable(settings.CodePage);

		if (settings.UnknownCharacter is char unknown && !EscPosReceipt.CanEncode(unknown, settings.CodePage))
		{
			throw new ArgumentException(ExceptionMessages.FormatTextCharacterNotEncodable(CodePages.Describe(unknown), settings.CodePage), nameof(settings));
		}

		this.Settings = settings;
		this.encoding = CodePages.Get((int)settings.CodePage, settings.UnknownCharacter);

		this.Write(EscPosReceipt.Esc, (byte)'@');
		this.Write(EscPosReceipt.Esc, (byte)'t', table);
	}

	/// <summary>
	/// Gets the settings the receipt was made with.
	/// </summary>
	public EscPosSettings Settings { get; }

	/// <summary>
	/// Gets the characters that fit across the paper in the font and width in use, which <see cref="Columns(string, string)"/>
	/// lays out by.
	/// </summary>
	public int CharactersPerLine
	{
		get
		{
			int characters = this.font == EscPosFont.B ? this.Settings.CharactersPerLineFontB : this.Settings.CharactersPerLine;

			return Math.Max(1, characters / this.widthMultiplier);
		}
	}

	/// <summary>
	/// Converts millimetres to dots at the receipt's resolution, rounded to the nearest dot.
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
	/// Adds text, without ending the line. Line feeds in it end lines.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The text has a control character other than a line feed, or a character
	/// the code page lacks.</exception>
	public EscPosReceipt Text(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		string normalised = text.Replace("\r\n", "\n", StringComparison.Ordinal);

		foreach (char character in normalised)
		{
			if (char.IsControl(character) && character != '\n')
			{
				throw new ArgumentException(ExceptionMessages.FormatTextControlCharacter(CodePages.Describe(character)), nameof(text));
			}
		}

		this.commands.Write(this.Encode(normalised, nameof(text)));

		return this;
	}

	/// <summary>
	/// Adds text and ends the line, or, with no text, feeds an empty line.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The text has a control character other than a line feed, or a character
	/// the code page lacks.</exception>
	public EscPosReceipt Line(string text = "")
	{
		this.Text(text);
		this.Write(EscPosReceipt.Lf);

		return this;
	}

	/// <summary>
	/// Turns bold on or off (<c>ESC E</c>).
	/// </summary>
	/// <param name="on">Whether bold is on.</param>
	/// <returns>The receipt.</returns>
	public EscPosReceipt Bold(bool on = true)
	{
		this.Write(EscPosReceipt.Esc, (byte)'E', on ? (byte)1 : (byte)0);

		return this;
	}

	/// <summary>
	/// Turns underlining on, one dot thick, or off (<c>ESC -</c>).
	/// </summary>
	/// <param name="on">Whether underlining is on.</param>
	/// <returns>The receipt.</returns>
	public EscPosReceipt Underline(bool on = true)
	{
		this.Write(EscPosReceipt.Esc, (byte)'-', on ? (byte)1 : (byte)0);

		return this;
	}

	/// <summary>
	/// Turns white on black printing on or off (<c>GS B</c>).
	/// </summary>
	/// <param name="on">Whether it is on.</param>
	/// <returns>The receipt.</returns>
	public EscPosReceipt Inverse(bool on = true)
	{
		this.Write(EscPosReceipt.Gs, (byte)'B', on ? (byte)1 : (byte)0);

		return this;
	}

	/// <summary>
	/// Sets the characters' size, as multiples of the font's (<c>GS !</c>). Wider characters fit fewer to a line.
	/// </summary>
	/// <param name="width">The width multiple, 1 to 8.</param>
	/// <param name="height">The height multiple, 1 to 8.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentOutOfRangeException">A multiple is out of range.</exception>
	public EscPosReceipt Size(int width, int height)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(width, 8);
		ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(height, 8);

		this.Write(EscPosReceipt.Gs, (byte)'!', (byte)(((width - 1) << 4) | (height - 1)));
		this.widthMultiplier = width;

		return this;
	}

	/// <summary>
	/// Chooses the printer's font (<c>ESC M</c>).
	/// </summary>
	/// <param name="font">The font.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="font"/> isn't defined.</exception>
	public EscPosReceipt Font(EscPosFont font)
	{
		if (!Enum.IsDefined(font))
		{
			throw new ArgumentOutOfRangeException(nameof(font), font, null);
		}

		this.Write(EscPosReceipt.Esc, (byte)'M', (byte)font);
		this.font = font;

		return this;
	}

	/// <summary>
	/// Sets where lines, barcodes and images go across the paper (<c>ESC a</c>), from the next line on.
	/// </summary>
	/// <param name="alignment">Where.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="alignment"/> isn't defined.</exception>
	public EscPosReceipt Align(EscPosAlignment alignment)
	{
		if (!Enum.IsDefined(alignment))
		{
			throw new ArgumentOutOfRangeException(nameof(alignment), alignment, null);
		}

		this.Write(EscPosReceipt.Esc, (byte)'a', (byte)alignment);

		return this;
	}

	/// <summary>
	/// Puts the text style back to normal: font A, normal size, and bold, underlining and white on black off
	/// (<c>ESC !</c>, <c>GS !</c>, <c>GS B</c>). The alignment stays.
	/// </summary>
	/// <returns>The receipt.</returns>
	public EscPosReceipt Normal()
	{
		this.Write(EscPosReceipt.Esc, (byte)'!', 0);
		this.Write(EscPosReceipt.Gs, (byte)'!', 0);
		this.Write(EscPosReceipt.Gs, (byte)'B', 0);
		this.font = EscPosFont.A;
		this.widthMultiplier = 1;

		return this;
	}

	/// <summary>
	/// Adds a line with text on the left and on the right, such as an item and its price, padded to the line's
	/// width in the font and size in use. Left text that doesn't fit is cut short. A line break in either text is
	/// refused, as it would push what follows onto a line of its own, out of line with the columns.
	/// </summary>
	/// <param name="left">The text on the left.</param>
	/// <param name="right">The text on the right.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException">A text is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The right text fills the line, or a text has a control character, a line
	/// break among them, or one the code page lacks.</exception>
	public EscPosReceipt Columns(string left, string right)
	{
		ArgumentNullException.ThrowIfNull(left);
		ArgumentNullException.ThrowIfNull(right);
		EscPosReceipt.RefuseControlCharacters(left, nameof(left));
		EscPosReceipt.RefuseControlCharacters(right, nameof(right));

		int width = this.CharactersPerLine;

		if (right.Length >= width)
		{
			throw new ArgumentException(ExceptionMessages.FormatColumnsTooWide(right.Length + 1, width), nameof(right));
		}

		int leftWidth = width - right.Length - 1;
		string fitted = left.Length > leftWidth ? left[..leftWidth] : left;

		return this.Line(fitted + new string(' ', width - fitted.Length - right.Length) + right);
	}

	/// <summary>
	/// Adds a line of columns, each text padded or cut short to its column's width and lined up in it. A line break
	/// in a text is refused, as it would push what follows onto a line of its own, out of line with the columns.
	/// </summary>
	/// <param name="columns">The columns, left to right; their widths together no more than the line's.</param>
	/// <param name="values">A text for each column.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="columns"/>, a column or a text is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The counts differ, the columns are wider than the line, or a text has a
	/// control character, a line break among them, or one the code page lacks.</exception>
	/// <exception cref="ArgumentOutOfRangeException">A column is narrower than a character.</exception>
	public EscPosReceipt Columns(IReadOnlyList<EscPosColumn> columns, params ReadOnlySpan<string> values)
	{
		ArgumentNullException.ThrowIfNull(columns);

		if (columns.Count != values.Length)
		{
			throw new ArgumentException(ExceptionMessages.FormatColumnsCount(columns.Count, values.Length), nameof(values));
		}

		int total = 0;
		StringBuilder line = new StringBuilder();

		for (int index = 0; index < columns.Count; index++)
		{
			EscPosColumn column = columns[index] ?? throw new ArgumentNullException(nameof(columns));
			string value = values[index] ?? throw new ArgumentNullException(nameof(values));
			EscPosReceipt.RefuseControlCharacters(value, nameof(values));

			ArgumentOutOfRangeException.ThrowIfLessThan(column.Width, 1, nameof(columns));
			total += column.Width;

			string fitted = value.Length > column.Width ? value[..column.Width] : value;
			int padding = column.Width - fitted.Length;

			line.Append(column.Alignment switch
			{
				EscPosAlignment.Right  => new string(' ', padding) + fitted,
				EscPosAlignment.Center => new string(' ', padding / 2) + fitted + new string(' ', padding - (padding / 2)),
				_                      => fitted + new string(' ', padding),
			});
		}

		if (total > this.CharactersPerLine)
		{
			throw new ArgumentException(ExceptionMessages.FormatColumnsTooWide(total, this.CharactersPerLine), nameof(columns));
		}

		return this.Line(line.ToString().TrimEnd());
	}

	/// <summary>
	/// Refuses a column's text with a control character, line breaks included, which <see cref="Text"/> would let
	/// through.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="parameterName">The parameter it came from.</param>
	/// <exception cref="ArgumentException">The text has a control character.</exception>
	private static void RefuseControlCharacters(string text, string parameterName)
	{
		foreach (char character in text)
		{
			if (char.IsControl(character))
			{
				throw new ArgumentException(ExceptionMessages.FormatTextControlCharacter(CodePages.Describe(character)), parameterName);
			}
		}
	}

	/// <summary>
	/// Feeds the paper a number of lines (<c>ESC d</c>), printing what is waiting first.
	/// </summary>
	/// <param name="lines">The lines, 0 to 255.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="lines"/> is out of range.</exception>
	public EscPosReceipt Feed(int lines = 1)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(lines);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(lines, 255);

		this.Write(EscPosReceipt.Esc, (byte)'d', (byte)lines);

		return this;
	}

	/// <summary>
	/// Feeds the paper to the cutter and cuts it (<c>GS V</c>), on printers that have one.
	/// </summary>
	/// <param name="partial">Whether to leave a point uncut, so the receipt hangs until torn off.</param>
	/// <returns>The receipt.</returns>
	public EscPosReceipt Cut(bool partial = false)
	{
		this.Write(EscPosReceipt.Gs, (byte)'V', partial ? (byte)66 : (byte)65, 0);

		return this;
	}

	/// <summary>
	/// Opens the cash drawer connected to the printer (<c>ESC p</c>), with a 50 ms pulse.
	/// </summary>
	/// <param name="pin">The connector pin the drawer is on.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="pin"/> isn't defined.</exception>
	public EscPosReceipt OpenCashDrawer(EscPosDrawerPin pin = EscPosDrawerPin.Pin2)
	{
		if (!Enum.IsDefined(pin))
		{
			throw new ArgumentOutOfRangeException(nameof(pin), pin, null);
		}

		this.Write(EscPosReceipt.Esc, (byte)'p', (byte)pin, 25, 250);

		return this;
	}

	/// <summary>
	/// Adds a Code 128 barcode, in code set B (<c>GS k</c>).
	/// </summary>
	/// <param name="data">Printable ASCII, space to tilde, at most 253 characters.</param>
	/// <param name="options">The height, bar width and text; <see langword="null"/> for
	/// <see cref="EscPosBarcodeOptions.Default"/>.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> is empty, too long or has another
	/// character.</exception>
	/// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
	public EscPosReceipt Code128(string data, EscPosBarcodeOptions? options = null)
	{
		string checkedData = BarcodeData.Code128(data, nameof(data));

		// Code set B, chosen with {B; a brace in the data is written twice
		string encoded = "{B" + checkedData.Replace("{", "{{", StringComparison.Ordinal);

		return this.AddLinear(73, encoded, options, nameof(data));
	}

	/// <summary>
	/// Adds a Code 39 barcode (<c>GS k</c>).
	/// </summary>
	/// <param name="data">Digits, capital letters, space and <c>- . $ / + %</c>.</param>
	/// <param name="options">The height, bar width and text; <see langword="null"/> for
	/// <see cref="EscPosBarcodeOptions.Default"/>.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> is empty, too long or has another
	/// character.</exception>
	/// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
	public EscPosReceipt Code39(string data, EscPosBarcodeOptions? options = null)
	{
		return this.AddLinear(69, BarcodeData.Code39(data, nameof(data)), options, nameof(data));
	}

	/// <summary>
	/// Adds an EAN-13 barcode (<c>GS k</c>). The printer adds the check digit.
	/// </summary>
	/// <param name="data">12 digits, or 13 with a correct check digit.</param>
	/// <param name="options">The height, bar width and text; <see langword="null"/> for
	/// <see cref="EscPosBarcodeOptions.Default"/>.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> isn't 12 or 13 digits, or its check digit is
	/// wrong.</exception>
	/// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
	public EscPosReceipt Ean13(string data, EscPosBarcodeOptions? options = null)
	{
		return this.AddLinear(67, BarcodeData.Ean13(data, nameof(data)), options, nameof(data));
	}

	/// <summary>
	/// Adds an EAN-8 barcode (<c>GS k</c>). The printer adds the check digit.
	/// </summary>
	/// <param name="data">7 digits, or 8 with a correct check digit.</param>
	/// <param name="options">The height, bar width and text; <see langword="null"/> for
	/// <see cref="EscPosBarcodeOptions.Default"/>.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> isn't 7 or 8 digits, or its check digit is
	/// wrong.</exception>
	/// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
	public EscPosReceipt Ean8(string data, EscPosBarcodeOptions? options = null)
	{
		return this.AddLinear(68, BarcodeData.Ean8(data, nameof(data)), options, nameof(data));
	}

	/// <summary>
	/// Adds a UPC-A barcode (<c>GS k</c>). The printer adds the check digit.
	/// </summary>
	/// <param name="data">11 digits, or 12 with a correct check digit.</param>
	/// <param name="options">The height, bar width and text; <see langword="null"/> for
	/// <see cref="EscPosBarcodeOptions.Default"/>.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> isn't 11 or 12 digits, or its check digit is
	/// wrong.</exception>
	/// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
	public EscPosReceipt UpcA(string data, EscPosBarcodeOptions? options = null)
	{
		return this.AddLinear(65, BarcodeData.UpcA(data, nameof(data)), options, nameof(data));
	}

	/// <summary>
	/// Adds an interleaved 2 of 5 barcode (ITF, <c>GS k</c>).
	/// </summary>
	/// <param name="data">An even number of digits.</param>
	/// <param name="options">The height, bar width and text; <see langword="null"/> for
	/// <see cref="EscPosBarcodeOptions.Default"/>.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> is empty, too long, has something other than
	/// digits, or an odd number of them.</exception>
	/// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
	public EscPosReceipt Interleaved2Of5(string data, EscPosBarcodeOptions? options = null)
	{
		return this.AddLinear(70, BarcodeData.Interleaved2Of5(data, nameof(data)), options, nameof(data));
	}

	/// <summary>
	/// Adds a QR code, model 2, its data in UTF-8 (<c>GS ( k</c>).
	/// </summary>
	/// <param name="data">The data, such as a URL.</param>
	/// <param name="moduleSize">The size of each module, 1 to 16 dots.</param>
	/// <param name="errorCorrection">How much damage it survives.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> is empty, or too long for a QR code at the error
	/// correction chosen.</exception>
	/// <exception cref="ArgumentOutOfRangeException">A number is out of range.</exception>
	public EscPosReceipt QrCode(string data, int moduleSize = 6, QrErrorCorrection errorCorrection = QrErrorCorrection.Medium)
	{
		ArgumentNullException.ThrowIfNull(data);
		ArgumentOutOfRangeException.ThrowIfLessThan(moduleSize, 1);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(moduleSize, 16);

		if (!Enum.IsDefined(errorCorrection))
		{
			throw new ArgumentOutOfRangeException(nameof(errorCorrection), errorCorrection, null);
		}

		byte[] bytes = BarcodeData.TwoDimensional(data, BarcodeData.QrCapacity[(int)errorCorrection], "QR", nameof(data));

		this.Write2D(0x31, 0x41, 0x32, 0x00);                         // Model 2
		this.Write2D(0x31, 0x43, (byte)moduleSize);                   // Module size
		this.Write2D(0x31, 0x45, (byte)(0x30 + (int)errorCorrection)); // Error correction, L, M, Q or H
		this.Store2D(0x31, bytes);
		this.Write2D(0x31, 0x51, 0x30);                               // Print

		return this;
	}

	/// <summary>
	/// Adds a PDF417 symbol, its data in UTF-8 (<c>GS ( k</c>).
	/// </summary>
	/// <param name="data">The data.</param>
	/// <param name="moduleWidth">The narrowest bar's width, 2 to 8 dots.</param>
	/// <param name="rowHeight">Each row's height, as a multiple of the module width, 2 to 8.</param>
	/// <param name="errorCorrectionLevel">The error correction level, 0 to 8.</param>
	/// <param name="columns">The data columns, 1 to 30, or 0 for the printer to choose.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="data"/> is empty, or longer than the symbol holds at its
	/// error correction level and columns: 1,106 bytes at level 1 with the printer choosing the columns, 496 at
	/// level 8.</exception>
	/// <exception cref="ArgumentOutOfRangeException">A number is out of range.</exception>
	public EscPosReceipt Pdf417(string data, int moduleWidth = 3, int rowHeight = 3, int errorCorrectionLevel = 1, int columns = 0)
	{
		ArgumentNullException.ThrowIfNull(data);
		ArgumentOutOfRangeException.ThrowIfLessThan(moduleWidth, 2);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(moduleWidth, 8);
		ArgumentOutOfRangeException.ThrowIfLessThan(rowHeight, 2);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(rowHeight, 8);
		ArgumentOutOfRangeException.ThrowIfNegative(errorCorrectionLevel);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(errorCorrectionLevel, 8);
		ArgumentOutOfRangeException.ThrowIfNegative(columns);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(columns, 30);

		byte[] bytes = BarcodeData.TwoDimensional(data, BarcodeData.Pdf417Capacity(errorCorrectionLevel, columns), "PDF417", nameof(data));

		this.Write2D(0x30, 0x41, (byte)columns);                           // Columns
		this.Write2D(0x30, 0x42, 0x00);                                     // Rows: as many as needed
		this.Write2D(0x30, 0x43, (byte)moduleWidth);                        // Module width
		this.Write2D(0x30, 0x44, (byte)rowHeight);                          // Row height
		this.Write2D(0x30, 0x45, 0x30, (byte)(0x30 + errorCorrectionLevel)); // Error correction by level
		this.Store2D(0x30, bytes);
		this.Write2D(0x30, 0x51, 0x30);                                     // Print

		return this;
	}

	/// <summary>
	/// Adds an image, a dot for each pixel, placed as the alignment says (<c>GS v 0</c>), sent in bands as some
	/// printers limit the rows they take at once.
	/// </summary>
	/// <param name="image">The image, no wider than <see cref="EscPosSettings.PaperWidthDots"/>.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="image"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The image is wider than the paper.</exception>
	public EscPosReceipt Image(MonochromeImage image)
	{
		ArgumentNullException.ThrowIfNull(image);

		if (image.Width > this.Settings.PaperWidthDots)
		{
			throw new ArgumentException(ExceptionMessages.FormatImageWiderThanPaper(image.Width, this.Settings.PaperWidthDots), nameof(image));
		}

		int bytesPerRow = image.BytesPerRow;

		for (int top = 0; top < image.Height; top += EscPosReceipt.MaxImageBandRows)
		{
			int rows = Math.Min(EscPosReceipt.MaxImageBandRows, image.Height - top);

			this.Write(EscPosReceipt.Gs, (byte)'v', (byte)'0', 0);
			this.Write((byte)(bytesPerRow & 0xFF), (byte)(bytesPerRow >> 8), (byte)(rows & 0xFF), (byte)(rows >> 8));
			this.commands.Write(image.Rows.Slice(top * bytesPerRow, rows * bytesPerRow));
		}

		return this;
	}

	/// <summary>
	/// Adds bytes as they are, unchecked, for commands the builder doesn't have, such as a maker's own.
	/// </summary>
	/// <param name="commands">The bytes.</param>
	/// <returns>The receipt.</returns>
	public EscPosReceipt Raw(ReadOnlySpan<byte> commands)
	{
		this.commands.Write(commands);

		return this;
	}

	/// <summary>
	/// Gives the receipt's commands.
	/// </summary>
	/// <returns>The bytes.</returns>
	public byte[] ToArray()
	{
		return this.commands.WrittenSpan.ToArray();
	}

	/// <summary>
	/// Writes the receipt's commands to a stream.
	/// </summary>
	/// <param name="output">Where to write them.</param>
	/// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
	public void WriteTo(Stream output)
	{
		ArgumentNullException.ThrowIfNull(output);

		output.Write(this.commands.WrittenSpan);
	}

	/// <summary>
	/// Gives the receipt to print: raw data, which the printer reads as ESC/POS. Seekable, so a busy printer can be
	/// sent it again.
	/// </summary>
	/// <returns>The content.</returns>
	public PrintContent ToPrintContent()
	{
		return PrintContent.FromRaw(new MemoryStream(this.ToArray(), writable: false));
	}

	/// <summary>
	/// Gets the number Epson's <c>ESC t</c> gives a code page's table.
	/// </summary>
	/// <param name="codePage">The code page.</param>
	/// <returns>The table.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The code page isn't defined.</exception>
	private static byte ToTable(EscPosCodePage codePage)
	{
		return codePage switch
		{
			EscPosCodePage.Pc437       => 0,
			EscPosCodePage.Pc850       => 2,
			EscPosCodePage.Pc860       => 3,
			EscPosCodePage.Pc863       => 4,
			EscPosCodePage.Pc865       => 5,
			EscPosCodePage.Windows1252 => 16,
			EscPosCodePage.Pc866       => 17,
			EscPosCodePage.Pc852       => 18,
			EscPosCodePage.Pc858       => 19,
			_                          => throw new ArgumentOutOfRangeException(nameof(codePage), codePage, null),
		};
	}

	/// <summary>
	/// Tells whether a code page has a character, as one byte, and it isn't a control character.
	/// </summary>
	/// <param name="character">The character.</param>
	/// <param name="codePage">The code page.</param>
	/// <returns>Whether it has.</returns>
	private static bool CanEncode(char character, EscPosCodePage codePage)
	{
		if (char.IsControl(character))
		{
			return false;
		}

		try
		{
			return CodePages.Get((int)codePage, unknownCharacter: null).GetBytes([character]).Length == 1;
		}
		catch (EncoderFallbackException)
		{
			return false;
		}
	}

	/// <summary>
	/// Adds a linear barcode: its height, bar width and text position, then <c>GS k</c> in its counted form.
	/// </summary>
	/// <param name="symbology">The symbology's number, 65 to 73.</param>
	/// <param name="data">The data, checked, as ESC/POS takes it.</param>
	/// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
	/// <param name="paramName">The data's argument name, for the exception.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentException">The data is longer than 255 bytes.</exception>
	/// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
	private EscPosReceipt AddLinear(byte symbology, string data, EscPosBarcodeOptions? options, string paramName)
	{
		options ??= EscPosBarcodeOptions.Default;

		ArgumentOutOfRangeException.ThrowIfLessThan(options.HeightDots, 1, nameof(options));
		ArgumentOutOfRangeException.ThrowIfGreaterThan(options.HeightDots, 255, nameof(options));
		ArgumentOutOfRangeException.ThrowIfLessThan(options.ModuleWidth, 2, nameof(options));
		ArgumentOutOfRangeException.ThrowIfGreaterThan(options.ModuleWidth, 6, nameof(options));

		if (!Enum.IsDefined(options.TextPosition))
		{
			throw new ArgumentOutOfRangeException(nameof(options), options.TextPosition, null);
		}

		byte[] bytes = Encoding.ASCII.GetBytes(data);

		if (bytes.Length > 255)
		{
			throw new ArgumentException(ExceptionMessages.FormatBarcodeTooLong("GS k", bytes.Length, 255), paramName);
		}

		this.Write(EscPosReceipt.Gs, (byte)'h', (byte)options.HeightDots);
		this.Write(EscPosReceipt.Gs, (byte)'w', (byte)options.ModuleWidth);
		this.Write(EscPosReceipt.Gs, (byte)'H', (byte)options.TextPosition);
		this.Write(EscPosReceipt.Gs, (byte)'k', symbology, (byte)bytes.Length);
		this.commands.Write(bytes);

		return this;
	}

	/// <summary>
	/// Writes a two-dimensional symbol's function, <c>GS ( k</c> with its length.
	/// </summary>
	/// <param name="parameters">The symbol (cn), the function (fn) and its values.</param>
	private void Write2D(params ReadOnlySpan<byte> parameters)
	{
		this.Write(EscPosReceipt.Gs, (byte)'(', (byte)'k', (byte)(parameters.Length & 0xFF), (byte)(parameters.Length >> 8));
		this.commands.Write(parameters);
	}

	/// <summary>
	/// Stores a two-dimensional symbol's data in the printer (<c>GS ( k</c>, function 80).
	/// </summary>
	/// <param name="symbol">The symbol (cn): 0x30 PDF417, 0x31 QR.</param>
	/// <param name="data">The data.</param>
	private void Store2D(byte symbol, ReadOnlySpan<byte> data)
	{
		int length = data.Length + 3;

		this.Write(EscPosReceipt.Gs, (byte)'(', (byte)'k', (byte)(length & 0xFF), (byte)(length >> 8), symbol, 0x50, 0x30);
		this.commands.Write(data);
	}

	/// <summary>
	/// Encodes text in the code page.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="paramName">The argument's name, for the exception.</param>
	/// <returns>The bytes.</returns>
	/// <exception cref="ArgumentException">The text has a character the code page lacks.</exception>
	private byte[] Encode(string text, string paramName)
	{
		try
		{
			return this.encoding.GetBytes(text);
		}
		catch (EncoderFallbackException exception)
		{
			throw new ArgumentException(ExceptionMessages.FormatTextCharacterNotEncodable(CodePages.Describe(exception.CharUnknown), this.Settings.CodePage), paramName, exception);
		}
	}

	/// <summary>
	/// Writes bytes.
	/// </summary>
	/// <param name="bytes">The bytes.</param>
	private void Write(params ReadOnlySpan<byte> bytes)
	{
		this.commands.Write(bytes);
	}
}
