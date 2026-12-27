namespace Latiprimere.Documents.Fonts;

/// <summary>
/// Runs a CFF glyph's Type 2 charstring (Adobe's technical note 5177), as a renderer would, to check it can be drawn,
/// to find its outline's bounds, and to find the subroutines it calls, which its subset keeps (ADR 0089, D4 and D12).
/// </summary>
/// <remarks>
/// <para>
/// A charstring that can't be drawn is refused: an operand stack past <see cref="FontLimits.MaxCharStringStack"/>,
/// subroutines nested past <see cref="FontLimits.MaxSubroutineDepth"/>, a subroutine the font hasn't got, an operator
/// without its operands, one Type 2 doesn't have, CFF2's, or <c>random</c>, whose subroutines can't be known, or more
/// than <see cref="FontLimits.MaxCharStringOperations"/> steps, so subroutines that call each other over and over can't
/// hang the reader.
/// </para>
/// <para>
/// <c>endchar</c>'s accented-character form, from Type 1's <c>seac</c>, is refused too: it names its glyphs by
/// Standard Encoding, which a CID-keyed font, as every subset is, can't. Fonts made since the 1990s don't use it.
/// </para>
/// </remarks>
internal sealed class CffCharString
{
	private readonly CffIndex globals;           // The global subroutines
	private readonly CffIndex? locals;           // The glyph's font dictionary's local subroutines, if any
	private readonly double[] stack = new double[FontLimits.MaxCharStringStack];
	private readonly double[] transient = new double[32]; // For put and get
	private readonly HashSet<int>? usedGlobals;  // The global subroutines called, numbered as stored, if wanted
	private readonly HashSet<int>? usedLocals;   // The local ones
	private int count;                            // Operands on the stack
	private int stems;                            // Stem hints declared, for hintmask's length
	private bool hasWidth;                        // Whether the first stack-clearing operator has come
	private bool hasEnded;                        // Whether endchar has come
	private int steps;                            // Numbers and operators run so far
	private double x;                             // The current point
	private double y;
	private double xMin = double.PositiveInfinity;
	private double yMin = double.PositiveInfinity;
	private double xMax = double.NegativeInfinity;
	private double yMax = double.NegativeInfinity;

	/// <summary>
	/// Initialises a new instance of the <see cref="CffCharString"/> class.
	/// </summary>
	/// <param name="globals">The global subroutines.</param>
	/// <param name="locals">The local subroutines, or <see langword="null"/>.</param>
	/// <param name="usedGlobals">Collects the global subroutines called, or <see langword="null"/>.</param>
	/// <param name="usedLocals">Collects the local ones, or <see langword="null"/>.</param>
	private CffCharString(CffIndex globals, CffIndex? locals, HashSet<int>? usedGlobals, HashSet<int>? usedLocals)
	{
		this.globals = globals;
		this.locals = locals;
		this.usedGlobals = usedGlobals;
		this.usedLocals = usedLocals;
	}

	/// <summary>
	/// Runs a charstring.
	/// </summary>
	/// <param name="charString">The glyph's charstring.</param>
	/// <param name="globals">The global subroutines.</param>
	/// <param name="locals">Its font dictionary's local subroutines, or <see langword="null"/>.</param>
	/// <param name="usedGlobals">Collects the global subroutines called, or <see langword="null"/>.</param>
	/// <param name="usedLocals">Collects the local ones, or <see langword="null"/>.</param>
	/// <returns>Whether it can be drawn, and its outline's bounds, or <see langword="null"/> for an empty glyph.</returns>
	public static (bool IsUsable, (double XMin, double YMin, double XMax, double YMax)? Bounds) Run(FontTable charString, CffIndex globals, CffIndex? locals, HashSet<int>? usedGlobals = null, HashSet<int>? usedLocals = null)
	{
		CffCharString runner = new CffCharString(globals, locals, usedGlobals, usedLocals);

		try
		{
			runner.Execute(charString, 0);
		}
		catch (FontFormatException)
		{
			return (false, null);
		}

		return (true, runner.xMin <= runner.xMax ? (runner.xMin, runner.yMin, runner.xMax, runner.yMax) : null);
	}

	/// <summary>
	/// Gets the bias added to a subroutine's number, which depends on how many there are (5177, 4.7).
	/// </summary>
	/// <param name="count">How many subroutines there are.</param>
	/// <returns>The bias.</returns>
	public static int Bias(int count)
	{
		return count < 1240 ? 107 : count < 33900 ? 1131 : 32768;
	}

