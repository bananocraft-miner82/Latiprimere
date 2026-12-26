using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using Latiprimere.Documents.Resources;
using Values = Latiprimere.Documents.Templates.TemplateJsonValues;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// A template's file, a ZIP of <c>manifest.json</c>, <c>document.json</c> and <c>assets/</c>, written and read
/// (ADR 0079, T2, T5 and T6). Written the same, byte for byte, each time; read within limits, with nothing outside
/// the file read and nothing in it left unknown.
/// </summary>
internal static class TemplatePackage
{
	/// <summary>The manifest's name.</summary>
	public const string Manifest = "manifest.json";

	/// <summary>The folder images and fonts are in.</summary>
	public const string Assets = "assets/";

	/// <summary>What packed files expand to beyond which the compression ratio is checked: a mebibyte.</summary>
	private const long RatioCheckedFrom = 1024 * 1024;

	/// <summary>The time every entry is dated, so a template is written the same each time.</summary>
	private static readonly DateTimeOffset Timestamp = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

	/// <summary>How the JSON is written: indented, for reading and source control, characters beyond ASCII as they
	/// are.</summary>
	private static readonly JsonWriterOptions WriterOptions = new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

	/// <summary>
	/// Writes a template.
	/// </summary>
	/// <param name="template">The template.</param>
	/// <param name="output">Where it goes. It isn't disposed.</param>
	public static void Write(DocumentTemplate template, Stream output)
	{
		Dictionary<DocumentImage, string> names = new Dictionary<DocumentImage, string>(ReferenceEqualityComparer.Instance);
		SortedDictionary<string, byte[]> assets = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);

		string assetName(DocumentImage image)
		{
			if (!names.TryGetValue(image, out string? name))
			{
				name = TemplatePackage.Assets + Convert.ToHexStringLower(SHA256.HashData(image.Data)) + (image.IsPng ? ".png" : ".jpg");
				names.Add(image, name);
				assets.TryAdd(name, image.Data);
			}

			return name;
		}

		Dictionary<FontFace, string> faceNames = new Dictionary<FontFace, string>(ReferenceEqualityComparer.Instance);

		string faceName(FontFace face)
		{
			if (!faceNames.TryGetValue(face, out string? name))
			{
				name = TemplatePackage.Assets + Convert.ToHexStringLower(SHA256.HashData(face.Data)) + face.Extension;
				faceNames.Add(face, name);
				assets.TryAdd(name, face.Data);
			}

			return name;
		}

		// The document is written twice: first to find the families its styles use, then with them listed before
		// the styles that name them
		TemplateFonts fonts = new TemplateFonts(faceName);
		TemplatePackage.Json(writer => new TemplateJsonWriter(writer, assetName, fonts).WriteDocument(template));
		byte[] document = TemplatePackage.Json(writer => new TemplateJsonWriter(writer, assetName, fonts).WriteDocument(template));
		byte[] manifest = TemplatePackage.Json(writer => new TemplateJsonWriter(writer, assetName, fonts).WriteManifest(template, TemplatePackage.SavedBy()));

