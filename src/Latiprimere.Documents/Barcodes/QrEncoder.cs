using System.Text;

namespace Latiprimere.Documents.Barcodes;

/// <summary>
/// Encodes QR codes, model 2, versions 1 to 40 (ISO/IEC 18004; ADR 0078, D8): the smallest version that holds the data
/// in the most compact of numeric, alphanumeric and byte modes that encodes all of it, Reed-Solomon blocks
/// interleaved, and the mask with the lowest penalty. Data beyond ASCII is declared UTF-8 by an ECI, so a reader
/// doesn't take its bytes as Latin-1.
/// </summary>
internal static class QrEncoder
{
	/// <summary>The characters alphanumeric mode encodes, by value.</summary>
	private const string Alphanumeric = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

	/// <summary>The error correction codewords in each block, by level (L, M, Q, H) and version.</summary>
	private static readonly int[][] EccPerBlock =
	[
		[-1, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
		[-1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28],
		[-1, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
		[-1, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
	];

	/// <summary>The error correction blocks, by level (L, M, Q, H) and version.</summary>
	private static readonly int[][] BlockCount =
	[
		[-1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25],
		[-1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49],
		[-1, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68],
		[-1, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81],
	];

	/// <summary>Each level's two bits in the format information, by level (L, M, Q, H).</summary>
	private static readonly int[] FormatLevelBits = [1, 0, 3, 2];

	/// <summary>
	/// Encodes data as a QR code.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <param name="level">The error correction level.</param>
	/// <returns>The symbol, with 4 modules of quiet zone each side, or <see langword="null"/> if no version holds
	/// the data.</returns>
	public static BarcodeSymbol? Encode(string data, QrErrorCorrection level)
	{
		int ecl = (int)level;
		(int mode, int[] countBits, List<(int Value, int Bits)> payload) = QrEncoder.Segment(data);
		bool utf8 = QrEncoder.NeedsEci(data);
		int version = 0;

		for (int candidate = 1; candidate <= 40; candidate++)
		{
			if (QrEncoder.BitsNeeded(data, candidate) <= QrEncoder.DataCodewords(candidate, ecl) * 8)
			{
				version = candidate;
				break;
			}
		}

		if (version == 0)
		{
			return null;
		}

		// The data's bits, ended, padded to whole codewords, then filled with the two pad codewords in turn
		int capacity = QrEncoder.DataCodewords(version, ecl) * 8;
		List<bool> bits = new List<bool>(capacity);

		if (utf8)
		{
			// ECI 26, UTF-8
			QrEncoder.Append(bits, 0b0111, 4);
			QrEncoder.Append(bits, 26, 8);
		}

		QrEncoder.Append(bits, mode, 4);
		QrEncoder.Append(bits, payload.Count == 0 ? 0 : QrEncoder.CharacterCount(data, mode), countBits[version <= 9 ? 0 : version <= 26 ? 1 : 2]);

		foreach ((int value, int length) in payload)
		{
			QrEncoder.Append(bits, value, length);
		}

		QrEncoder.Append(bits, 0, Math.Min(4, capacity - bits.Count));
		QrEncoder.Append(bits, 0, (8 - (bits.Count % 8)) % 8);

		for (int pad = 0xEC; bits.Count < capacity; pad ^= 0xEC ^ 0x11)
		{
			QrEncoder.Append(bits, pad, 8);
		}

		byte[] codewords = new byte[bits.Count / 8];

		for (int index = 0; index < bits.Count; index++)
		{
			if (bits[index])
			{
				codewords[index >> 3] |= (byte)(0x80 >> (index & 7));
			}
		}

		byte[] interleaved = QrEncoder.AddErrorCorrection(codewords, version, ecl);

		return QrEncoder.Draw(interleaved, version, ecl);
	}

	/// <summary>
	/// Works out how many bits data takes in a version: its ECI if it needs one, mode, character count and data.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <param name="version">The version, 1 to 40, whose size sets the character count's bits.</param>
	/// <returns>The bits.</returns>
	internal static int BitsNeeded(string data, int version)
	{
		(_, int[] countBits, List<(int Value, int Bits)> payload) = QrEncoder.Segment(data);

		return (QrEncoder.NeedsEci(data) ? 12 : 0) + 4 + countBits[version <= 9 ? 0 : version <= 26 ? 1 : 2] + payload.Sum(part => part.Bits);
	}

	/// <summary>
	/// Works out how many data codewords a version holds at a level.
	/// </summary>
	/// <param name="version">The version, 1 to 40.</param>
	/// <param name="ecl">The level, 0 to 3 for L, M, Q and H.</param>
	/// <returns>The data codewords.</returns>
	internal static int DataCodewords(int version, int ecl)
	{
		return (QrEncoder.RawDataModules(version) / 8) - (QrEncoder.EccPerBlock[ecl][version] * QrEncoder.BlockCount[ecl][version]);
	}

	/// <summary>
	/// Works out how many modules a version has for data and error correction: all of them, less the finder,
	/// separator, timing, alignment, format and version modules.
	/// </summary>
	private static int RawDataModules(int version)
	{
		int result = ((16 * version) + 128) * version + 64;

		if (version >= 2)
		{
			int alignments = (version / 7) + 2;
			result -= ((25 * alignments) - 10) * alignments - 55;

			if (version >= 7)
			{
				result -= 36;
			}
		}

		return result;
	}

	/// <summary>
	/// Chooses the mode and splits the data into its bit groups.
	/// </summary>
	/// <returns>The mode's indicator, its character count's bits for versions 1–9, 10–26 and 27–40, and the
	/// groups.</returns>
	private static (int Mode, int[] CountBits, List<(int Value, int Bits)> Payload) Segment(string data)
	{
		List<(int Value, int Bits)> payload = new List<(int Value, int Bits)>();

		if (data.All(char.IsAsciiDigit))
		{
			for (int index = 0; index < data.Length; index += 3)
			{
				int length = Math.Min(3, data.Length - index);
				payload.Add((int.Parse(data.AsSpan(index, length), System.Globalization.CultureInfo.InvariantCulture), (length * 3) + 1));
			}

			return (1, [10, 12, 14], payload);
		}

		if (data.All(character => QrEncoder.Alphanumeric.Contains(character, StringComparison.Ordinal)))
		{
			for (int index = 0; index < data.Length; index += 2)
			{
				int first = QrEncoder.Alphanumeric.IndexOf(data[index], StringComparison.Ordinal);

				payload.Add(index + 1 < data.Length
					? ((first * 45) + QrEncoder.Alphanumeric.IndexOf(data[index + 1], StringComparison.Ordinal), 11)
					: (first, 6));
			}

			return (2, [9, 11, 13], payload);
		}

		foreach (byte value in Encoding.UTF8.GetBytes(data))
		{
			payload.Add((value, 8));
		}

		return (4, [8, 16, 16], payload);
	}

	/// <summary>
	/// Gets whether data goes beyond ASCII, so needs its bytes declared UTF-8.
	/// </summary>
	private static bool NeedsEci(string data)
	{
		return data.Any(character => character > 127);
	}

	/// <summary>
	/// Gets the character count a mode's header gives: characters for numeric and alphanumeric, bytes for byte.
	/// </summary>
	private static int CharacterCount(string data, int mode)
	{
		return mode == 4 ? Encoding.UTF8.GetByteCount(data) : data.Length;
	}

	/// <summary>
	/// Appends a value's lowest bits, the most significant first.
	/// </summary>
	private static void Append(List<bool> bits, int value, int length)
	{
		for (int bit = length - 1; bit >= 0; bit--)
		{
			bits.Add(((value >> bit) & 1) != 0);
		}
	}

	/// <summary>
	/// Splits the data codewords into blocks, adds each block's error correction, and interleaves them.
	/// </summary>
	private static byte[] AddErrorCorrection(byte[] data, int version, int ecl)
	{
		int blocks = QrEncoder.BlockCount[ecl][version];
		int ecc = QrEncoder.EccPerBlock[ecl][version];
		int raw = QrEncoder.RawDataModules(version) / 8;
		int shortBlocks = blocks - (raw % blocks);
		int shortData = (raw / blocks) - ecc;
		List<byte[]> dataBlocks = new List<byte[]>();
		List<byte[]> eccBlocks = new List<byte[]>();
		int offset = 0;

		for (int block = 0; block < blocks; block++)
		{
			int length = shortData + (block < shortBlocks ? 0 : 1);
			byte[] part = data.AsSpan(offset, length).ToArray();
			offset += length;
			dataBlocks.Add(part);
			eccBlocks.Add(GaloisField.Qr.Remainder(part, ecc, 0));
		}

		List<byte> result = new List<byte>(raw);

		for (int index = 0; index <= shortData; index++)
		{
			foreach (byte[] part in dataBlocks)
			{
				if (index < part.Length)
				{
					result.Add(part[index]);
				}
			}
		}

		for (int index = 0; index < ecc; index++)
		{
			foreach (byte[] part in eccBlocks)
			{
				result.Add(part[index]);
			}
		}

		return [.. result];
	}

	/// <summary>
	/// Draws the symbol: its function patterns, the codewords, then the mask with the lowest penalty and its format
	/// information.
	/// </summary>
	private static BarcodeSymbol Draw(byte[] codewords, int version, int ecl)
	{
		int size = (version * 4) + 17;
		bool[,] modules = new bool[size, size];
		bool[,] function = new bool[size, size];

		void set(int x, int y, bool dark)
		{
			modules[y, x] = dark;
			function[y, x] = true;
		}

		// Timing patterns, then the finders and their separators over their ends
		for (int index = 0; index < size; index++)
		{
			set(6, index, index % 2 == 0);
			set(index, 6, index % 2 == 0);
		}

		foreach ((int x, int y) in new[] { (3, 3), (size - 4, 3), (3, size - 4) })
		{
			for (int dy = -4; dy <= 4; dy++)
			{
				for (int dx = -4; dx <= 4; dx++)
				{
					int distance = Math.Max(Math.Abs(dx), Math.Abs(dy));

					if (x + dx >= 0 && x + dx < size && y + dy >= 0 && y + dy < size)
					{
						set(x + dx, y + dy, distance != 2 && distance != 4);
					}
				}
			}
		}

		// Alignment patterns, except where the finders are
		int[] positions = QrEncoder.AlignmentPositions(version, size);

		for (int i = 0; i < positions.Length; i++)
		{
			for (int j = 0; j < positions.Length; j++)
			{
				bool corner = (i == 0 && j == 0) || (i == 0 && j == positions.Length - 1) || (i == positions.Length - 1 && j == 0);

				if (corner)
				{
					continue;
				}

				for (int dy = -2; dy <= 2; dy++)
				{
					for (int dx = -2; dx <= 2; dx++)
					{
						set(positions[i] + dx, positions[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
					}
				}
			}
		}

		// The format information's places, reserved now and written once the mask is chosen, and the version's
		QrEncoder.DrawFormat(set, size, ecl, 0);

		if (version >= 7)
		{
			int remainder = version;

			for (int step = 0; step < 12; step++)
			{
				remainder = (remainder << 1) ^ ((remainder >> 11) * 0x1F25);
			}

			int versionBits = (version << 12) | remainder;

			for (int index = 0; index < 18; index++)
			{
				bool dark = ((versionBits >> index) & 1) != 0;
				int a = size - 11 + (index % 3);
				int b = index / 3;
				set(a, b, dark);
				set(b, a, dark);
			}
		}

		// The codewords, in pairs of columns from the right, up and down in turn, skipping the vertical timing pattern
		int bit = 0;

		for (int right = size - 1; right >= 1; right -= 2)
		{
			if (right == 6)
			{
				right = 5;
			}

			for (int vertical = 0; vertical < size; vertical++)
			{
				for (int column = 0; column < 2; column++)
				{
					int x = right - column;
					bool upward = ((right + 1) & 2) == 0;
					int y = upward ? size - 1 - vertical : vertical;

					if (!function[y, x] && bit < codewords.Length * 8)
					{
						modules[y, x] = ((codewords[bit >> 3] >> (7 - (bit & 7))) & 1) != 0;
						bit++;
					}
				}
			}
		}

		// The mask with the lowest penalty
		int best = 0;
		int lowest = int.MaxValue;

		for (int mask = 0; mask < 8; mask++)
		{
			QrEncoder.ApplyMask(modules, function, size, mask);
			QrEncoder.DrawFormat(set, size, ecl, mask);
			int penalty = QrEncoder.Penalty(modules, size);

			if (penalty < lowest)
			{
				lowest = penalty;
				best = mask;
			}

			QrEncoder.ApplyMask(modules, function, size, mask);
		}

		QrEncoder.ApplyMask(modules, function, size, best);
		QrEncoder.DrawFormat(set, size, ecl, best);

		bool[] flat = new bool[size * size];

		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				flat[(y * size) + x] = modules[y, x];
			}
		}

		return new BarcodeSymbol(size, size, flat, 1, (4, 4, 4, 4), null);
	}

	/// <summary>
	/// Gets the centres of a version's alignment patterns, across and down alike.
	/// </summary>
	private static int[] AlignmentPositions(int version, int size)
	{
		if (version == 1)
		{
			return [];
		}

		int count = (version / 7) + 2;
		int step = version == 32 ? 26 : ((version * 4) + (count * 2) + 1) / ((count * 2) - 2) * 2;
		int[] positions = new int[count];
		positions[0] = 6;

		for (int index = count - 1, position = size - 7; index >= 1; index--, position -= step)
		{
			positions[index] = position;
		}

		return positions;
	}

	/// <summary>
	/// Draws the format information, the level and mask with their BCH code, in both its places, and the dark module.
	/// </summary>
	private static void DrawFormat(Action<int, int, bool> set, int size, int ecl, int mask)
	{
		int data = (QrEncoder.FormatLevelBits[ecl] << 3) | mask;
		int remainder = data;

		for (int step = 0; step < 10; step++)
		{
			remainder = (remainder << 1) ^ ((remainder >> 9) * 0x537);
		}

		int bits = ((data << 10) | remainder) ^ 0x5412;

		bool bit(int index)
		{
			return ((bits >> index) & 1) != 0;
		}

		for (int index = 0; index <= 5; index++)
		{
			set(8, index, bit(index));
		}

		set(8, 7, bit(6));
		set(8, 8, bit(7));
		set(7, 8, bit(8));

		for (int index = 9; index < 15; index++)
		{
			set(14 - index, 8, bit(index));
		}

		for (int index = 0; index < 8; index++)
		{
			set(size - 1 - index, 8, bit(index));
		}

		for (int index = 8; index < 15; index++)
		{
			set(8, size - 15 + index, bit(index));
		}

		set(8, size - 8, true);
	}

	/// <summary>
	/// Inverts the data modules a mask's pattern picks; applied twice, it undoes itself.
	/// </summary>
	private static void ApplyMask(bool[,] modules, bool[,] function, int size, int mask)
	{
		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				bool invert = mask switch
				{
					0 => (x + y) % 2 == 0,
					1 => y % 2 == 0,
					2 => x % 3 == 0,
					3 => (x + y) % 3 == 0,
					4 => ((x / 3) + (y / 2)) % 2 == 0,
					5 => ((x * y) % 2) + ((x * y) % 3) == 0,
					6 => (((x * y) % 2) + ((x * y) % 3)) % 2 == 0,
					_ => (((x + y) % 2) + ((x * y) % 3)) % 2 == 0,
				};

				if (invert && !function[y, x])
				{
					modules[y, x] = !modules[y, x];
				}
			}
		}
	}

	/// <summary>
	/// Works out a mask's penalty by ISO/IEC 18004's four rules: runs of five or more alike, 2 × 2 blocks alike,
	/// patterns like a finder's with four light modules beside them, and dark modules far from half.
	/// </summary>
	private static int Penalty(bool[,] modules, int size)
	{
		int penalty = 0;
		int dark = 0;

		for (int line = 0; line < 2; line++)
		{
			for (int a = 0; a < size; a++)
			{
				int run = 0;
				bool colour = false;

				for (int b = 0; b < size; b++)
				{
					bool module = line == 0 ? modules[a, b] : modules[b, a];

					if (b > 0 && module == colour)
					{
						run++;
					}
					else
					{
						penalty += run >= 5 ? run - 2 : 0;
						run = 1;
						colour = module;
					}

					if (QrEncoder.IsFinderLike(modules, size, line == 0, a, b))
					{
						penalty += 40;
					}
				}

				penalty += run >= 5 ? run - 2 : 0;
			}
		}

		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				dark += modules[y, x] ? 1 : 0;

				if (x < size - 1 && y < size - 1 && modules[y, x] == modules[y, x + 1] && modules[y, x] == modules[y + 1, x] && modules[y, x] == modules[y + 1, x + 1])
				{
					penalty += 3;
				}
			}
		}

		int total = size * size;
		int k = (int)Math.Ceiling(Math.Abs((dark * 20.0) - (total * 10.0)) / total) - 1;

		return penalty + (Math.Max(0, k) * 10);
	}

	/// <summary>
	/// Gets whether 1:1:3:1:1 dark and light modules start at a place along a row or column, with four light modules
	/// before or after them; beyond the symbol counts as light.
	/// </summary>
	private static bool IsFinderLike(bool[,] modules, int size, bool row, int line, int start)
	{
		bool at(int index)
		{
			return index >= 0 && index < size && (row ? modules[line, index] : modules[index, line]);
		}

		if (start + 7 > size)
		{
			return false;
		}

		bool[] pattern = [true, false, true, true, true, false, true];

		for (int index = 0; index < 7; index++)
		{
			if (at(start + index) != pattern[index])
			{
				return false;
			}
		}

		bool lightBefore = !at(start - 1) && !at(start - 2) && !at(start - 3) && !at(start - 4);
		bool lightAfter = !at(start + 7) && !at(start + 8) && !at(start + 9) && !at(start + 10);

		return lightBefore || lightAfter;
	}
}