	/// <summary>
	/// Makes the exception that refuses the charstring.
	/// </summary>
	/// <returns>The exception.</returns>
	private static FontFormatException Refuse()
	{
		return FontFormatException.Damaged("CFF ");
	}

	/// <summary>
	/// Runs a charstring or subroutine.
	/// </summary>
	/// <param name="code">Its bytes.</param>
	/// <param name="depth">How many subroutines deep it is.</param>
	/// <exception cref="FontFormatException">It can't be drawn.</exception>
	private void Execute(FontTable code, int depth)
	{
		long at = 0;

		while (at < code.Length && !this.hasEnded)
		{
			if (++this.steps > FontLimits.MaxCharStringOperations)
			{
				throw CffCharString.Refuse();
			}

			byte first = code.UInt8(at);

			if (first >= 32 || first == 28)
			{
				(double value, long next) = CffCharString.ReadNumber(code, at, first);
				this.Push(value);
				at = next;

				continue;
			}

			at++;

			switch (first)
			{
				case 1 or 3 or 18 or 23:
					// hstem, vstem, hstemhm, vstemhm: pairs, after a width if odd
					this.TakeWidth(this.count % 2 == 1);
					this.stems += this.count / 2;
					this.count = 0;
					break;

				case 19 or 20:
					// hintmask, cntrmask: any operands are vstems; then a bit for each stem, in whole bytes
					this.TakeWidth(this.count % 2 == 1);
					this.stems += this.count / 2;
					this.count = 0;
					at += (this.stems + 7) / 8;
					code.Require(0, at);
					break;

				case 21:
					this.TakeWidth(this.count > 2);
					this.Require(2);
					this.MoveTo(this.x + this.stack[0], this.y + this.stack[1]);
					break;

				case 22:
					this.TakeWidth(this.count > 1);
					this.Require(1);
					this.MoveTo(this.x + this.stack[0], this.y);
					break;

				case 4:
					this.TakeWidth(this.count > 1);
					this.Require(1);
					this.MoveTo(this.x, this.y + this.stack[0]);
					break;

				case 5:
					// rlineto: pairs
					this.RequirePairs(2, 0);

					for (int index = 0; index < this.count; index += 2)
					{
						this.LineTo(this.x + this.stack[index], this.y + this.stack[index + 1]);
					}

					this.count = 0;
					break;

				case 6 or 7:
					// hlineto, vlineto: alternating horizontal and vertical lines
					this.Require(1);

					for (int index = 0; index < this.count; index++)
					{
						bool horizontal = (index % 2 == 0) == (first == 6);
						this.LineTo(horizontal ? this.x + this.stack[index] : this.x, horizontal ? this.y : this.y + this.stack[index]);
					}

					this.count = 0;
					break;

				case 8:
					// rrcurveto: curves of six
					this.RequirePairs(6, 0);
					this.Curves(0, this.count);
					this.count = 0;
					break;

				case 24:
					// rcurveline: curves, then a line
					this.RequirePairs(6, 2);
					this.Curves(0, this.count - 2);
					this.LineTo(this.x + this.stack[this.count - 2], this.y + this.stack[this.count - 1]);
					this.count = 0;
					break;

				case 25:
					// rlinecurve: lines, then a curve
					this.RequirePairs(2, 6);

					for (int index = 0; index < this.count - 6; index += 2)
					{
						this.LineTo(this.x + this.stack[index], this.y + this.stack[index + 1]);
					}

					this.Curves(this.count - 6, this.count);
					this.count = 0;
					break;

				case 26 or 27:
					this.FlatCurves(vertical: first == 26);
					break;

				case 30 or 31:
					this.AlternatingCurves(startsHorizontal: first == 31);
					break;

				case 10 or 29:
					this.CallSubroutine(first == 29, depth);
					break;

				case 11:
					// return: back to the caller
					if (depth == 0)
					{
						throw CffCharString.Refuse();
					}

					return;

				case 14:
					// endchar, after a width if it has one; with four operands, seac's form, refused
					this.TakeWidth(this.count is 1 or 5);

					if (this.count != 0)
					{
						throw CffCharString.Refuse();
					}

					this.hasEnded = true;
					return;

				case 12:
					this.Escape(code.UInt8(at++));
					break;

				default:
					// Reserved, and CFF2's vsindex and blend
					throw CffCharString.Refuse();
			}
		}
	}

