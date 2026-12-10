using System.Globalization;

namespace Latiprimere.Documents.Barcodes;

/// <summary>
/// Encodes linear barcodes as bars and spaces (ADR 0078, D8): Code 128 with the code sets switched for the shortest
/// symbol, Code 39, EAN-13, EAN-8, UPC-A and Interleaved 2 of 5. The data is checked before it gets here.
/// </summary>
internal static class LinearEncoder
{
	/// <summary>Code 128's patterns, each six widths summing to 11 modules, by value; 106 is the stop's seven.</summary>
	private static readonly string[] Code128Patterns =
	[
		"212222", "222122", "222221", "121223", "121322", "131222", "122213", "122312", "132212", "221213",
		"221312", "231212", "112232", "122132", "122231", "113222", "123122", "123221", "223211", "221132",
		"221231", "213212", "223112", "312131", "311222", "321122", "321221", "312212", "322112", "322211",
		"212123", "212321", "232121", "111323", "131123", "131321", "112313", "132113", "132311", "211313",
		"231113", "231311", "112133", "112331", "132131", "113123", "113321", "133121", "313121", "211331",
		"231131", "213113", "213311", "213131", "311123", "311321", "331121", "312113", "312311", "332111",
		"314111", "221411", "431111", "111224", "111422", "121124", "121421", "141122", "141221", "112214",
		"112412", "122114", "122411", "142112", "142211", "241211", "221114", "413111", "241112", "134111",
		"111242", "121142", "121241", "114212", "124112", "124211", "411212", "421112", "421211", "212141",
		"214121", "412121", "111143", "111341", "131141", "114113", "114311", "411113", "411311", "113141",
		"114131", "311141", "411131", "211412", "211214", "211232", "2331112",
	];

	/// <summary>Code 39's characters, in the order of <see cref="Code39Patterns"/>.</summary>
	private const string Code39Characters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-. $/+%*";

	/// <summary>Code 39's patterns: nine elements, a bar first, each bit 1 for a wide one, the first the most
	/// significant.</summary>
	private static readonly int[] Code39Patterns =
	[
		0x034, 0x121, 0x061, 0x160, 0x031, 0x130, 0x070, 0x025, 0x124, 0x064,
		0x109, 0x049, 0x148, 0x019, 0x118, 0x058, 0x00D, 0x10C, 0x04C, 0x01C,
		0x103, 0x043, 0x142, 0x013, 0x112, 0x052, 0x007, 0x106, 0x046, 0x016,
		0x181, 0x0C1, 0x1C0, 0x091, 0x190, 0x0D0, 0x085, 0x184, 0x0C4, 0x0A8,
		0x0A2, 0x08A, 0x02A, 0x094,
	];

	/// <summary>The EAN and UPC left-hand odd-parity (L) digits, seven modules each, from the left.</summary>
	private static readonly string[] EanLeftOdd = ["0001101", "0011001", "0010011", "0111101", "0100011", "0110001", "0101111", "0111011", "0110111", "0001011"];

	/// <summary>Which of EAN-13's first six digits are even parity (G), by its leading digit.</summary>
	private static readonly string[] EanParity = ["LLLLLL", "LLGLGG", "LLGGLG", "LLGGGL", "LGLLGG", "LGGLLG", "LGGGLL", "LGLGLG", "LGLGGL", "LGGLGL"];

	/// <summary>Interleaved 2 of 5's digits: five elements, W for a wide one.</summary>
	private static readonly string[] ItfPatterns = ["NNWWN", "WNNNW", "NWNNW", "WWNNN", "NNWNW", "WNWNN", "NWWNN", "NNNWW", "WNNWN", "NWNWN"];

	/// <summary>How many modules a wide element of Code 39 and Interleaved 2 of 5 is, three times a narrow one.</summary>
	private const int Wide = 3;