		using ZipArchive zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);

		TemplatePackage.Entry(zip, TemplatePackage.Manifest, manifest, CompressionLevel.Optimal);
		TemplatePackage.Entry(zip, TemplateJsonReader.File, document, CompressionLevel.Optimal);

		// Images are compressed already; fonts aren't
		foreach ((string name, byte[] data) in assets)
		{
			TemplatePackage.Entry(zip, name, data, TemplatePackage.IsFont(name) ? CompressionLevel.Optimal : CompressionLevel.NoCompression);
		}
	}

	/// <summary>
	/// Copies a template's file into memory, within its size limit, the packed file being no larger than what it
	/// unpacks to.
	/// </summary>
	/// <param name="input">The file. It isn't disposed.</param>
	/// <param name="limits">The most it may hold.</param>
	/// <returns>The copy, at its start.</returns>
	/// <exception cref="DocumentTemplateException">It's larger than <see cref="DocumentTemplateLimits.MaxSize"/>.</exception>
	public static MemoryStream Copy(Stream input, DocumentTemplateLimits limits)
	{
		MemoryStream copy = new MemoryStream();
		byte[] buffer = new byte[81920];
		int read;

		while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
		{
			TemplatePackage.Append(copy, buffer, read, limits);
		}

		copy.Position = 0;

		return copy;
	}

	/// <summary>
	/// Copies a template's file into memory without blocking, within its size limit.
	/// </summary>
	/// <param name="input">The file. It isn't disposed.</param>
	/// <param name="limits">The most it may hold.</param>
	/// <param name="cancellationToken">Stops the copy.</param>
	/// <returns>The copy, at its start.</returns>
	/// <exception cref="DocumentTemplateException">It's larger than <see cref="DocumentTemplateLimits.MaxSize"/>.</exception>
	/// <exception cref="OperationCanceledException">The copy was stopped.</exception>
	public static async Task<MemoryStream> CopyAsync(Stream input, DocumentTemplateLimits limits, CancellationToken cancellationToken)
	{
		MemoryStream copy = new MemoryStream();
		byte[] buffer = new byte[81920];
		int read;

		while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
		{
			TemplatePackage.Append(copy, buffer, read, limits);
		}

		copy.Position = 0;

		return copy;
	}

	/// <summary>
	/// Reads a template.
	/// </summary>
	/// <param name="input">The file, copied into memory by <see cref="Copy"/> or <see cref="CopyAsync"/>.</param>
	/// <param name="limits">The most it may hold.</param>
	/// <returns>The manifest's model name, culture and page settings, and the document.</returns>
	/// <exception cref="DocumentTemplateException">It isn't a template, is beyond a limit, or is of a later
	/// version.</exception>
	public static (string? ModelName, CultureInfo Culture, PageSettings Page, TemplateParts Parts) Read(MemoryStream input, DocumentTemplateLimits limits)
	{
		Dictionary<string, byte[]> files = TemplatePackage.Unpack(input, limits);

		byte[] manifestBytes = files.GetValueOrDefault(TemplatePackage.Manifest) ?? throw DocumentTemplateException.One(TemplatePackage.Manifest, null, ExceptionMessages.FormatTemplateEntryMissing(TemplatePackage.Manifest));
		byte[] documentBytes = files.GetValueOrDefault(TemplateJsonReader.File) ?? throw DocumentTemplateException.One(TemplateJsonReader.File, null, ExceptionMessages.FormatTemplateEntryMissing(TemplateJsonReader.File));

		using JsonDocument manifest = TemplatePackage.Parse(manifestBytes, TemplatePackage.Manifest, limits);
		(string? model, CultureInfo culture, PageSettings page) = TemplatePackage.ReadManifest(manifest.RootElement);

		Dictionary<string, DocumentImage> images = new Dictionary<string, DocumentImage>(StringComparer.Ordinal);

		DocumentImage? asset(string name)
		{
			if (images.TryGetValue(name, out DocumentImage? image))
			{
				return image;
			}

			if (!files.TryGetValue(name, out byte[]? data) || !name.StartsWith(TemplatePackage.Assets, StringComparison.Ordinal) || TemplatePackage.IsFont(name))
			{
				return null;
			}

			try
			{
				image = DocumentImage.FromBytes(data);
			}
			catch (ArgumentException exception)
			{
				throw DocumentTemplateException.One(name, null, exception.Message, exception);
			}

			images.Add(name, image);

			return image;
		}

		Dictionary<(string, int), FontFace> faces = new Dictionary<(string, int), FontFace>();

		FontFace? face(string name, int index, string location)
		{
			if (faces.TryGetValue((name, index), out FontFace? face))
			{
				return face;
			}

			if (!files.TryGetValue(name, out byte[]? data) || !TemplatePackage.IsFont(name))
			{
				return null;
			}

			// Each face is read and checked on its own, so a collection listing thousands could be read thousands of
			// times
			if (faces.Count >= limits.MaxFontFaces)
			{
				throw Values.Problem(TemplateJsonReader.File, location, ExceptionMessages.FormatTemplateTooManyFontFaces(limits.MaxFontFaces));
			}

			try
			{
				// The asset's name is its bytes' SHA-256, checked when it was unpacked, so it isn't worked out again
				face = FontFace.Create(data, index, name, Convert.FromHexString(name.AsSpan(TemplatePackage.Assets.Length, 64)));
			}
			catch (ArgumentException exception)
			{
				throw Values.Problem(TemplateJsonReader.File, location, exception.Message, exception);
			}

			faces.Add((name, index), face);

			return face;
		}

		using JsonDocument document = TemplatePackage.Parse(documentBytes, TemplateJsonReader.File, limits);
		TemplateParts parts = new TemplateJsonReader(asset, face, limits.MaxElements).ReadDocument(document.RootElement);

		return (model, culture, page, parts);
	}

	/// <summary>
	/// Adds what was read to the copy, unless that takes it past the size limit.
	/// </summary>
	private static void Append(MemoryStream copy, byte[] buffer, int read, DocumentTemplateLimits limits)
	{
		if (copy.Length + read > limits.MaxSize)
		{
			copy.Dispose();

			throw DocumentTemplateException.One("(file)", null, ExceptionMessages.FormatTemplateTooLarge(limits.MaxSize));
		}

		copy.Write(buffer, 0, read);
	}

	/// <summary>
	/// Counts the headers in a ZIP's central directory, from its end records (APPNOTE 4.3.12 to 4.3.16), refusing it
	/// as soon as there are more than the most allowed. A ZIP whose records can't be found is left for
	/// <see cref="ZipArchive"/> to refuse.
	/// </summary>
	/// <param name="copy">The file.</param>
	/// <param name="maxEntries">The most entries allowed.</param>
	/// <exception cref="DocumentTemplateException">It has more.</exception>
	internal static void EnsureFewEnoughEntries(MemoryStream copy, int maxEntries)
	{
		const uint endSignature = 0x06054b50;          // End of central directory record
		const uint zip64LocatorSignature = 0x07064b50; // Zip64 end of central directory locator
		const uint zip64EndSignature = 0x06064b50;     // Zip64 end of central directory record
		const uint headerSignature = 0x02014b50;       // Central directory file header
		const int endLength = 22;
		const int headerLength = 46;

		ReadOnlySpan<byte> data = copy.GetBuffer().AsSpan(0, (int)copy.Length);
		int end = -1;

		// The record is last, followed only by a comment of up to 65,535 bytes
		for (int position = data.Length - endLength; position >= Math.Max(0, data.Length - endLength - ushort.MaxValue); position--)
		{
			if (BinaryPrimitives.ReadUInt32LittleEndian(data[position..]) == endSignature)
			{
				end = position;

				break;
			}
		}

		if (end < 0)
		{
			return;
		}

		ushort disk = BinaryPrimitives.ReadUInt16LittleEndian(data[(end + 4)..]);
		ulong declared = BinaryPrimitives.ReadUInt16LittleEndian(data[(end + 10)..]);
		long start = BinaryPrimitives.ReadUInt32LittleEndian(data[(end + 16)..]);

		// ZipArchive reads the Zip64 record when any of these is at its most, not only the offset, and then takes the
		// directory's start and the count from it; so does this, or a file could send the two to different places
		if ((disk == ushort.MaxValue || declared == ushort.MaxValue || start == uint.MaxValue)
			&& end >= 20
			&& BinaryPrimitives.ReadUInt32LittleEndian(data[(end - 20)..]) == zip64LocatorSignature)
		{
			ulong zip64End = BinaryPrimitives.ReadUInt64LittleEndian(data[(end - 12)..]);

			if (zip64End <= (ulong)(data.Length - 56) && BinaryPrimitives.ReadUInt32LittleEndian(data[(int)zip64End..]) == zip64EndSignature)
			{
				declared = Math.Max(BinaryPrimitives.ReadUInt64LittleEndian(data[((int)zip64End + 24)..]), BinaryPrimitives.ReadUInt64LittleEndian(data[((int)zip64End + 32)..]));
				start = (long)Math.Min(BinaryPrimitives.ReadUInt64LittleEndian(data[((int)zip64End + 48)..]), long.MaxValue);
			}
		}

		// The count the records give, refused without reading a header
		if (declared > (ulong)maxEntries)
		{
			throw DocumentTemplateException.One("(file)", null, ExceptionMessages.FormatTemplateMoreEntriesThan(maxEntries));
		}

		// And the headers there are, in case the records understate them
		long count = 0;

		for (long position = start; position >= 0 && position <= data.Length - headerLength; )
		{
			ReadOnlySpan<byte> header = data[(int)position..];

			if (BinaryPrimitives.ReadUInt32LittleEndian(header) != headerSignature)
			{
				break;
			}

			if (++count > maxEntries)
			{
				throw DocumentTemplateException.One("(file)", null, ExceptionMessages.FormatTemplateMoreEntriesThan(maxEntries));
			}

			position += headerLength
				+ BinaryPrimitives.ReadUInt16LittleEndian(header[28..])  // The name's length
				+ BinaryPrimitives.ReadUInt16LittleEndian(header[30..])  // The extra field's
				+ BinaryPrimitives.ReadUInt16LittleEndian(header[32..]); // The comment's
		}
	}

	/// <summary>
	/// Reads the ZIP's files, checking their names, sizes and number, and that each image is named by its contents.
	/// </summary>
	private static Dictionary<string, byte[]> Unpack(MemoryStream copy, DocumentTemplateLimits limits)
	{
		// ZipArchive reads every entry of the central directory before any can be counted, so they are counted first
		// in the bytes: a file of small entries could otherwise make a million objects
		TemplatePackage.EnsureFewEnoughEntries(copy, limits.MaxEntries);

		ZipArchive zip;

		try
		{
			zip = new ZipArchive(copy, ZipArchiveMode.Read);
		}
		catch (InvalidDataException exception)
		{
			throw DocumentTemplateException.One("(file)", null, ExceptionMessages.TemplateNotZip, exception);
		}

		using (zip)
		{
			int entries;

			// ZipArchive reads its central directory when the entries are first asked for, and refuses one whose
			// records don't match it then
			try
			{
				entries = zip.Entries.Count;
			}
			catch (InvalidDataException exception)
			{
				throw DocumentTemplateException.One("(file)", null, ExceptionMessages.TemplateNotZip, exception);
			}

			if (entries > limits.MaxEntries)
			{
				throw DocumentTemplateException.One("(file)", null, ExceptionMessages.FormatTemplateTooManyEntries(entries, limits.MaxEntries));
			}

			Dictionary<string, byte[]> files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
			long total = 0;

			foreach (ZipArchiveEntry entry in zip.Entries)
			{
				string name = entry.FullName;

				// A folder's own entry, which some tools add, holds nothing
				if (name == TemplatePackage.Assets && entry.Length == 0)
				{
					continue;
				}

				if (!TemplatePackage.IsKnownName(name) || files.ContainsKey(name))
				{
					throw DocumentTemplateException.One(name, null, ExceptionMessages.FormatTemplateEntryUnknown(name));
				}

				total += entry.Length;

				if (entry.Length < 0 || total > limits.MaxSize)
				{
					throw DocumentTemplateException.One(name, null, ExceptionMessages.FormatTemplateTooLarge(limits.MaxSize));
				}

				if (entry.Length > TemplatePackage.RatioCheckedFrom && entry.Length / Math.Max(1, entry.CompressedLength) > limits.MaxCompressionRatio)
				{
					throw DocumentTemplateException.One(name, null, ExceptionMessages.FormatTemplateCompressionRatio(name, entry.Length / Math.Max(1, entry.CompressedLength), limits.MaxCompressionRatio));
				}

				byte[] data = TemplatePackage.ReadEntry(entry, name);

				if (name.StartsWith(TemplatePackage.Assets, StringComparison.Ordinal)
					&& !name.AsSpan(TemplatePackage.Assets.Length, 64).SequenceEqual(Convert.ToHexStringLower(SHA256.HashData(data))))
				{
					throw DocumentTemplateException.One(name, null, ExceptionMessages.FormatTemplateAssetHash(name));
				}

				files.Add(name, data);
			}

			return files;
		}
	}

	/// <summary>
	/// Reads an entry, no more than it says it holds, so a header that lies can't unpack more.
	/// </summary>
	private static byte[] ReadEntry(ZipArchiveEntry entry, string name)
	{
		byte[] data = new byte[entry.Length];

		try
		{
			using Stream stream = entry.Open();
			stream.ReadExactly(data);

			if (stream.ReadByte() >= 0)
			{
				throw DocumentTemplateException.One(name, null, ExceptionMessages.TemplateNotZip);
			}
		}
		catch (Exception exception) when (exception is InvalidDataException or EndOfStreamException)
		{
			throw DocumentTemplateException.One(name, null, ExceptionMessages.TemplateNotZip, exception);
		}

		return data;
	}

	/// <summary>
	/// Gets whether an asset's name says it's a font.
	/// </summary>
	private static bool IsFont(string name)
	{
		return name.EndsWith(".ttf", StringComparison.Ordinal) || name.EndsWith(".otf", StringComparison.Ordinal) || name.EndsWith(".ttc", StringComparison.Ordinal);
	}

	/// <summary>
	/// Gets whether a name is one a template's files have: the manifest, the document, or an image or font named by
	/// its SHA-256.
	/// </summary>
	private static bool IsKnownName(string name)
	{
		if (name is TemplatePackage.Manifest or TemplateJsonReader.File)
		{
			return true;
		}

		if (!name.StartsWith(TemplatePackage.Assets, StringComparison.Ordinal) || name.Length != TemplatePackage.Assets.Length + 64 + 4)
		{
			return false;
		}

		string hash = name.Substring(TemplatePackage.Assets.Length, 64);
		string extension = name[^4..];

		return hash.All(character => char.IsAsciiDigit(character) || character is >= 'a' and <= 'f') && extension is ".png" or ".jpg" or ".ttf" or ".otf" or ".ttc";
	}

	/// <summary>
	/// Reads the manifest: the format's version first, so a later one says so rather than what it doesn't know.
	/// </summary>
	private static (string? Model, CultureInfo Culture, PageSettings Page) ReadManifest(JsonElement json)
	{
		const string file = TemplatePackage.Manifest;
		const string location = "(manifest)";

		if (json.ValueKind != JsonValueKind.Object)
		{
			throw Values.Problem(file, location, ExceptionMessages.FormatTemplateValueKind("an object"));
		}

		int version = Values.Integer(file, json, "formatVersion", location) ?? throw Values.Problem(file, location, ExceptionMessages.FormatTemplatePropertyMissing("formatVersion"));

		if (version > DocumentTemplate.FormatVersion || version < 1)
		{
			throw Values.Problem(file, location + ".formatVersion", ExceptionMessages.FormatTemplateFormatVersion(version, DocumentTemplate.FormatVersion));
		}

		Values.Allowed(file, json, location, "formatVersion", "model", "culture", "savedBy", "page");
		Values.String(file, json, "savedBy", location);

		string cultureName = Values.String(file, json, "culture", location) ?? string.Empty;
		CultureInfo culture;

		try
		{
			culture = CultureInfo.GetCultureInfo(cultureName, predefinedOnly: false);
		}
		catch (CultureNotFoundException exception)
		{
			throw Values.Problem(file, location + ".culture", ExceptionMessages.FormatTemplateCultureUnknown(cultureName), exception);
		}

		if (!json.TryGetProperty("page", out JsonElement page))
		{
			throw Values.Problem(file, location, ExceptionMessages.FormatTemplatePropertyMissing("page"));
		}

		return (Values.String(file, json, "model", location), culture, TemplatePackage.ReadPage(page, location + ".page"));
	}

	/// <summary>
	/// Reads the page settings.
	/// </summary>
	private static PageSettings ReadPage(JsonElement json, string location)
	{
		const string file = TemplatePackage.Manifest;

		Values.Allowed(file, json, location, "size", "roll", "landscape", "borderless", "margins", "printerMargins", "canPrintBorderless");

		if (!json.TryGetProperty("size", out JsonElement size))
		{
			throw Values.Problem(file, location, ExceptionMessages.FormatTemplatePropertyMissing("size"));
		}

		string sizeLocation = location + ".size";
		bool isRoll = Values.Flag(file, json, "roll", location) ?? false;
		Values.Allowed(file, size, sizeLocation, "name", "displayName", "width", "height");

		string name = Values.String(file, size, "name", sizeLocation) ?? throw Values.Problem(file, sizeLocation, ExceptionMessages.FormatTemplatePropertyMissing("name"));
		double width = Values.Number(file, size, "width", sizeLocation) ?? throw Values.Problem(file, sizeLocation, ExceptionMessages.FormatTemplatePropertyMissing("width"));
		double height = Values.Number(file, size, "height", sizeLocation) ?? (isRoll ? PageSettings.LongestRollPage : (double?)null) ?? throw Values.Problem(file, sizeLocation, ExceptionMessages.FormatTemplatePropertyMissing("height"));

		if (!double.IsFinite(width) || !double.IsFinite(height) || width <= 0 || height <= 0)
		{
			throw Values.Problem(file, sizeLocation, ExceptionMessages.FormatTemplateValueKind("a paper size more than 0 by 0 mm"));
		}

		string displayName = Values.String(file, size, "displayName", sizeLocation) ?? MediaSize.FromPwgName(name)?.DisplayName ?? name;

		Edges edgesOf(string property)
		{
			return json.TryGetProperty(property, out JsonElement value) ? Values.Edges(file, value, $"{location}.{property}") : Edges.Zero;
		}

		try
		{
			// Made here, as a paper size refuses sides beyond any paper's
			MediaSize paper = new MediaSize { Name = name, DisplayName = displayName, WidthMillimeters = width, HeightMillimeters = height };

			return PageSettings.Restore(
				paper,
				Values.Flag(file, json, "landscape", location) ?? false,
				json.TryGetProperty("margins", out JsonElement margins) ? Values.Edges(file, margins, location + ".margins") : throw Values.Problem(file, location, ExceptionMessages.FormatTemplatePropertyMissing("margins")),
				edgesOf("printerMargins"),
				Values.Flag(file, json, "canPrintBorderless", location) ?? false,
				Values.Flag(file, json, "borderless", location) ?? false,
				isRoll);
		}
		catch (ArgumentException exception)
		{
			throw Values.Problem(file, location, exception.Message, exception);
		}
	}

	/// <summary>
	/// Parses a JSON file, no deeper than the limit.
	/// </summary>
	private static JsonDocument Parse(byte[] json, string file, DocumentTemplateLimits limits)
	{
		try
		{
			return JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = limits.MaxJsonDepth });
		}
		catch (JsonException exception)
		{
			throw DocumentTemplateException.One(file, null, ExceptionMessages.FormatTemplateJsonInvalid(exception.Message), exception);
		}
	}

	/// <summary>
	/// Writes JSON to bytes.
	/// </summary>
	private static byte[] Json(Action<Utf8JsonWriter> write)
	{
		using MemoryStream buffer = new MemoryStream();

		using (Utf8JsonWriter writer = new Utf8JsonWriter(buffer, TemplatePackage.WriterOptions))
		{
			write(writer);
		}

		return buffer.ToArray();
	}

	/// <summary>
	/// Adds an entry, dated so the file is the same each time.
	/// </summary>
	private static void Entry(ZipArchive zip, string name, byte[] data, CompressionLevel level)
	{
		ZipArchiveEntry entry = zip.CreateEntry(name, level);
		entry.LastWriteTime = TemplatePackage.Timestamp;

		using Stream stream = entry.Open();
		stream.Write(data);
	}

	/// <summary>
	/// Gives what saves the template: the package and its version.
	/// </summary>
	private static string SavedBy()
	{
		string? version = typeof(TemplatePackage).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

		return "Latiprimere.Documents " + (version?.Split('+')[0] ?? "unknown");
	}
}