	/// <summary>
	/// Runs a two-byte operator: the flexes, and the arithmetic.
	/// </summary>
	/// <param name="second">Its second byte.</param>
	private void Escape(byte second)
	{
		switch (second)
		{
			case 35:
				// flex: two curves of six, and a depth
				this.Require(13);
				this.Curves(0, 12);
				this.count = 0;
				break;

			case 34:
				// hflex: dx1 dx2 dy2 dx3 dx4 dx5 dx6, the curves starting and ending at the same height
				this.Require(7);
				double start = this.y;
				this.Curve(this.stack[0], 0, this.stack[1], this.stack[2], this.stack[3], 0);
				this.Curve(this.stack[4], 0, this.stack[5], start - this.y, this.stack[6], 0);
				this.count = 0;
				break;

			case 36:
				// hflex1: dx1 dy1 dx2 dy2 dx3 dx4 dx5 dy5 dx6
				this.Require(9);
				double before = this.y;
				this.Curve(this.stack[0], this.stack[1], this.stack[2], this.stack[3], this.stack[4], 0);
				this.Curve(this.stack[5], 0, this.stack[6], this.stack[7], this.stack[8], before - (this.y + this.stack[7]));
				this.count = 0;
				break;

			case 37:
				this.Flex1();
				break;

			default:
				this.Arithmetic(second);
				break;
		}
	}

	/// <summary>
	/// Runs flex1: five control points and an end that's level with, or above, the start by whichever way moved most.
	/// </summary>
	private void Flex1()
	{
		this.Require(11);
		double startX = this.x;
		double startY = this.y;
		double dx = 0;
		double dy = 0;

		for (int index = 0; index < 10; index += 2)
		{
			dx += this.stack[index];
			dy += this.stack[index + 1];
		}

		this.Curve(this.stack[0], this.stack[1], this.stack[2], this.stack[3], this.stack[4], this.stack[5]);
		double lastX = Math.Abs(dx) > Math.Abs(dy) ? this.stack[10] : startX - (this.x + this.stack[6] + this.stack[8]);
		double lastY = Math.Abs(dx) > Math.Abs(dy) ? startY - (this.y + this.stack[7] + this.stack[9]) : this.stack[10];
		this.Curve(this.stack[6], this.stack[7], this.stack[8], this.stack[9], lastX, lastY);
		this.count = 0;
	}

	/// <summary>
	/// Runs an arithmetic or storage operator.
	/// </summary>
	/// <param name="second">Its second byte.</param>
	private void Arithmetic(byte second)
	{
		switch (second)
		{
			case 3 or 4 or 10 or 11 or 12 or 15 or 24 or 28:
				// and, or, add, sub, div, eq, mul, exch: two operands
				this.Require(2);
				double a = this.stack[this.count - 2];
				double b = this.stack[this.count - 1];
				this.count -= 2;

				if (second == 28)
				{
					this.Push(b);
					this.Push(a);

					break;
				}

				this.Push(second switch
				{
					3  => a != 0 && b != 0 ? 1 : 0,
					4  => a != 0 || b != 0 ? 1 : 0,
					10 => a + b,
					11 => a - b,
					12 => b != 0 ? a / b : throw CffCharString.Refuse(),
					15 => a == b ? 1 : 0,
					_  => a * b
				});
				break;

			case 5 or 9 or 14 or 18 or 26 or 27:
				// not, abs, neg, drop, sqrt, dup: one operand
				this.Require(1);
				double value = this.stack[--this.count];

				if (second == 27)
				{
					this.Push(value);
					this.Push(value);

					break;
				}

				if (second != 18)
				{
					this.Push(second switch
					{
						5  => value == 0 ? 1 : 0,
						9  => Math.Abs(value),
						14 => -value,
						_  => value >= 0 ? Math.Sqrt(value) : throw CffCharString.Refuse()
					});
				}

				break;

			case 20:
				// put: value, index
				this.Require(2);
				this.transient[this.TransientIndex(this.stack[this.count - 1])] = this.stack[this.count - 2];
				this.count -= 2;
				break;

			case 21:
				// get: index
				this.Require(1);
				this.stack[this.count - 1] = this.transient[this.TransientIndex(this.stack[this.count - 1])];
				break;

			case 22:
				// ifelse: s1 s2 v1 v2, s1 if v1 <= v2
				this.Require(4);
				double chosen = this.stack[this.count - 2] <= this.stack[this.count - 1] ? this.stack[this.count - 4] : this.stack[this.count - 3];
				this.count -= 4;
				this.Push(chosen);
				break;

			case 29:
				// index: copies the element that many below the top
				this.Require(1);
				int depth = (int)this.stack[--this.count];

				if (depth < 0)
				{
					depth = 0;
				}

				this.Require(depth + 1);
				this.Push(this.stack[this.count - 1 - depth]);
				break;

			case 30:
				this.Roll();
				break;

			default:
				// random, whose subroutines can't be known, and those Type 2 hasn't got
				throw CffCharString.Refuse();
		}
	}

