namespace Latiprimere.Documents.Barcodes;

/// <summary>
/// Arithmetic in GF(256), for the Reed-Solomon codes of QR codes and Data Matrix, which differ in the field's
/// polynomial and in the generator's first root.
/// </summary>
internal sealed class GaloisField
{
	/// <summary>QR code's field: x⁸ + x⁴ + x³ + x² + 1 (ISO/IEC 18004).</summary>
	public static readonly GaloisField Qr = new GaloisField(0x11D);

	/// <summary>Data Matrix's field: x⁸ + x⁵ + x³ + x² + 1 (ISO/IEC 16022).</summary>
	public static readonly GaloisField DataMatrix = new GaloisField(0x12D);

	/// <summary>α to each power, twice over, so a sum of two logarithms needs no reducing.</summary>
	private readonly int[] exponents = new int[512];

	/// <summary>Each element's logarithm.</summary>
	private readonly int[] logarithms = new int[256];

	/// <summary>
	/// Initialises a new instance of the <see cref="GaloisField"/> class.
	/// </summary>
	/// <param name="polynomial">The field's primitive polynomial.</param>
	private GaloisField(int polynomial)
	{
		int value = 1;

		for (int power = 0; power < 255; power++)
		{
			this.exponents[power] = value;
			this.exponents[power + 255] = value;
			this.logarithms[value] = power;
			value <<= 1;

			if ((value & 0x100) != 0)
			{
				value ^= polynomial;
			}
		}
	}

	/// <summary>
	/// Multiplies two elements.
	/// </summary>
	/// <param name="left">One.</param>
	/// <param name="right">The other.</param>
	/// <returns>The product.</returns>
	public int Multiply(int left, int right)
	{
		return left == 0 || right == 0 ? 0 : this.exponents[this.logarithms[left] + this.logarithms[right]];
	}

	/// <summary>
	/// Works out the error correction codewords for data: the remainder of the data, shifted up, divided by the
	/// generator whose roots are α to the powers from <paramref name="firstRoot"/> on.
	/// </summary>
	/// <param name="data">The data codewords.</param>
	/// <param name="count">How many error correction codewords.</param>
	/// <param name="firstRoot">The power of α of the generator's first root: 0 for QR codes, 1 for Data Matrix.</param>
	/// <returns>The error correction codewords.</returns>
	public byte[] Remainder(ReadOnlySpan<byte> data, int count, int firstRoot)
	{
		int[] generator = new int[count + 1];
		generator[0] = 1;

		for (int root = 0; root < count; root++)
		{
			int value = this.exponents[(firstRoot + root) % 255];

			for (int index = root + 1; index >= 1; index--)
			{
				generator[index] ^= this.Multiply(generator[index - 1], value);
			}
		}

		byte[] remainder = new byte[count];

		foreach (byte codeword in data)
		{
			int factor = codeword ^ remainder[0];
			Array.Copy(remainder, 1, remainder, 0, count - 1);
			remainder[count - 1] = 0;

			for (int index = 0; index < count; index++)
			{
				remainder[index] ^= (byte)this.Multiply(generator[index + 1], factor);
			}
		}

		return remainder;
	}
}
