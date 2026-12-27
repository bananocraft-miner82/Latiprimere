using System.Buffers.Binary;
using System.Text;
using Latiprimere.Documents.Fonts;
using Xunit;

namespace Latiprimere.Documents.Tests.Fonts;

/// <summary>
/// Fonts read as untrusted input (ADR 0089, D12): a damaged, truncated or hostile file is refused with an
/// <see cref="ArgumentException"/> naming it, never another exception or a hang, and a font that's read never throws
/// when it's used, nor when it's subset, its subset read back. And every font installed on the computer the tests run
/// on is read or refused the same way.
/// </summary>
public sealed class FontRobustnessTests
{
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GivenAFontCutShortAtEveryLengthWhenReadThenEachIsReadOrRefusedWithArgumentException(bool isCff)
	{
		// Arrange
		byte[] whole = FontRobustnessTests.BuildRichFont(isCff ? TestFontBuilder.Outlines.Cff : TestFontBuilder.Outlines.TrueType).Build();

		// Act and Assert
		for (int length = 0; length < whole.Length; length++)
		{
			FontRobustnessTests.ReadAndUse(whole[..length], $"cut at {length}");
		}
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GivenAFontWithBytesChangedAtRandomWhenReadThenEachIsReadOrRefusedWithArgumentException(bool isCff)
	{
		// Arrange — a fixed seed, so a failure can be repeated
		byte[] whole = FontRobustnessTests.BuildRichFont(isCff ? TestFontBuilder.Outlines.Cff : TestFontBuilder.Outlines.TrueType).Build();
		Random random = new Random(20261225);

		// Act and Assert
		for (int attempt = 0; attempt < 3000; attempt++)
		{
			byte[] damaged = (byte[])whole.Clone();
			int changes = random.Next(1, 8);

			for (int change = 0; change < changes; change++)
			{
				damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
			}

			FontRobustnessTests.ReadAndUse(damaged, $"attempt {attempt}");
		}
	}

	[Fact]
	public void GivenTheCffTableOfNotoSansScWithBytesChangedAtRandomWhenReadThenEachIsReadOrRefused()
	{
		// Arrange — changes only within the CFF table, past the header, so they reach its DICTs, subroutines and
		// charstrings, rather than refusing the file
		byte[] whole = TestFonts.ReadBytes("NotoSansSC-Subset.otf");
		(int start, int length) = FontRobustnessTests.FindTable(whole, "CFF ");
		Random random = new Random(122520);

		// Act and Assert
		for (int attempt = 0; attempt < 400; attempt++)
		{
			byte[] damaged = (byte[])whole.Clone();
			int changes = random.Next(1, 6);

			for (int change = 0; change < changes; change++)
			{
				damaged[start + random.Next(length)] = (byte)random.Next(256);
			}

			FontRobustnessTests.ReadAndUse(damaged, $"attempt {attempt}");
		}
	}

	[Fact]
	public void GivenACollectionWithBytesChangedAtRandomWhenEachFaceIsReadThenEachIsReadOrRefused()
	{
		// Arrange
		byte[] whole = TestFontBuilder.BuildCollection(FontRobustnessTests.BuildRichFont(), FontRobustnessTests.BuildRichFont());
		Random random = new Random(1225);

		// Act and Assert
		for (int attempt = 0; attempt < 500; attempt++)
		{
			byte[] damaged = (byte[])whole.Clone();
			damaged[random.Next(Math.Min(64, damaged.Length))] = (byte)random.Next(256);

			FontRobustnessTests.ReadAndUse(damaged, $"attempt {attempt}", index: attempt % 2);
		}
	}

	[Fact]
	public void GivenTheFontsInstalledOnThisComputerWhenReadThenEachIsReadOrRefusedWithArgumentException()
	{
		// Arrange — what a designer lists; none on a server without fonts, which passes trivially
		List<string> files = FontRobustnessTests.FindSystemFonts();
		int read = 0;
		List<string> refused = new List<string>();

		// Act and Assert
		foreach (string file in files)
		{
			byte[] data;

			try
			{
				data = File.ReadAllBytes(file);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				continue;
			}

			int faces = 1;

			for (int index = 0; index < faces; index++)
			{
				OpenTypeFont? font = FontRobustnessTests.ReadAndUse(data, file, index, refused);
				faces = font?.FaceCount ?? faces;
				read += font is null ? 0 : 1;
			}
		}

		// What was read and refused, in the test's output, to see what real fonts do
		TestContext.Current.TestOutputHelper?.WriteLine($"{files.Count} files, {read} faces read, {refused.Count} refused");
		refused.ForEach(reason => TestContext.Current.TestOutputHelper?.WriteLine(reason));

		Assert.True(files.Count == 0 || read > 0, "None of the computer's fonts could be read.");
	}

	/// <summary>
	/// Builds a font that uses every table the reader reads: both character map formats, OS/2, post, names, GPOS
	/// kerning of both formats through extensions, and a kern table.
	/// </summary>
	/// <param name="outlines">Its outlines: TrueType's, or CFF's, CID-keyed, with subroutines and hints.</param>
	/// <returns>The builder.</returns>
	private static TestFontBuilder BuildRichFont(TestFontBuilder.Outlines outlines = TestFontBuilder.Outlines.TrueType)
	{
		TestFontBuilder builder = new TestFontBuilder
		{
			CharacterMap = TestFontBuilder.CharacterMaps.Format4 | TestFontBuilder.CharacterMaps.Format12,
			KerningThroughExtensions = true,
			OutlineKind = outlines,
		};
		builder.Cff.IsCidKeyed = true;
		builder.Cff.CharStrings[3] = TestCffBuilder.Code(0, 50, 100, 50, "hstemhm", 10, 20, "hintmask");
		builder.Cff.CharStrings[3] = [.. builder.Cff.CharStrings[3], 0xC0, .. TestCffBuilder.Code(0, 0, "rmoveto", 100, 200, 300, 400, 500, 600, "rrcurveto", "endchar")];
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		ushort c = builder.Add('C', 650);
		builder.Add('B', 640);
		builder.Add(0x20000, 1000);
		builder.MacNames[4] = "Mac";
		TestFontBuilder.PairSubtable pairs = new TestFontBuilder.PairSubtable();
		pairs.Pairs.Add((a, v, -50));
		TestFontBuilder.PairSubtable classes = new TestFontBuilder.PairSubtable { IsClassBased = true };
		classes.FirstClasses[v] = 1;
		classes.SecondClasses[a] = 1;
		classes.ClassValues[(1, 1)] = -40;
		builder.KerningLookups.Add([pairs, classes]);
		builder.KernTablePairs.Add((c, a, -10));

		return builder;
	}

	/// <summary>
	/// Reads a font and uses everything it offers, checking that only an <see cref="ArgumentException"/> can be
	/// thrown, and only while reading.
	/// </summary>
	/// <param name="data">The file.</param>
	/// <param name="what">What it is, for a failure's message.</param>
	/// <param name="index">The face to read.</param>
	/// <param name="refusals">Where a refusal's message is added, if anywhere.</param>
	/// <returns>The font, or <see langword="null"/> if it was refused.</returns>
	private static OpenTypeFont? ReadAndUse(byte[] data, string what, int index = 0, List<string>? refusals = null)
	{
		OpenTypeFont font;

		try
		{
			font = OpenTypeFont.Read(data, index, Path.GetFileName(what));
		}
		catch (ArgumentException exception)
		{
			Assert.False(string.IsNullOrWhiteSpace(exception.Message), what);
			refusals?.Add($"{what}: {exception.Message}");

			return null;
		}
		catch (Exception exception)
		{
			Assert.Fail($"{what}: {exception.GetType().Name}: {exception}");

			return null;
		}

		try
		{
			_ = font.Name;
			_ = font.GetEmbeddingRefusal();
			int[] characters = [0, 'A', 'B', 'C', 'V', 0x20000, 0xFFFF, 0x10FFFF, 0x3042];
			List<ushort> glyphs = new List<ushort> { 0, 1, 2, 3, (ushort)(font.GlyphCount - 1), (ushort)font.GlyphCount, ushort.MaxValue };
			List<ushort> used = [0];

			foreach (int character in characters)
			{
				if (font.TryEncode(new Rune(character), out ushort code) && !used.Contains(code))
				{
					used.Add(code);
				}

				glyphs.Add(code);
			}

			// A PDF embeds the glyphs the characters it showed were encoded as, and its reader must be able to read them
			PdfFontProgram program = font.CreateProgram(used);

			if (font.Cff is not null)
			{
				CffFont subset = CffFont.Read(new FontTable("CFF ", program.Data, 0, program.Data.Length), ushort.MaxValue);
				Assert.True(subset.GlyphCount >= used.Count, what);
				Assert.All(Enumerable.Range(0, used.Count), glyph => Assert.True(subset.IsUsable((ushort)glyph), what));
			}
			else
			{
				OpenTypeFont subset = OpenTypeFont.Read(program.Data, 0, "subset of " + what);
				Assert.True(subset.GlyphCount >= used.Count, what);
			}

			foreach (ushort first in glyphs)
			{
				_ = font.GetAdvance(first);
				_ = font.Glyphs?.GetBounds(first);
				_ = font.Cff?.GetBounds(first);

				foreach (ushort second in glyphs)
				{
					_ = font.GetKerning(first, second);
				}
			}

			Assert.True(double.IsFinite(font.Ascender) && double.IsFinite(font.Descender) && double.IsFinite(font.CapHeight), what);
		}
		catch (Exception exception)
		{
			Assert.Fail($"{what}: read, then {exception.GetType().Name} when used: {exception}");
		}

		return font;
	}

	/// <summary>
	/// Finds a table in a font file.
	/// </summary>
	/// <param name="font">The file.</param>
	/// <param name="tag">The table's tag.</param>
	/// <returns>Where it starts, and its length.</returns>
	private static (int Start, int Length) FindTable(byte[] font, string tag)
	{
		int tables = (font[4] << 8) | font[5];

		for (int record = 12; record < 12 + (16 * tables); record += 16)
		{
			if (Encoding.ASCII.GetString(font, record, 4) == tag)
			{
				return ((int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(record + 8)), (int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(record + 12)));
			}
		}

		throw new ArgumentException(tag, nameof(tag));
	}

	/// <summary>
	/// Finds the font files in the folders each system installs them in.
	/// </summary>
	/// <returns>Their paths.</returns>
	private static List<string> FindSystemFonts()
	{
		string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		string[] folders = OperatingSystem.IsWindows()
			? [Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts")]
			: OperatingSystem.IsMacOS()
				? ["/System/Library/Fonts", "/Library/Fonts", Path.Combine(home, "Library", "Fonts")]
				: ["/usr/share/fonts", "/usr/local/share/fonts", Path.Combine(home, ".local", "share", "fonts"), Path.Combine(home, ".fonts")];
		string[] extensions = [".ttf", ".otf", ".ttc", ".otc"];

		return folders.Where(Directory.Exists)
			.SelectMany(folder => Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
			.Where(file => extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
			.ToList();
	}
}