	/// <summary>
	/// Runs roll: n elements turned by j.
	/// </summary>
	private void Roll()
	{
		this.Require(2);
		int shift = (int)this.stack[this.count - 1];
		int elements = (int)this.stack[this.count - 2];
		this.count -= 2;

		if (elements < 0 || elements > this.count)
		{
			throw CffCharString.Refuse();
		}

		if (elements == 0)
		{
			return;
		}

		double[] rolled = new double[elements];
		int first = this.count - elements;

		for (int index = 0; index < elements; index++)
		{
			rolled[(((index + shift) % elements) + elements) % elements] = this.stack[first + index];
		}

		rolled.CopyTo(this.stack, first);
	}

	/// <summary>
	/// Checks a put or get's index into the transient array.
	/// </summary>
	/// <param name="value">The index, as an operand.</param>
	/// <returns>The index.</returns>
	private int TransientIndex(double value)
	{
		return value >= 0 && value < this.transient.Length ? (int)value : throw CffCharString.Refuse();
	}

	/// <summary>
	/// Calls a subroutine: the number on top of the stack, with its bias.
	/// </summary>
	/// <param name="isGlobal">Whether it's a global subroutine.</param>
	/// <param name="depth">How deep the caller is.</param>
	private void CallSubroutine(bool isGlobal, int depth)
	{
		this.Require(1);
		CffIndex? subroutines = isGlobal ? this.globals : this.locals;

		if (subroutines is null || depth + 1 > FontLimits.MaxSubroutineDepth)
		{
			throw CffCharString.Refuse();
		}

		double number = this.stack[--this.count] + CffCharString.Bias(subroutines.Count);

		if (number < 0 || number >= subroutines.Count || number != Math.Floor(number))
		{
			throw CffCharString.Refuse();
		}

		_ = (isGlobal ? this.usedGlobals : this.usedLocals)?.Add((int)number);
		this.Execute(subroutines.Get((int)number), depth + 1);
	}

	/// <summary>
	/// Runs hhcurveto or vvcurveto: curves that start and end flat, after a first one's offset if the count is odd.
	/// </summary>
	/// <param name="vertical">Whether it's vvcurveto, whose curves start and end vertical.</param>
	private void FlatCurves(bool vertical)
	{
		int index = this.count % 4;

		if (index > 1 || this.count < 4)
		{
			throw CffCharString.Refuse();
		}

		double offset = index == 1 ? this.stack[0] : 0;

		for (; index < this.count; index += 4)
		{
			if (vertical)
			{
				this.Curve(offset, this.stack[index], this.stack[index + 1], this.stack[index + 2], 0, this.stack[index + 3]);
			}
			else
			{
				this.Curve(this.stack[index], offset, this.stack[index + 1], this.stack[index + 2], this.stack[index + 3], 0);
			}

			offset = 0;
		}

		this.count = 0;
	}

	/// <summary>
	/// Runs hvcurveto or vhcurveto: curves starting horizontal and vertical in turn, the last with an extra offset if
	/// the count is odd.
	/// </summary>
	/// <param name="startsHorizontal">Whether it's hvcurveto.</param>
	private void AlternatingCurves(bool startsHorizontal)
	{
		if (this.count < 4 || this.count % 4 > 1)
		{
			throw CffCharString.Refuse();
		}

		bool horizontal = startsHorizontal;

		for (int index = 0; index + 4 <= this.count; index += 4)
		{
			double last = index + 5 == this.count ? this.stack[index + 4] : 0;

			if (horizontal)
			{
				this.Curve(this.stack[index], 0, this.stack[index + 1], this.stack[index + 2], last, this.stack[index + 3]);
			}
			else
			{
				this.Curve(0, this.stack[index], this.stack[index + 1], this.stack[index + 2], this.stack[index + 3], last);
			}

			horizontal = !horizontal;
		}

		this.count = 0;
	}

