using System.Text;

namespace Latiprimere.Documents.Barcodes;

/// <summary>
/// Encodes Data Matrix, ECC 200, in its square sizes from 10 × 10 to 144 × 144 (ISO/IEC 16022; ADR 0078, D8): the
/// data in ASCII encodation, digits in pairs and bytes above 127 shifted, the smallest size that holds it, the
/// Reed-Solomon blocks interleaved, and the modules placed as the standard's annex places them. Data beyond ASCII is
/// declared UTF-8 by an ECI, so a reader doesn't take its bytes as Latin-1.
/// </summary>
internal static class DataMatrixEncoder
{
	/// <summary>The square sizes: modules a side, data regions a side, data codewords, error correction codewords
	/// and interleaved blocks.</summary>
	private static readonly (int Size, int Regions, int Data, int Ecc, int Blocks)[] Sizes =
	[
		(10, 1, 3, 5, 1), (12, 1, 5, 7, 1), (14, 1, 8, 10, 1), (16, 1, 12, 12, 1), (18, 1, 18, 14, 1),
		(20, 1, 22, 18, 1), (22, 1, 30, 20, 1), (24, 1, 36, 24, 1), (26, 1, 44, 28, 1), (32, 2, 62, 36, 1),
		(36, 2, 86, 42, 1), (40, 2, 114, 48, 1), (44, 2, 144, 56, 1), (48, 2, 174, 68, 1), (52, 2, 204, 84, 2),
		(64, 4, 280, 112, 2), (72, 4, 368, 144, 4), (80, 4, 456, 192, 4), (88, 4, 576, 224, 4), (96, 4, 696, 272, 4),
		(104, 4, 816, 336, 6), (120, 6, 1050, 408, 6), (132, 6, 1304, 496, 8), (144, 6, 1558, 620, 10),
	];

	/// <summary>
	/// Gets the most data codewords the largest symbol holds.
	/// </summary>
	public static int MaxCodewords
	{
		get
		{
			return DataMatrixEncoder.Sizes[^1].Data;
		}
	}

	/// <summary>
	/// Encodes data as ASCII encodation's codewords.
	/// </summary>
	/// <param name="data">The data, as UTF-8.</param>
	/// <returns>The codewords.</returns>
	public static List<byte> Codewords(string data)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(data);
		List<byte> codewords = new List<byte>(bytes.Length + 2);

		if (bytes.Any(value => value > 127))
		{
			// ECI 26, UTF-8: the ECI codeword, then the ECI's number plus 1
			codewords.Add(241);
			codewords.Add(27);
		}

		for (int index = 0; index < bytes.Length; index++)
		{
			byte value = bytes[index];

			if (index + 1 < bytes.Length && char.IsAsciiDigit((char)value) && char.IsAsciiDigit((char)bytes[index + 1]))
			{
				codewords.Add((byte)(130 + ((value - '0') * 10) + (bytes[index + 1] - '0')));
				index++;
			}
			else if (value < 128)
			{
				codewords.Add((byte)(value + 1));
			}
			else
			{
				codewords.Add(235);
				codewords.Add((byte)(value - 127));
			}
		}

