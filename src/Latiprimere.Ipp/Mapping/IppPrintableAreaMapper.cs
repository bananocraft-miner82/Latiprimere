using SharpIpp.Protocol.Models;
using IppMediaSize = SharpIpp.Protocol.Models.MediaSize;

namespace Latiprimere.Ipp.Mapping;

/// <summary>
/// Reads where a printer can print on each of its paper sizes, from <c>media-col-database</c>, or failing that the
/// four <c>media-*-margin-supported</c> attributes (ADR 0061).
/// </summary>
/// <remarks>
/// IPP gives margins and sizes in hundredths of a millimetre.
/// </remarks>
internal static class IppPrintableAreaMapper
{
	/// <summary>Hundredths of a millimetre in a millimetre, IPP's unit for sizes and margins.</summary>
	private const double HundredthsPerMillimetre = 100;

	/// <summary>
	/// How far, in hundredths of a millimetre, an entry's size may be from a listed size's, each way, and match it:
	/// half a millimetre, as CUPS matches a size to its PWG name (<c>pwgMediaForSize</c>). A CUPS queue with a PPD
	/// gives each size in whole points, so A4 comes as 20990 by 29704.
	/// </summary>
	private const int SizeTolerance = 50;

	/// <summary>
	/// Reads the printable areas of the listed sizes.
	/// </summary>
	/// <param name="attributes">The printer's attributes.</param>
	/// <param name="sizes">The sizes to give areas for, which the printer lists in <c>media-supported</c>.</param>
	/// <param name="listedSizes">Every size the printer lists, which the entries are shared out among, or
	/// <see langword="null"/> when <paramref name="sizes"/> are all of them. Asked about one size, an entry nearer
	/// another listed size isn't that size's, as it isn't when asked about every size.</param>
	/// <returns>One area for each of the sizes the printer gives margins for.</returns>
	internal static List<PrintableArea> ToPrintableAreas
	(
		PrinterDescriptionAttributes          attributes,
		IReadOnlyList<Latiprimere.MediaSize>  sizes,
		IReadOnlyList<Latiprimere.MediaSize>? listedSizes = null
	)
	{
		ArgumentNullException.ThrowIfNull(attributes);
		ArgumentNullException.ThrowIfNull(sizes);

		MediaCol[]? database = IppValueReader.ReadReference(attributes.MediaColDatabase);

		return database is { Length: > 0 }
			? IppPrintableAreaMapper.FromDatabase(database, sizes, listedSizes ?? sizes)
			: IppPrintableAreaMapper.FromMarginsSupported(attributes, sizes);
	}

	/// <summary>
	/// Reads each listed size's entries in <c>media-col-database</c>.
	/// </summary>
	/// <param name="database">The entries.</param>
	/// <param name="sizes">The sizes to give areas for.</param>
	/// <param name="listedSizes">Every listed size, which the entries are shared out among.</param>
	/// <returns>The areas.</returns>
	/// <remarks>
	/// A size may have several entries, one for each tray or kind of paper. Its margins are the largest on each side
	/// of those that aren't borderless, so content inside them prints whichever is used; it can print to the edge if
	/// any of them is borderless. An entry goes only to the listed sizes nearest it, so of two listed sizes close
	/// together each keeps its own entries.
	/// </remarks>
	private static List<PrintableArea> FromDatabase(MediaCol[] database, IReadOnlyList<Latiprimere.MediaSize> sizes, IReadOnlyList<Latiprimere.MediaSize> listedSizes)
	{
		List<(int Width, int Height, Margins Margins)> entries = database
			.Select(IppPrintableAreaMapper.ReadEntry)
			.OfType<(int Width, int Height, Margins Margins)>()
			.ToList();

		List<(int Width, int Height)> listed = sizes.Select(IppPrintableAreaMapper.ToHundredths).ToList();
		List<(int Width, int Height)> everyListed = listedSizes.Select(IppPrintableAreaMapper.ToHundredths).Concat(listed).ToList();

		// How far each entry is from the nearest listed size it matches, among every one the printer lists; null for
		// one that matches none
		List<int?> nearest = entries
			.Select(entry => everyListed.Select(size => IppPrintableAreaMapper.Distance(entry.Width, entry.Height, size)).Min())
			.ToList();

		List<PrintableArea> areas = new List<PrintableArea>();

		for (int index = 0; index < sizes.Count; index++)
		{
			(int Width, int Height) size = listed[index];

			List<Margins> margins = entries
				.Where((entry, entryIndex) => nearest[entryIndex] is { } best
											  && IppPrintableAreaMapper.Distance(entry.Width, entry.Height, size) == best)
				.Select(entry => entry.Margins)
				.ToList();

			if (margins.Count > 0)
			{
				areas.Add(IppPrintableAreaMapper.ToArea(sizes[index], margins));
			}
		}

		return areas;
	}

