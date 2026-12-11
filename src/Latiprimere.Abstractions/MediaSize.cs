namespace Latiprimere;

/// <summary>
/// A paper size a printer can print on.
/// </summary>
/// <remarks>
/// Sizes are identified by their PWG 5101.1 self-describing name, such as <c>iso_a4_210x297mm</c> or
/// <c>na_letter_8.5x11in</c>, on every print system, so the same paper has the same name whichever print system
/// reports it. Sizes without a standard name are named <c>custom_</c>, followed by their dimensions.
/// Compare sizes by <see cref="Name"/>: record equality also compares <see cref="DisplayName"/>, which differs
/// between printer drivers.
/// </remarks>
public sealed record MediaSize
{
	/// <summary>
	/// The longest a side may be, in millimetres: 100 metres, beyond any roll of paper.
	/// </summary>
	internal const double MaxMillimeters = 100_000;

	private double widthMillimeters;  // Backs WidthMillimeters
	private double heightMillimeters; // Backs HeightMillimeters

	/// <summary>
	/// Gets the PWG self-describing name, such as <c>iso_a4_210x297mm</c>.
	/// </summary>
	public required string Name { get; init; }

	/// <summary>
	/// Gets a name to show people, such as "A4" or "Letter". Comes from the printer driver where it has one.
	/// </summary>
	public required string DisplayName { get; init; }

	/// <summary>
	/// Gets the width in millimetres, with the paper in portrait.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The width set is zero, negative, not a number, or longer than
	/// 100 metres.</exception>
	public required double WidthMillimeters
	{
		get
		{
			return this.widthMillimeters;
		}

		init
		{
			MediaSize.ThrowIfNotSide(value, nameof(MediaSize.WidthMillimeters));
			this.widthMillimeters = value;
		}
	}

	/// <summary>
	/// Gets the height in millimetres, with the paper in portrait.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The height set is zero, negative, not a number, or longer than
	/// 100 metres.</exception>
	public required double HeightMillimeters
	{
		get
		{
			return this.heightMillimeters;
		}

		init
		{
			MediaSize.ThrowIfNotSide(value, nameof(MediaSize.HeightMillimeters));
			this.heightMillimeters = value;
		}
	}

	/// <summary>Gets A3, 297 × 420 mm (<c>iso_a3_297x420mm</c>).</summary>
	public static MediaSize A3 { get; } = MediaSize.Standard("iso_a3_297x420mm", "A3");

	/// <summary>Gets A4, 210 × 297 mm (<c>iso_a4_210x297mm</c>).</summary>
	public static MediaSize A4 { get; } = MediaSize.Standard("iso_a4_210x297mm", "A4");

	/// <summary>Gets A5, 148 × 210 mm (<c>iso_a5_148x210mm</c>).</summary>
	public static MediaSize A5 { get; } = MediaSize.Standard("iso_a5_148x210mm", "A5");

	/// <summary>Gets A6, 105 × 148 mm (<c>iso_a6_105x148mm</c>).</summary>
	public static MediaSize A6 { get; } = MediaSize.Standard("iso_a6_105x148mm", "A6");

	/// <summary>Gets US Letter, 8.5 × 11 inches (<c>na_letter_8.5x11in</c>).</summary>
	public static MediaSize Letter { get; } = MediaSize.Standard("na_letter_8.5x11in", "Letter");

	/// <summary>Gets US Legal, 8.5 × 14 inches (<c>na_legal_8.5x14in</c>).</summary>
	public static MediaSize Legal { get; } = MediaSize.Standard("na_legal_8.5x14in", "Legal");

	/// <summary>
	/// Gets Tabloid, 11 × 17 inches (<c>na_ledger_11x17in</c>): PWG names it Ledger, which is the same sheet in
	/// landscape.
	/// </summary>
	public static MediaSize Tabloid { get; } = MediaSize.Standard("na_ledger_11x17in", "Tabloid");

	/// <summary>Gets Executive, 7.25 × 10.5 inches (<c>na_executive_7.25x10.5in</c>).</summary>
	public static MediaSize Executive { get; } = MediaSize.Standard("na_executive_7.25x10.5in", "Executive");

	/// <summary>Gets the DL envelope, 110 × 220 mm (<c>iso_dl_110x220mm</c>).</summary>
	public static MediaSize EnvelopeDL { get; } = MediaSize.Standard("iso_dl_110x220mm", "DL envelope");

	/// <summary>Gets the C5 envelope, 162 × 229 mm (<c>iso_c5_162x229mm</c>).</summary>
	public static MediaSize EnvelopeC5 { get; } = MediaSize.Standard("iso_c5_162x229mm", "C5 envelope");

	/// <summary>Gets the US #10 envelope, 4.125 × 9.5 inches (<c>na_number-10_4.125x9.5in</c>).</summary>
	public static MediaSize Envelope10 { get; } = MediaSize.Standard("na_number-10_4.125x9.5in", "#10 envelope");

	/// <summary>Gets 4 × 6 inch photo paper (<c>na_index-4x6_4x6in</c>).</summary>
	public static MediaSize Photo4x6 { get; } = MediaSize.Standard("na_index-4x6_4x6in", "4 × 6 in");

	/// <summary>Gets 5 × 7 inch photo paper (<c>na_5x7_5x7in</c>).</summary>
	public static MediaSize Photo5x7 { get; } = MediaSize.Standard("na_5x7_5x7in", "5 × 7 in");

