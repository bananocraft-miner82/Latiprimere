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

	/// <summary>How far, in hundredths of a millimetre, an entry's size may be from a listed size's and match it.</summary>
	private const int SizeTolerance = 1;

	/// <summary>
	/// Reads the printable areas of the listed sizes.
	/// </summary>
	/// <param name="attributes">The printer's attributes.</param>
	/// <param name="sizes">The sizes the printer lists in <c>media-supported</c>.</param>
	/// <returns>One area for each listed size the printer gives margins for.</returns>
	internal static List<PrintableArea> ToPrintableAreas(PrinterDescriptionAttributes attributes, IReadOnlyList<Latiprimere.MediaSize> sizes)
	{
		ArgumentNullException.ThrowIfNull(attributes);
		ArgumentNullException.ThrowIfNull(sizes);

		MediaCol[]? database = IppValueReader.ReadReference(attributes.MediaColDatabase);

		return database is { Length: > 0 }
			? IppPrintableAreaMapper.FromDatabase(database, sizes)
			: IppPrintableAreaMapper.FromMarginsSupported(attributes, sizes);
	}

	/// <summary>
	/// Reads each listed size's entries in <c>media-col-database</c>.
	/// </summary>
	/// <param name="database">The entries.</param>
	/// <param name="sizes">The listed sizes.</param>
	/// <returns>The areas.</returns>
	/// <remarks>
	/// A size may have several entries, one for each tray or kind of paper. Its margins are the largest on each side
	/// of those that aren't borderless, so content inside them prints whichever is used; it can print to the edge if
	/// any of them is borderless.
	/// </remarks>
	private static List<PrintableArea> FromDatabase(MediaCol[] database, IReadOnlyList<Latiprimere.MediaSize> sizes)
	{
		List<(int Width, int Height, Margins Margins)> entries = database
			.Select(IppPrintableAreaMapper.ReadEntry)
			.OfType<(int Width, int Height, Margins Margins)>()
			.ToList();

		List<PrintableArea> areas = new List<PrintableArea>();

		foreach (Latiprimere.MediaSize size in sizes)
		{
			int width = IppPrintableAreaMapper.ToHundredths(size.WidthMillimeters);
			int height = IppPrintableAreaMapper.ToHundredths(size.HeightMillimeters);

			List<Margins> margins = entries
				.Where(entry => Math.Abs(entry.Width - width) <= IppPrintableAreaMapper.SizeTolerance
								&& Math.Abs(entry.Height - height) <= IppPrintableAreaMapper.SizeTolerance)
				.Select(entry => entry.Margins)
				.ToList();

			if (margins.Count > 0)
			{
				areas.Add(IppPrintableAreaMapper.ToArea(size, margins));
			}
		}

		return areas;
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
