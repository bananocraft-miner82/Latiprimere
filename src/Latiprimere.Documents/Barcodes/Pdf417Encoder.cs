using System.Text;

namespace Latiprimere.Documents.Barcodes;

/// <summary>
/// Encodes PDF417 (ISO/IEC 15438; ADR 0078, D8): the data's UTF-8 bytes in byte compaction, an error correction level
/// suited to its length unless one is given, columns for a symbol about three times as wide as it is tall unless
/// given, and each row between its start and stop patterns and row indicators, three modules tall. Data beyond ASCII is
/// declared UTF-8 by an ECI, so a reader doesn't take its bytes as Latin-1.
/// </summary>
internal static class Pdf417Encoder
{
	/// <summary>The most codewords a symbol has.</summary>
	public const int MaxCodewords = 928;

	/// <summary>The most rows.</summary>
	private const int MaxRows = 90;

	/// <summary>The most data columns.</summary>
	private const int MaxColumns = 30;

	/// <summary>The start pattern, 17 modules.</summary>
	private const int Start = 0x1FEA8;

	/// <summary>The stop pattern, 18 modules.</summary>
	private const int Stop = 0x3FA29;

	/// <summary>
	/// Encodes data's bytes in byte compaction: an ECI if needed, a latch, then five codewords for each six bytes, as a number in base
	/// 900, and a codeword for each byte left.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <returns>The codewords, without the length descriptor, after a UTF-8 ECI if the data goes beyond ASCII.</returns>
	public static List<int> Codewords(string data)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(data);
		List<int> codewords = bytes.Any(value => value > 127) ? [927, 26] : [];
		codewords.Add(bytes.Length % 6 == 0 ? 924 : 901);
		int index = 0;

		for (; index + 6 <= bytes.Length; index += 6)
		{
			long value = 0;

			for (int offset = 0; offset < 6; offset++)
			{
				value = (value << 8) | bytes[index + offset];
			}

			int[] group = new int[5];

			for (int digit = 4; digit >= 0; digit--)
			{
				group[digit] = (int)(value % 900);
				value /= 900;
			}

			codewords.AddRange(group);
		}

		for (; index < bytes.Length; index++)
		{
			codewords.Add(bytes[index]);
		}