	/// <summary>
	/// Draws curves of six operands each.
	/// </summary>
	/// <param name="from">The first operand.</param>
	/// <param name="to">After the last.</param>
	private void Curves(int from, int to)
	{
		for (int index = from; index + 6 <= to; index += 6)
		{
			this.Curve(this.stack[index], this.stack[index + 1], this.stack[index + 2], this.stack[index + 3], this.stack[index + 4], this.stack[index + 5]);
		}
	}

	/// <summary>
	/// Draws a curve by its three offsets, each from the point before.
	/// </summary>
	/// <param name="dx1">The first control point's x offset.</param>
	/// <param name="dy1">Its y offset.</param>
	/// <param name="dx2">The second's.</param>
	/// <param name="dy2">Its y offset.</param>
	/// <param name="dx3">The end's.</param>
	/// <param name="dy3">Its y offset.</param>
	private void Curve(double dx1, double dy1, double dx2, double dy2, double dx3, double dy3)
	{
		this.LineTo(this.x + dx1, this.y + dy1);
		this.LineTo(this.x + dx2, this.y + dy2);
		this.LineTo(this.x + dx3, this.y + dy3);
	}

	/// <summary>
	/// Moves the current point, starting a contour.
	/// </summary>
	/// <param name="toX">Its x.</param>
	/// <param name="toY">Its y.</param>
	private void MoveTo(double toX, double toY)
	{
		this.x = toX;
		this.y = toY;
		this.count = 0;
	}

	/// <summary>
	/// Moves the current point along a line, or to a curve's point, taking it into the bounds. The bounds take the
	/// control points too, so are as large as the curves' or a little larger.
	/// </summary>
	/// <param name="toX">Its x.</param>
	/// <param name="toY">Its y.</param>
	private void LineTo(double toX, double toY)
	{
		if (!double.IsFinite(toX) || !double.IsFinite(toY))
		{
			throw CffCharString.Refuse();
		}

		this.xMin = Math.Min(this.xMin, Math.Min(this.x, toX));
		this.xMax = Math.Max(this.xMax, Math.Max(this.x, toX));
		this.yMin = Math.Min(this.yMin, Math.Min(this.y, toY));
		this.yMax = Math.Max(this.yMax, Math.Max(this.y, toY));
		this.x = toX;
		this.y = toY;
	}

	/// <summary>
	/// Drops the width from the bottom of the stack, if the first stack-clearing operator has one.
	/// </summary>
	/// <param name="hasExtra">Whether the operator has one more operand than it takes.</param>
	private void TakeWidth(bool hasExtra)
	{
		if (!this.hasWidth && hasExtra)
		{
			Array.Copy(this.stack, 1, this.stack, 0, this.count - 1);
			this.count--;
		}

		this.hasWidth = true;
	}

	/// <summary>
	/// Pushes an operand.
	/// </summary>
	/// <param name="value">It.</param>
	private void Push(double value)
	{
		if (this.count >= this.stack.Length)
		{
			throw CffCharString.Refuse();
		}

		this.stack[this.count++] = value;
	}

	/// <summary>
	/// Checks the stack holds at least as many operands as an operator takes.
	/// </summary>
	/// <param name="needed">How many.</param>
	private void Require(int needed)
	{
		if (this.count < needed)
		{
			throw CffCharString.Refuse();
		}
	}

	/// <summary>
	/// Checks the stack holds one or more groups of operands, and some more after them.
	/// </summary>
	/// <param name="group">The size of each group.</param>
	/// <param name="extra">How many follow the groups.</param>
	private void RequirePairs(int group, int extra)
	{
		if (this.count < group + extra || (this.count - extra) % group != 0)
		{
			throw CffCharString.Refuse();
		}
	}

	/// <summary>
	/// Reads a number: an integer in one to three bytes, or a 16.16 fixed-point number after 255.
	/// </summary>
	/// <param name="code">The charstring.</param>
	/// <param name="at">Where it starts.</param>
	/// <param name="first">Its first byte.</param>
	/// <returns>Its value, and where the next byte is.</returns>
	private static (double Value, long Next) ReadNumber(FontTable code, long at, byte first)
	{
		return first switch
		{
			28                 => (code.Int16(at + 1), at + 3),
			<= 246             => (first - 139, at + 1),
			<= 250             => (((first - 247) * 256) + code.UInt8(at + 1) + 108, at + 2),
			<= 254             => ((-(first - 251) * 256) - code.UInt8(at + 1) - 108, at + 2),
			_                  => ((int)code.UInt32(at + 1) / 65536.0, at + 5)
		};
	}
}