	/// <summary>
	/// Encodes Code 128, switching between code sets B and C for the fewest symbol characters.
	/// </summary>
	/// <param name="data">Printable ASCII.</param>
	/// <returns>The symbol, with 10 modules of quiet zone each side.</returns>
	public static BarcodeSymbol Code128(string data)
	{
		List<int> values = LinearEncoder.Code128Values(data);
		int checksum = values[0];

		for (int index = 1; index < values.Count; index++)
		{
			checksum += values[index] * index;
		}

		values.Add(checksum % 103);
		values.Add(106);

		return BarcodeSymbol.Linear(values.SelectMany(value => LinearEncoder.Code128Patterns[value].Select(width => width - '0')), 10, 10, data);
	}

	/// <summary>
	/// Encodes Code 39, between its start and stop characters, with a narrow space between characters.
	/// </summary>
	/// <param name="data">Code 39's characters.</param>
	/// <returns>The symbol, with 10 modules of quiet zone each side.</returns>
	public static BarcodeSymbol Code39(string data)
	{
		List<int> widths = new List<int>();

		foreach (char character in "*" + data + "*")
		{
			int pattern = LinearEncoder.Code39Patterns[LinearEncoder.Code39Characters.IndexOf(character, StringComparison.Ordinal)];

			if (widths.Count > 0)
			{
				widths.Add(1);
			}

			for (int element = 8; element >= 0; element--)
			{
				widths.Add((pattern >> element & 1) == 1 ? LinearEncoder.Wide : 1);
			}
		}

		return BarcodeSymbol.Linear(widths, 10, 10, data);
	}

	/// <summary>
	/// Encodes EAN-13.
	/// </summary>
	/// <param name="digits">Its 12 digits, without the check digit.</param>
	/// <returns>The symbol, with 11 modules of quiet zone on the left and 7 on the right.</returns>
	public static BarcodeSymbol Ean13(string digits)
	{
		string full = digits + LinearEncoder.CheckDigit(digits);
		string parity = LinearEncoder.EanParity[full[0] - '0'];
		string modules = "101";

		for (int index = 1; index <= 6; index++)
		{
			modules += LinearEncoder.LeftDigit(full[index], parity[index - 1] == 'G');
		}

		modules += "01010";

		for (int index = 7; index <= 12; index++)
		{
			modules += LinearEncoder.RightDigit(full[index]);
		}

		return LinearEncoder.FromModules(modules + "101", 11, 7, full);
	}

	/// <summary>
	/// Encodes EAN-8.
	/// </summary>
	/// <param name="digits">Its 7 digits, without the check digit.</param>
	/// <returns>The symbol, with 7 modules of quiet zone each side.</returns>
	public static BarcodeSymbol Ean8(string digits)
	{
		string full = digits + LinearEncoder.CheckDigit(digits);
		string modules = "101" + string.Concat(full[..4].Select(digit => LinearEncoder.LeftDigit(digit, false)))
			+ "01010" + string.Concat(full[4..].Select(LinearEncoder.RightDigit)) + "101";

		return LinearEncoder.FromModules(modules, 7, 7, full);
	}

	/// <summary>
	/// Encodes UPC-A, which is EAN-13 with a leading zero.
	/// </summary>
	/// <param name="digits">Its 11 digits, without the check digit.</param>
	/// <returns>The symbol, with 9 modules of quiet zone each side.</returns>
	public static BarcodeSymbol UpcA(string digits)
	{
		BarcodeSymbol ean = LinearEncoder.Ean13("0" + digits);

		return ean with { QuietZone = (9, 0, 9, 0), Text = ean.Text![1..] };
	}

	/// <summary>
	/// Encodes Interleaved 2 of 5: digits in pairs, the first in the bars and the second in the spaces.
	/// </summary>
	/// <param name="data">An even number of digits.</param>
	/// <returns>The symbol, with 10 modules of quiet zone each side.</returns>
	public static BarcodeSymbol Interleaved2Of5(string data)
	{
		List<int> widths = [1, 1, 1, 1];

		for (int index = 0; index < data.Length; index += 2)
		{
			string bars = LinearEncoder.ItfPatterns[data[index] - '0'];
			string spaces = LinearEncoder.ItfPatterns[data[index + 1] - '0'];

			for (int element = 0; element < 5; element++)
			{
				widths.Add(bars[element] == 'W' ? LinearEncoder.Wide : 1);
				widths.Add(spaces[element] == 'W' ? LinearEncoder.Wide : 1);
			}
		}

		widths.AddRange([LinearEncoder.Wide, 1, 1]);

		return BarcodeSymbol.Linear(widths, 10, 10, data);
	}