	/// <summary>
	/// Reads a size from its PWG 5101.1 self-describing name, such as <c>iso_a4_210x297mm</c>,
	/// <c>jis_b5_182x257mm</c> or <c>custom_102x152mm_102x152mm</c>, so it needn't be looked up in a printer's
	/// capabilities.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>
	/// The size, with a display name made from the name, such as "B5 (JIS)", or the built-in size with that name,
	/// such as <see cref="A4"/>. <see langword="null"/> if the name isn't the self-describing name of one size: not a
	/// class, a size name and dimensions, separated by underscores; dimensions no paper has; or a limit printers list
	/// for custom sizes, such as <c>custom_min_25.4x25.4mm</c>.
	/// </returns>
	/// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
	/// <remarks>
	/// Printers are given a size by its name, so a size read from a name a printer lists is chosen on every print
	/// system, whatever its driver calls it.
	/// </remarks>
	public static MediaSize? FromPwgName(string name)
	{
		ArgumentNullException.ThrowIfNull(name);

		// A built-in size keeps its own display name
		MediaSize? builtIn = MediaSize.FindBuiltIn(name);

		if (builtIn is not null)
		{
			return builtIn;
		}

		(MediaSize Size, string SizeName)? read = PwgMediaNameParser.Read(name);

		return read is not null && read.Value.SizeName is not ("min" or "max") ? read.Value.Size : null;
	}

	/// <summary>
	/// Creates a size of your own, such as a label or a length of a receipt roll, for a printer whose
	/// <see cref="PrinterCapabilities.CustomMediaSizes"/> contain it.
	/// </summary>
	/// <param name="widthMillimeters">The width in millimetres, in portrait.</param>
	/// <param name="heightMillimeters">The height in millimetres, in portrait.</param>
	/// <returns>The size, named <c>custom_</c> and its dimensions, as a printer names sizes without a standard
	/// name: <c>custom_102x152mm_102x152mm</c>.</returns>
	/// <exception cref="ArgumentOutOfRangeException">A dimension is zero, negative or not a number.</exception>
	public static MediaSize Custom(double widthMillimeters, double heightMillimeters)
	{
		bool isPositive = widthMillimeters > 0 && heightMillimeters > 0;

		if (!isPositive || double.IsInfinity(widthMillimeters) || double.IsInfinity(heightMillimeters))
		{
			string message = Latiprimere.Resources.ExceptionMessages.FormatMediaSizeNotPositive(widthMillimeters, heightMillimeters);

			throw new ArgumentOutOfRangeException(nameof(widthMillimeters), message);
		}

		// To a hundredth of a millimetre, IPP's unit of paper size, without trailing zeros
		string width = Math.Round(widthMillimeters, 2, MidpointRounding.AwayFromZero).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
		string height = Math.Round(heightMillimeters, 2, MidpointRounding.AwayFromZero).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
		string dimensions = width + "x" + height + "mm";

		return new MediaSize
		{
			Name              = "custom_" + dimensions + "_" + dimensions,
			DisplayName       = width + " × " + height + " mm",
			WidthMillimeters  = Math.Round(widthMillimeters, 2, MidpointRounding.AwayFromZero),
			HeightMillimeters = Math.Round(heightMillimeters, 2, MidpointRounding.AwayFromZero)
		};
	}

	/// <summary>
	/// Checks whether a length can be a side of a paper: more than 0, and at most <see cref="MaxMillimeters"/>.
	/// </summary>
	/// <param name="millimetres">The length.</param>
	/// <returns>Whether it can.</returns>
	internal static bool IsSide(double millimetres)
	{
		return millimetres is > 0 and <= MediaSize.MaxMillimeters;
	}

	/// <summary>
	/// Makes a built-in size from its standard name, which gives its dimensions, so they can't disagree.
	/// </summary>
	/// <param name="name">The PWG self-describing name.</param>
	/// <param name="displayName">The name to show people.</param>
	/// <returns>The size.</returns>
	private static MediaSize Standard(string name, string displayName)
	{
		return PwgMediaNameParser.Read(name)!.Value.Size with { DisplayName = displayName };
	}

	/// <summary>
	/// Finds the built-in size with a name.
	/// </summary>
	/// <param name="name">The PWG self-describing name.</param>
	/// <returns>The size, or <see langword="null"/> if none is built in with that name.</returns>
	private static MediaSize? FindBuiltIn(string name)
	{
		MediaSize[] builtIn =
		[
			MediaSize.A3, MediaSize.A4, MediaSize.A5, MediaSize.A6, MediaSize.Letter, MediaSize.Legal, MediaSize.Tabloid,
			MediaSize.Executive, MediaSize.EnvelopeDL, MediaSize.EnvelopeC5, MediaSize.Envelope10, MediaSize.Photo4x6,
			MediaSize.Photo5x7,
		];

		return builtIn.FirstOrDefault(size => string.Equals(size.Name, name, StringComparison.Ordinal));
	}

	/// <summary>
	/// Refuses a length that can't be a side of a paper, so a size no printer could take never reaches one.
	/// </summary>
	/// <param name="millimetres">The length.</param>
	/// <param name="name">The property it is for.</param>
	/// <exception cref="ArgumentOutOfRangeException">It is zero, negative, not a number, or longer than 100 metres.</exception>
	private static void ThrowIfNotSide(double millimetres, string name)
	{
		if (!MediaSize.IsSide(millimetres))
		{
			string message = Latiprimere.Resources.ExceptionMessages.FormatMediaSizeSideOutOfRange(name, millimetres, MediaSize.MaxMillimeters);

			throw new ArgumentOutOfRangeException(name, millimetres, message);
		}
	}
}