		return codewords;
	}

	/// <summary>
	/// Chooses the error correction level ISO/IEC 15438 recommends for a number of data codewords, lowered where the
	/// symbol couldn't hold both.
	/// </summary>
	/// <param name="dataCodewords">The data codewords, the length descriptor included.</param>
	/// <returns>The level, 0 to 8.</returns>
	public static int RecommendedLevel(int dataCodewords)
	{
		int level = dataCodewords <= 40 ? 2 : dataCodewords <= 160 ? 3 : dataCodewords <= 320 ? 4 : 5;

		while (level > 0 && dataCodewords + (2 << level) > Pdf417Encoder.MaxCodewords)
		{
			level--;
		}

		return level;
	}

	/// <summary>
	/// Encodes data as a PDF417 symbol.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <param name="level">The error correction level, 0 to 8, or <see langword="null"/> to choose.</param>
	/// <param name="columns">The data columns, 1 to 30, or <see langword="null"/> to choose.</param>
	/// <returns>The symbol, with 2 modules of quiet zone each side, or <see langword="null"/> if it can't hold the
	/// data.</returns>
	public static BarcodeSymbol? Encode(string data, int? level, int? columns)
	{
		List<int> codewords = Pdf417Encoder.Codewords(data);
		int ecLevel = level ?? Pdf417Encoder.RecommendedLevel(codewords.Count + 1);
		int ecCount = 2 << ecLevel;
		int needed = codewords.Count + 1 + ecCount;
		int? chosen = columns ?? Pdf417Encoder.ChooseColumns(needed);

		if (chosen is not int columnCount || needed > Pdf417Encoder.MaxCodewords)
		{
			return null;
		}

		int rows = Math.Max(3, (needed + columnCount - 1) / columnCount);

		if (rows > Pdf417Encoder.MaxRows)
		{
			return null;
		}

		// The length descriptor counts itself, the data and the padding
		int dataCount = (rows * columnCount) - ecCount;

		while (codewords.Count + 1 < dataCount)
		{
			codewords.Add(900);
		}

		codewords.Insert(0, dataCount);
		codewords.AddRange(Pdf417Encoder.ErrorCorrection(codewords, ecCount));

		return Pdf417Encoder.Draw(codewords, rows, columnCount, ecLevel);
	}

	/// <summary>
	/// Chooses the data columns for a symbol about three times as wide as it is tall.
	/// </summary>
	/// <returns>The columns, or <see langword="null"/> if no number of columns holds the codewords.</returns>
	private static int? ChooseColumns(int codewords)
	{
		int? best = null;
		double closest = double.MaxValue;

		for (int columns = 1; columns <= Pdf417Encoder.MaxColumns; columns++)
		{
			int rows = Math.Max(3, (codewords + columns - 1) / columns);

			if (rows > Pdf417Encoder.MaxRows)
			{
				continue;
			}

			double ratio = ((17.0 * columns) + 69) / (rows * 3.0);
			double distance = Math.Abs(ratio - 3);

			if (distance < closest)
			{
				closest = distance;
				best = columns;
			}
		}

		return best;
	}

	/// <summary>
	/// Works out the error correction codewords: the data, shifted up, divided by the generator whose roots are 3 to
	/// the powers 1 to the count, in GF(929), the remainder negated.
	/// </summary>
	private static int[] ErrorCorrection(List<int> data, int count)
	{
		const int prime = 929;
		long[] generator = new long[count + 1];
		generator[0] = 1;
		long root = 1;

		for (int power = 1; power <= count; power++)
		{
			root = root * 3 % prime;

			for (int index = power; index >= 1; index--)
			{
				generator[index] = (generator[index] + (prime - root) * generator[index - 1]) % prime;
			}
		}

		long[] remainder = new long[count];

		foreach (int codeword in data)
		{
			long factor = (codeword + remainder[0]) % prime;
			Array.Copy(remainder, 1, remainder, 0, count - 1);
			remainder[count - 1] = 0;

			for (int index = 0; index < count; index++)
			{
				remainder[index] = (remainder[index] + (prime - generator[index + 1]) * factor) % prime;
			}
		}

		return remainder.Select(value => (int)((prime - value) % prime)).ToArray();
	}

	/// <summary>
	/// Draws the rows: start, left row indicator, data, right row indicator and stop, each codeword in its row's
	/// cluster.
	/// </summary>
	private static BarcodeSymbol Draw(List<int> codewords, int rows, int columns, int level)
	{
		int width = (17 * (columns + 3)) + 18;
		bool[] modules = new bool[width * rows];

		for (int row = 0; row < rows; row++)
		{
			int cluster = row % 3;
			int group = 30 * (row / 3);
			int rowsPart = (rows - 1) / 3;
			int levelPart = (level * 3) + ((rows - 1) % 3);
			int columnsPart = columns - 1;
			int left = group + cluster switch { 0 => rowsPart, 1 => levelPart, _ => columnsPart };
			int right = group + cluster switch { 0 => columnsPart, 1 => rowsPart, _ => levelPart };
			int[] patterns = Pdf417Patterns.Clusters[cluster];
			int x = 0;

			void put(int pattern, int length)
			{
				for (int bit = length - 1; bit >= 0; bit--)
				{
					modules[(row * width) + x++] = ((pattern >> bit) & 1) != 0;
				}
			}

			put(Pdf417Encoder.Start, 17);
			put(patterns[left], 17);

			for (int column = 0; column < columns; column++)
			{
				put(patterns[codewords[(row * columns) + column]], 17);
			}

			put(patterns[right], 17);
			put(Pdf417Encoder.Stop, 18);
		}

		return new BarcodeSymbol(width, rows, modules, 3, (2, 2, 2, 2), null);
	}
}