	/// <summary>
	/// Chooses Code 128's symbol values: a start character, then each character in code set B, or each pair of digits
	/// in code set C, switching where it saves characters.
	/// </summary>
	private static List<int> Code128Values(string data)
	{
		const int setB = 0;
		const int setC = 1;
		int length = data.Length;

		// The fewest characters to encode the rest of the data, starting in each code set
		int[,] cost = new int[length + 1, 2];

		for (int index = length - 1; index >= 0; index--)
		{
			int inB = 1 + cost[index + 1, setB];
			int inC = LinearEncoder.IsDigitPair(data, index) ? 1 + cost[index + 2, setC] : int.MaxValue / 2;
			cost[index, setB] = Math.Min(inB, 1 + inC);
			cost[index, setC] = Math.Min(inC, 1 + inB);
		}

		int set = LinearEncoder.IsDigitPair(data, 0) && cost[0, setC] < cost[0, setB] ? setC : setB;
		List<int> values = [set == setC ? 105 : 104];

		for (int index = 0; index < length;)
		{
			bool pair = LinearEncoder.IsDigitPair(data, index);
			int inB = 1 + cost[index + 1, setB];
			int inC = pair ? 1 + cost[index + 2, setC] : int.MaxValue / 2;
			int stay = set == setB ? inB : inC;
			int other = set == setB ? inC : inB;

			if (other + 1 < stay)
			{
				values.Add(set == setB ? 99 : 100);
				set = 1 - set;
			}

			if (set == setC)
			{
				values.Add(int.Parse(data.AsSpan(index, 2), NumberStyles.None, CultureInfo.InvariantCulture));
				index += 2;
			}
			else
			{
				values.Add(data[index] - ' ');
				index++;
			}
		}

		return values;
	}

	/// <summary>
	/// Gets whether two digits start at a place in the data.
	/// </summary>
	private static bool IsDigitPair(string data, int index)
	{
		return index + 1 < data.Length && char.IsAsciiDigit(data[index]) && char.IsAsciiDigit(data[index + 1]);
	}

	/// <summary>
	/// Gets an EAN or UPC left-hand digit's modules: odd parity (L), or even parity (G), L's complement reversed.
	/// </summary>
	private static string LeftDigit(char digit, bool even)
	{
		string odd = LinearEncoder.EanLeftOdd[digit - '0'];

		return even ? new string(LinearEncoder.Complement(odd).Reverse().ToArray()) : odd;
	}

	/// <summary>
	/// Gets an EAN or UPC right-hand digit's modules: L's complement.
	/// </summary>
	private static string RightDigit(char digit)
	{
		return LinearEncoder.Complement(LinearEncoder.EanLeftOdd[digit - '0']);
	}

	/// <summary>
	/// Swaps dark and light modules.
	/// </summary>
	private static string Complement(string modules)
	{
		return new string(modules.Select(module => module == '1' ? '0' : '1').ToArray());
	}

	/// <summary>
	/// Works out a GS1 check digit.
	/// </summary>
	private static char CheckDigit(string digits)
	{
		return (char)('0' + Latiprimere.Documents.Commands.BarcodeData.CheckDigit(digits));
	}

	/// <summary>
	/// Makes a symbol from its modules as 1s and 0s.
	/// </summary>
	private static BarcodeSymbol FromModules(string modules, int quietLeft, int quietRight, string text)
	{
		return new BarcodeSymbol(modules.Length, 1, modules.Select(module => module == '1').ToArray(), 0, (quietLeft, 0, quietRight, 0), text);
	}
}