	/// <summary>
	/// Measures how far an entry's size is from a listed size's.
	/// </summary>
	/// <param name="width">The entry's width, in hundredths of a millimetre.</param>
	/// <param name="height">Its height.</param>
	/// <param name="size">The listed size, in hundredths.</param>
	/// <returns>The two differences added, or <see langword="null"/> when either is more than
	/// <see cref="SizeTolerance"/>, so the entry isn't of that size.</returns>
	private static int? Distance(int width, int height, (int Width, int Height) size)
	{
		int across = Math.Abs(width - size.Width);
		int down = Math.Abs(height - size.Height);

		return across <= IppPrintableAreaMapper.SizeTolerance && down <= IppPrintableAreaMapper.SizeTolerance
			? across + down
			: null;
	}

	/// <summary>
	/// Reads the size and margins of one <c>media-col-database</c> entry.
	/// </summary>
	/// <param name="entry">The entry.</param>
	/// <returns>Its size and margins, or <see langword="null"/> for an entry without a single size, as a range of
	/// custom sizes has, or without all four margins.</returns>
	private static (int Width, int Height, Margins Margins)? ReadEntry(MediaCol entry)
	{
		IppMediaSize? size = IppValueReader.ReadReference(entry.MediaSize);
		SharpIpp.Protocol.Models.Range? x = size is null ? null : IppValueReader.ReadValue(size.XDimension);
		SharpIpp.Protocol.Models.Range? y = size is null ? null : IppValueReader.ReadValue(size.YDimension);

		if (x is null || y is null || x.Value.Lower != x.Value.Upper || y.Value.Lower != y.Value.Upper)
		{
			return null;
		}

		int? top = IppValueReader.ReadValue(entry.MediaTopMargin);
		int? bottom = IppValueReader.ReadValue(entry.MediaBottomMargin);
		int? left = IppValueReader.ReadValue(entry.MediaLeftMargin);
		int? right = IppValueReader.ReadValue(entry.MediaRightMargin);

		if (top is null || bottom is null || left is null || right is null)
		{
			return null;
		}

		return (x.Value.Lower, y.Value.Lower, new Margins(top.Value, bottom.Value, left.Value, right.Value));
	}