		return codewords;
	}

	/// <summary>
	/// Encodes data as a Data Matrix symbol.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <returns>The symbol, with 1 module of quiet zone each side, or <see langword="null"/> if no size holds the
	/// data.</returns>
	public static BarcodeSymbol? Encode(string data)
	{
		List<byte> codewords = DataMatrixEncoder.Codewords(data);
		int choice = Array.FindIndex(DataMatrixEncoder.Sizes, size => size.Data >= codewords.Count);

		if (choice < 0)
		{
			return null;
		}

		(int size, int regions, int dataCount, int eccCount, int blocks) = DataMatrixEncoder.Sizes[choice];

		// Pad: 129, then 129 scrambled by each pad's position
		for (int first = 1; codewords.Count < dataCount; first = 0)
		{
			int position = codewords.Count + 1;
			int pad = 129 + (((149 * position) % 253) + 1);
			codewords.Add((byte)(first == 1 ? 129 : pad > 254 ? pad - 254 : pad));
		}

		// Each block takes every blocks-th data codeword, and its error correction codewords go back the same way
		byte[] all = new byte[dataCount + eccCount];
		codewords.CopyTo(all);
		int eccPerBlock = eccCount / blocks;

		for (int block = 0; block < blocks; block++)
		{
			List<byte> part = new List<byte>();

			for (int index = block; index < dataCount; index += blocks)
			{
				part.Add(codewords[index]);
			}

			byte[] ecc = GaloisField.DataMatrix.Remainder(part.ToArray(), eccPerBlock, 1);

			for (int index = 0; index < eccPerBlock; index++)
			{
				all[dataCount + block + (index * blocks)] = ecc[index];
			}
		}

		int regionSize = (size / regions) - 2;
		bool[,] placed = DataMatrixEncoder.Place(all, regionSize * regions, regionSize * regions);

		return DataMatrixEncoder.Draw(placed, size, regions, regionSize);
	}

	/// <summary>
	/// Places the codewords' bits in the mapping matrix, eight to a codeword in the standard's shape, walking the
	/// matrix diagonally with its four corner cases (ISO/IEC 16022, annex F).
	/// </summary>
	private static bool[,] Place(byte[] codewords, int rows, int columns)
	{
		bool[,] modules = new bool[rows, columns];
		bool[,] assigned = new bool[rows, columns];
		int position = 0;

		void placeModule(int row, int column, int codeword, int bit)
		{
			if (row < 0)
			{
				row += rows;
				column += 4 - ((rows + 4) % 8);
			}

			if (column < 0)
			{
				column += columns;
				row += 4 - ((columns + 4) % 8);
			}

			modules[row, column] = ((codewords[codeword] >> (8 - bit)) & 1) != 0;
			assigned[row, column] = true;
		}

		void utah(int row, int column, int codeword)
		{
			placeModule(row - 2, column - 2, codeword, 1);
			placeModule(row - 2, column - 1, codeword, 2);
			placeModule(row - 1, column - 2, codeword, 3);
			placeModule(row - 1, column - 1, codeword, 4);
			placeModule(row - 1, column, codeword, 5);
			placeModule(row, column - 2, codeword, 6);
			placeModule(row, column - 1, codeword, 7);
			placeModule(row, column, codeword, 8);
		}

		void corner(int codeword, (int Row, int Column)[] places)
		{
			for (int bit = 0; bit < 8; bit++)
			{
				placeModule(places[bit].Row, places[bit].Column, codeword, bit + 1);
			}
		}

		int r = 4;
		int c = 0;

		do
		{
			if (r == rows && c == 0)
			{
				corner(position++, [(rows - 1, 0), (rows - 1, 1), (rows - 1, 2), (0, columns - 2), (0, columns - 1), (1, columns - 1), (2, columns - 1), (3, columns - 1)]);
			}

			if (r == rows - 2 && c == 0 && columns % 4 != 0)
			{
				corner(position++, [(rows - 3, 0), (rows - 2, 0), (rows - 1, 0), (0, columns - 4), (0, columns - 3), (0, columns - 2), (0, columns - 1), (1, columns - 1)]);
			}

			if (r == rows - 2 && c == 0 && columns % 8 == 4)
			{
				corner(position++, [(rows - 3, 0), (rows - 2, 0), (rows - 1, 0), (0, columns - 2), (0, columns - 1), (1, columns - 1), (2, columns - 1), (3, columns - 1)]);
			}

			if (r == rows + 4 && c == 2 && columns % 8 == 0)
			{
				corner(position++, [(rows - 1, 0), (rows - 1, columns - 1), (0, columns - 3), (0, columns - 2), (0, columns - 1), (1, columns - 3), (1, columns - 2), (1, columns - 1)]);
			}

			// Up and to the right
			do
			{
				if (r < rows && c >= 0 && !assigned[r, c])
				{
					utah(r, c, position++);
				}

				r -= 2;
				c += 2;
			}
			while (r >= 0 && c < columns);

			r++;
			c += 3;

			// Down and to the left
			do
			{
				if (r >= 0 && c < columns && !assigned[r, c])
				{
					utah(r, c, position++);
				}

				r += 2;
				c -= 2;
			}
			while (r < rows && c >= 0);

			r += 3;
			c++;
		}
		while (r < rows || c < columns);

		// The bottom right corner, where no codeword reaches in some sizes, has a fixed pattern
		if (!assigned[rows - 1, columns - 1])
		{
			modules[rows - 1, columns - 1] = true;
			modules[rows - 2, columns - 2] = true;
		}

		return modules;
	}

	/// <summary>
	/// Draws the symbol: each data region inside its solid left and bottom edges and its alternating top and right
	/// edges.
	/// </summary>
	private static BarcodeSymbol Draw(bool[,] placed, int size, int regions, int regionSize)
	{
		bool[] modules = new bool[size * size];
		int block = regionSize + 2;

		for (int row = 0; row < size; row++)
		{
			for (int column = 0; column < size; column++)
			{
				int inRow = row % block;
				int inColumn = column % block;
				bool dark;

				if (inColumn == 0 || inRow == block - 1)
				{
					dark = true;
				}
				else if (inRow == 0)
				{
					dark = inColumn % 2 == 0;
				}
				else if (inColumn == block - 1)
				{
					dark = inRow % 2 == 1;
				}
				else
				{
					dark = placed[((row / block) * regionSize) + inRow - 1, ((column / block) * regionSize) + inColumn - 1];
				}

				modules[(row * size) + column] = dark;
			}
		}

		return new BarcodeSymbol(size, size, modules, 1, (1, 1, 1, 1), null);
	}
}
