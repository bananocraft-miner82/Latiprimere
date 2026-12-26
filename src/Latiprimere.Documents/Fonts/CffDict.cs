namespace Latiprimere.Documents.Fonts;

/// <summary>
/// A CFF DICT: operators, each after its operands (Adobe's technical note 5176, 4). Each entry keeps its bytes, so a
/// subset can copy the entries it doesn't change as the font has them.
/// </summary>
internal sealed class CffDict
{
	private readonly List<Entry> entries;

	/// <summary>
	/// Initialises a new instance of the <see cref="CffDict"/> class.
	/// </summary>
	/// <param name="entries">Its entries.</param>
	private CffDict(List<Entry> entries)
	{
		this.entries = entries;
	}

	/// <summary>Gets its entries, in order.</summary>
	public IReadOnlyList<Entry> Entries
	{
		get
		{
			return this.entries;
		}
	}

	/// <summary>
	/// Reads a DICT.
	/// </summary>
	/// <param name="data">Its bytes.</param>
	/// <returns>The DICT.</returns>
	/// <exception cref="FontFormatException">It's damaged.</exception>
	public static CffDict Read(FontTable data)
	{
		List<Entry> entries = new List<Entry>();
		List<double> operands = new List<double>();
		long start = 0;
		long at = 0;

		while (at < data.Length)
		{
			byte first = data.UInt8(at);

			if (first <= 21)
			{
				// An operator: one byte, or 12 and a second
				int operation = first == 12 ? 1200 + data.UInt8(at + 1) : first;
				at += first == 12 ? 2 : 1;
				entries.Add(new Entry(operation, operands.ToArray(), data.Slice(start, at - start)));
				operands.Clear();
				start = at;

				continue;
			}

			if (operands.Count >= FontLimits.MaxCharStringStack)
			{
				throw FontFormatException.Damaged(data.Tag);
			}

			(double value, long next) = CffDict.ReadOperand(data, at);
			operands.Add(value);
			at = next;
		}

		return operands.Count == 0 ? new CffDict(entries) : throw FontFormatException.Damaged(data.Tag);
	}

	/// <summary>
	/// Gets an operator's operands.
	/// </summary>
	/// <param name="operation">The operator: 0 to 21, or 1200 and the second byte of a two-byte one.</param>
	/// <returns>Its operands, or <see langword="null"/> if the DICT hasn't got it.</returns>
	public double[]? Get(int operation)
	{
		foreach (Entry entry in this.entries)
		{
			if (entry.Operation == operation)
			{
				return entry.Operands;
			}
		}

		return null;
	}

	/// <summary>
	/// Gets an operator's first operand as a whole number within a range, such as an offset.
	/// </summary>
	/// <param name="operation">The operator.</param>
	/// <param name="count">How many operands it must have.</param>
	/// <param name="index">Which.</param>
	/// <param name="maximum">The largest it may be.</param>
	/// <returns>The number, or <see langword="null"/> if the DICT hasn't got the operator.</returns>
	/// <exception cref="FontFormatException">It hasn't that many operands, or the number isn't whole, or is out of
	/// range.</exception>
	public int? GetInteger(int operation, int count, int index, long maximum)
	{
		double[]? operands = this.Get(operation);

		if (operands is null)
		{
			return null;
		}

		double value = operands.Length == count ? operands[index] : -1;

		return value >= 0 && value <= maximum && value == Math.Floor(value) ? (int)value : throw FontFormatException.Damaged("CFF ");
	}

	/// <summary>
	/// Reads an operand: an integer in one to five bytes, or a real number in nibbles.
	/// </summary>
	/// <param name="data">The DICT's bytes.</param>
	/// <param name="at">Where the operand starts.</param>
	/// <returns>Its value, and where the next starts.</returns>
	private static (double Value, long Next) ReadOperand(FontTable data, long at)
	{
		byte first = data.UInt8(at);

		switch (first)
		{
			case 28:
				return (data.Int16(at + 1), at + 3);

			case 29:
				return ((int)data.UInt32(at + 1), at + 5);

			case 30:
				return CffDict.ReadReal(data, at + 1);

			case >= 32 and <= 246:
				return (first - 139, at + 1);

			case >= 247 and <= 250:
				return (((first - 247) * 256) + data.UInt8(at + 1) + 108, at + 2);

			case >= 251 and <= 254:
				return ((-(first - 251) * 256) - data.UInt8(at + 1) - 108, at + 2);

			default:
				throw FontFormatException.Damaged(data.Tag);
		}
	}

	/// <summary>
	/// Reads a real number: nibbles of digits, a point, an exponent and a minus sign, ended by 0xF.
	/// </summary>
	/// <param name="data">The DICT's bytes.</param>
	/// <param name="at">Where its nibbles start.</param>
	/// <returns>Its value, and where the next operand starts.</returns>
	private static (double Value, long Next) ReadReal(FontTable data, long at)
	{
		System.Text.StringBuilder text = new System.Text.StringBuilder();

		while (true)
		{
			byte pair = data.UInt8(at++);

			foreach (int nibble in (int[])[pair >> 4, pair & 0x0F])
			{
				if (nibble == 0x0F)
				{
					return double.TryParse(text.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value) && double.IsFinite(value)
						? (value, at)
						: throw FontFormatException.Damaged(data.Tag);
				}

				text.Append(nibble switch
				{
					<= 9 => ((char)('0' + nibble)).ToString(),
					0x0A => ".",
					0x0B => "E",
					0x0C => "E-",
					0x0E => "-",
					_    => throw FontFormatException.Damaged(data.Tag)
				});

				if (text.Length > 64)
				{
					throw FontFormatException.Damaged(data.Tag);
				}
			}
		}
	}

	/// <summary>
	/// An entry of a DICT.
	/// </summary>
	/// <param name="Operation">Its operator: 0 to 21, or 1200 and the second byte of a two-byte one.</param>
	/// <param name="Operands">Its operands.</param>
	/// <param name="Bytes">Its bytes, operands and operator.</param>
	internal sealed record Entry(int Operation, double[] Operands, FontTable Bytes);
}
