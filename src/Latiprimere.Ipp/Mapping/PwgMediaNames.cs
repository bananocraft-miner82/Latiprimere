namespace Latiprimere.Ipp.Mapping;

/// <summary>
/// Reads PWG 5101.1 self-describing media names, such as <c>iso_a4_210x297mm</c>, into media sizes, through
/// <see cref="MediaSize.FromPwgName"/>, and the limits printers list for custom and roll sizes, which are IPP's own.
/// </summary>
/// <remarks>
/// A self-describing name has three parts separated by underscores: a class (<c>iso</c>, <c>na</c>, <c>jis</c>,
/// <c>custom</c> and so on), a size name, and the dimensions in inches or millimetres, width first. A limit has
/// <c>min</c> or <c>max</c> for its size name.
/// </remarks>
internal static class PwgMediaNames
{
	/// <summary>The class of names that have no standard size name.</summary>
	private const string CustomClass = "custom";

	/// <summary>The class of names for paper on a roll.</summary>
	private const string RollClass = "roll";

	/// <summary>
	/// Reads a self-describing media name.
	/// </summary>
	/// <param name="name">The name, such as <c>na_letter_8.5x11in</c>.</param>
	/// <returns>
	/// The size, or <see langword="null"/> if the name isn't self-describing, or is a <c>min</c> or <c>max</c> limit
	/// for custom or roll sizes rather than a size.
	/// </returns>
	internal static MediaSize? ToMediaSize(string name)
	{
		return MediaSize.FromPwgName(name);
	}

	/// <summary>
	/// Reads the custom or roll size limits a printer lists among its media, such as <c>custom_min_25.4x25.4mm</c>
	/// and <c>roll_max_104x3000mm</c>, as ranges (ADR 0056).
	/// </summary>
	/// <param name="names">The media names.</param>
	/// <returns>A range for each class, custom or roll, that has both a <c>min</c> and a <c>max</c>.</returns>
	internal static List<MediaSizeRange> ToSizeRanges(IEnumerable<string> names)
	{
		ArgumentNullException.ThrowIfNull(names);

		Dictionary<string, MediaSize> limits = new Dictionary<string, MediaSize>(StringComparer.Ordinal);

		foreach (string name in names)
		{
			string[] parts = name.Split('_');

			if (parts.Length == 3 && parts[1] is ("min" or "max") && PwgMediaNames.ReadLimit(parts[2]) is { } size)
			{
				limits.TryAdd(parts[0] + "_" + parts[1], size);
			}
		}

		List<MediaSizeRange> ranges = new List<MediaSizeRange>();

		foreach (string sizeClass in new[] { PwgMediaNames.CustomClass, PwgMediaNames.RollClass })
		{
			if (limits.TryGetValue(sizeClass + "_min", out MediaSize? min) && limits.TryGetValue(sizeClass + "_max", out MediaSize? max))
			{
				ranges.Add(new MediaSizeRange
				{
					MinWidthMillimeters  = min.WidthMillimeters,
					MaxWidthMillimeters  = max.WidthMillimeters,
					MinHeightMillimeters = min.HeightMillimeters,
					MaxHeightMillimeters = max.HeightMillimeters,
					IsRoll               = sizeClass == PwgMediaNames.RollClass
				});
			}
		}

		return ranges;
	}

	/// <summary>
	/// Reads a limit's dimensions, such as <c>25.4x25.4mm</c>, as the custom size they give, so they are read as
	/// every other name's are.
	/// </summary>
	/// <param name="dimensions">The dimensions part of the limit's name.</param>
	/// <returns>The size, or <see langword="null"/> if they aren't dimensions a paper can have.</returns>
	private static MediaSize? ReadLimit(string dimensions)
	{
		return MediaSize.FromPwgName(PwgMediaNames.CustomClass + "_" + dimensions + "_" + dimensions);
	}
}
