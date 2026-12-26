using Latiprimere.Documents.Fonts;

namespace Latiprimere.Documents.Designer.Fonts;

/// <summary>
/// The fonts installed on the computer, found in each system's font folders, as the font list offers them (ADR 0089,
/// D10). The library never looks for fonts itself, as a server's differ from machine to machine; the designer does,
/// in the background, so a large folder doesn't hold it up.
/// </summary>
internal static class SystemFonts
{
	/// <summary>The most a font's file may hold to be offered, as a document may embed: 64 MB.</summary>
	private const long MostBytes = 64L * 1024 * 1024;

	/// <summary>The search, once for the designer's life.</summary>
	private static readonly Lazy<Task<IReadOnlyList<FoundFamily>>> Search = new Lazy<Task<IReadOnlyList<FoundFamily>>>(() => Task.Run(() => SystemFonts.Find(SystemFonts.Folders())));

	/// <summary>
	/// Finds the computer's fonts in the background, the first time it's asked.
	/// </summary>
	/// <returns>The families, by name.</returns>
	public static Task<IReadOnlyList<FoundFamily>> FindAsync()
	{
		return SystemFonts.Search.Value;
	}

	/// <summary>
	/// Gives the folders fonts are installed in on this system: Windows's for all and for this person; macOS's
	/// system, computer and person's; and fontconfig's usual ones elsewhere.
	/// </summary>
	/// <returns>The folders.</returns>
	public static IReadOnlyList<string> Folders()
	{
		string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

		if (OperatingSystem.IsWindows())
		{
			return
			[
				Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
				Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts")
			];
		}

		if (OperatingSystem.IsMacOS())
		{
			return ["/System/Library/Fonts", "/Library/Fonts", Path.Combine(home, "Library", "Fonts")];
		}

		return ["/usr/share/fonts", "/usr/local/share/fonts", Path.Combine(home, ".local", "share", "fonts"), Path.Combine(home, ".fonts")];
	}

	/// <summary>
	/// Finds the fonts in folders and those in them, grouped into families by their names. A file that can't be read,
	/// or isn't a font a document can use, is left out; a face whose licence forbids embedding is kept, with why.
	/// The standard families' names are left out, as the list has them already.
	/// </summary>
	/// <param name="folders">The folders.</param>
	/// <returns>The families, by name.</returns>
	public static IReadOnlyList<FoundFamily> Find(IEnumerable<string> folders)
	{
		ArgumentNullException.ThrowIfNull(folders);

		EnumerationOptions options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive };
		List<FoundFace> faces = new List<FoundFace>();

		foreach (string folder in folders.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
		{
			foreach (string path in Directory.EnumerateFiles(folder, "*", options))
			{
				if (SystemFonts.IsFontFile(path))
				{
					faces.AddRange(SystemFonts.Read(path));
				}
			}
		}

		string[] standard = ["Helvetica", "Times", "Courier", "Symbol", "ZapfDingbats"];

		return faces
			.Where(face => !standard.Contains(face.Family, StringComparer.OrdinalIgnoreCase))
			.GroupBy(face => face.Family, StringComparer.OrdinalIgnoreCase)
			.Select(group => new FoundFamily(group.First().Family, group.ToList()))
			.OrderBy(family => family.Name, StringComparer.CurrentCultureIgnoreCase)
			.ToList();
	}

	/// <summary>
	/// Gets whether a file's name says it's a TrueType or OpenType font, or a collection of them.
	/// </summary>
	/// <param name="path">The file's name.</param>
	/// <returns>Whether it does.</returns>
	public static bool IsFontFile(string path)
	{
		ArgumentNullException.ThrowIfNull(path);

		string extension = Path.GetExtension(path);

		return extension.Equals(".ttf", StringComparison.OrdinalIgnoreCase)
			|| extension.Equals(".otf", StringComparison.OrdinalIgnoreCase)
			|| extension.Equals(".ttc", StringComparison.OrdinalIgnoreCase)
			|| extension.Equals(".otc", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Reads a file's faces, or none if it can't be read or used.
	/// </summary>
	private static List<FoundFace> Read(string path)
	{
		List<FoundFace> faces = new List<FoundFace>();

		try
		{
			if (new FileInfo(path).Length > SystemFonts.MostBytes)
			{
				return faces;
			}

			byte[] data = File.ReadAllBytes(path);
			string source = Path.GetFileName(path);
			int count = 1;

			for (int index = 0; index < count; index++)
			{
				try
				{
					OpenTypeFont font = OpenTypeFont.Read(data, index, source);
					count = font.FaceCount;
					faces.Add(new FoundFace(path, index, font.Names.Family ?? font.Name, font.IsBold, font.IsItalic, font.Weight, font.GetEmbeddingRefusal()));
				}
				catch (ArgumentException)
				{
					// A face a document can't use, such as a symbol font without Unicode's characters; the others may be
				}
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
		{
			// Gone, or not this person's to read
		}

		return faces;
	}
}