	/// <summary>
	/// Gives every listed size the printer's general margins, from the four <c>media-*-margin-supported</c>
	/// attributes: the largest value on each side, and borderless if every side lists 0.
	/// </summary>
	/// <param name="attributes">The printer's attributes.</param>
	/// <param name="sizes">The listed sizes.</param>
	/// <returns>The areas, or none if any of the four is missing.</returns>
	private static List<PrintableArea> FromMarginsSupported(PrinterDescriptionAttributes attributes, IReadOnlyList<Latiprimere.MediaSize> sizes)
	{
		int[]? top = IppValueReader.ReadReference(attributes.MediaTopMarginSupported);
		int[]? bottom = IppValueReader.ReadReference(attributes.MediaBottomMarginSupported);
		int[]? left = IppValueReader.ReadReference(attributes.MediaLeftMarginSupported);
		int[]? right = IppValueReader.ReadReference(attributes.MediaRightMarginSupported);

		if (top is not { Length: > 0 } || bottom is not { Length: > 0 } || left is not { Length: > 0 } || right is not { Length: > 0 })
		{
			return new List<PrintableArea>();
		}

		Margins normal = new Margins(top.Max(), bottom.Max(), left.Max(), right.Max());
		bool borderless = top.Contains(0) && bottom.Contains(0) && left.Contains(0) && right.Contains(0);

		return sizes
			.Select
			(
				size => new PrintableArea
				{
					Size               = size,
					Margins            = normal.ToPageMargins(),
					CanPrintBorderless = borderless
				}
			)
			.ToList();
	}

	/// <summary>
	/// Makes one size's area from the margins of its entries.
	/// </summary>
	/// <param name="size">The size.</param>
	/// <param name="margins">The margins of its entries; at least one.</param>
	/// <returns>The area.</returns>
	private static PrintableArea ToArea(Latiprimere.MediaSize size, List<Margins> margins)
	{
		List<Margins> bordered = margins.Where(entry => !entry.IsBorderless).ToList();

		Margins largest = bordered.Count == 0
			? new Margins(0, 0, 0, 0)
			: new Margins
			(
				bordered.Max(entry => entry.Top),
				bordered.Max(entry => entry.Bottom),
				bordered.Max(entry => entry.Left),
				bordered.Max(entry => entry.Right)
			);

		return new PrintableArea
		{
			Size               = size,
			Margins            = largest.ToPageMargins(),
			CanPrintBorderless = margins.Any(entry => entry.IsBorderless)
		};
	}

	/// <summary>
	/// Converts a size to hundredths of a millimetre, as IPP gives sizes.
	/// </summary>
	/// <param name="size">The size.</param>
	/// <returns>Its width and height in hundredths, rounded.</returns>
	private static (int Width, int Height) ToHundredths(Latiprimere.MediaSize size)
	{
		return (IppPrintableAreaMapper.ToHundredths(size.WidthMillimeters), IppPrintableAreaMapper.ToHundredths(size.HeightMillimeters));
	}

	/// <summary>
	/// Converts millimetres to hundredths of a millimetre.
	/// </summary>
	/// <param name="millimetres">The length.</param>
	/// <returns>The length in hundredths, rounded.</returns>
	private static int ToHundredths(double millimetres)
	{
		return (int)Math.Round(millimetres * IppPrintableAreaMapper.HundredthsPerMillimetre, MidpointRounding.AwayFromZero);
	}

	/// <summary>
	/// Margins in hundredths of a millimetre, as IPP gives them.
	/// </summary>
	/// <param name="Top">The top margin.</param>
	/// <param name="Bottom">The bottom margin.</param>
	/// <param name="Left">The left margin.</param>
	/// <param name="Right">The right margin.</param>
	private readonly record struct Margins(int Top, int Bottom, int Left, int Right)
	{
		/// <summary>Gets a value indicating whether every margin is zero.</summary>
		public bool IsBorderless
		{
			get
			{
				return this.Top == 0 && this.Bottom == 0 && this.Left == 0 && this.Right == 0;
			}
		}

		/// <summary>
		/// Converts the margins to millimetres.
		/// </summary>
		/// <returns>The margins.</returns>
		public PageMargins ToPageMargins()
		{
			return new PageMargins
			{
				TopMillimeters    = this.Top / IppPrintableAreaMapper.HundredthsPerMillimetre,
				BottomMillimeters = this.Bottom / IppPrintableAreaMapper.HundredthsPerMillimetre,
				LeftMillimeters   = this.Left / IppPrintableAreaMapper.HundredthsPerMillimetre,
				RightMillimeters  = this.Right / IppPrintableAreaMapper.HundredthsPerMillimetre
			};
		}
	}
}
