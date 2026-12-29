using System.Buffers;
using System.Globalization;
using System.Text.Json;
using Latiprimere.Outbox.Resources;

namespace Latiprimere.Outbox.Storage;

/// <summary>
/// Writes and reads <c>job.json</c>: a job of the outbox, in a format of its own, versioned, and kept apart from how
/// <see cref="PrintOptions"/> is made, so it can be read by later versions (ADR 0088).
/// </summary>
/// <remarks>
/// <para>
/// Written by hand, through <see cref="Utf8JsonWriter"/>, and read through <see cref="JsonDocument"/>, so nothing
/// depends on reflection, as Native AOT needs. Enumerations are written by name. Only settings that differ from
/// <see cref="PrintOptions.Default"/> are written. Settings that are secrets are never written: the outbox refuses jobs
/// that carry them.
/// </para>
/// <para>
/// A print option this version doesn't know refuses the job, rather than sending it without, such as without its
/// staples. Anything else unknown, outside the options, is ignored, so a later version can keep more about a job.
/// A change a reader must understand raises <see cref="Version"/>.
/// </para>
/// </remarks>
internal static class OutboxJobFile
{
	/// <summary>
	/// The format version written, and the latest read.
	/// </summary>
	internal const int Version = 1;

	private const string FormatName = "latiprimere-outbox-job"; // What a job file says it is

	/// <summary>
	/// Writes a job.
	/// </summary>
	/// <param name="record">The job.</param>
	/// <returns>The file's bytes, as UTF-8 JSON.</returns>
	public static byte[] Write(OutboxJobRecord record)
	{
		ArgumentNullException.ThrowIfNull(record);

		ArrayBufferWriter<byte> buffer = new ArrayBufferWriter<byte>();

		using (Utf8JsonWriter writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
		{
			writer.WriteStartObject();
			writer.WriteString("format", OutboxJobFile.FormatName);
			writer.WriteNumber("version", OutboxJobFile.Version);
			writer.WriteString("id", record.Id);
			writer.WriteNumber("sequence", record.Sequence);
			writer.WriteString("printerId", record.PrinterId);
			writer.WriteString("queuedAt", OutboxJobFile.FormatTime(record.QueuedAt));
			OutboxJobFile.WriteText(writer, "reference", record.Reference);
			writer.WriteString("state", record.State.ToString());
			writer.WriteNumber("attempts", record.Attempts);
			OutboxJobFile.WriteTime(writer, "lastAttemptAt", record.LastAttemptAt);
			OutboxJobFile.WriteTime(writer, "nextAttemptAt", record.NextAttemptAt);
			OutboxJobFile.WriteTime(writer, "finishedAt", record.FinishedAt);
			OutboxJobFile.WriteText(writer, "printerJobId", record.PrinterJobId);
			OutboxJobFile.WriteText(writer, "reason", record.Reason);

			writer.WriteStartArray("documents");

			foreach (OutboxDocumentRecord document in record.Documents)
			{
				writer.WriteStartObject();
				writer.WriteString("format", document.Format.ToString());
				OutboxJobFile.WriteText(writer, "textEncoding", document.TextEncoding);
				writer.WriteEndObject();
			}

			writer.WriteEndArray();

			writer.WritePropertyName("options");
			OutboxJobFile.WriteOptions(writer, record.Options);
			writer.WriteEndObject();
		}

		return buffer.WrittenSpan.ToArray();
	}

	/// <summary>
	/// Reads a job.
	/// </summary>
	/// <param name="json">The file's bytes.</param>
	/// <param name="path">The file's path, for messages.</param>
	/// <returns>The job.</returns>
	/// <exception cref="FormatException">The file isn't a job this version can read: it is damaged, in a later
	/// format, or has an option this version doesn't know.</exception>
	public static OutboxJobRecord Read(ReadOnlySpan<byte> json, string path)
	{
		try
		{
			Utf8JsonReader reader = new Utf8JsonReader(json);
			using JsonDocument document = JsonDocument.ParseValue(ref reader);
			JsonElement root = document.RootElement;

			if (root.ValueKind != JsonValueKind.Object || OutboxJobFile.Optional(root, "format")?.GetString() != OutboxJobFile.FormatName)
			{
				throw OutboxJobFile.Unreadable(path, "it isn't an outbox job.");
			}

			int version = OutboxJobFile.Required(root, "version", path).GetInt32();

			if (version > OutboxJobFile.Version)
			{
				throw new FormatException(ExceptionMessages.FormatJobFileTooNew(path, version, OutboxJobFile.Version));
			}

			List<OutboxDocumentRecord> documents = [];

			foreach (JsonElement item in OutboxJobFile.Required(root, "documents", path).EnumerateArray())
			{
				documents.Add(new OutboxDocumentRecord(OutboxJobFile.ReadEnum<DocumentFormat>(OutboxJobFile.Required(item, "format", path)), OutboxJobFile.Optional(item, "textEncoding")?.GetString()));
			}

			if (documents.Count == 0)
			{
				throw OutboxJobFile.Unreadable(path, "it has no documents.");
			}

			return new OutboxJobRecord
			{
				Id            = OutboxJobFile.RequiredText(root, "id", path),
				Sequence      = OutboxJobFile.Required(root, "sequence", path).GetInt64(),
				PrinterId     = OutboxJobFile.RequiredText(root, "printerId", path),
				QueuedAt      = OutboxJobFile.ParseTime(OutboxJobFile.RequiredText(root, "queuedAt", path)),
				Reference     = OutboxJobFile.Optional(root, "reference")?.GetString(),
				State         = OutboxJobFile.ReadEnum<OutboxRecordState>(OutboxJobFile.Required(root, "state", path)),
				Attempts      = OutboxJobFile.Required(root, "attempts", path).GetInt32(),
				LastAttemptAt = OutboxJobFile.ReadTime(root, "lastAttemptAt"),
				NextAttemptAt = OutboxJobFile.ReadTime(root, "nextAttemptAt"),
				FinishedAt    = OutboxJobFile.ReadTime(root, "finishedAt"),
				PrinterJobId  = OutboxJobFile.Optional(root, "printerJobId")?.GetString(),
				Reason        = OutboxJobFile.Optional(root, "reason")?.GetString(),
				Documents     = documents,
				Options       = OutboxJobFile.ReadOptions(OutboxJobFile.Required(root, "options", path), path)
			};
		}
		catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentException or KeyNotFoundException)
		{
			// Damaged JSON, a value of the wrong kind, or one PrintOptions refuses
			throw OutboxJobFile.Unreadable(path, exception.Message, exception);
		}
	}

	/// <summary>
	/// Writes the settings that differ from the defaults.
	/// </summary>
	/// <param name="writer">The writer.</param>
	/// <param name="options">The settings.</param>
	private static void WriteOptions(Utf8JsonWriter writer, PrintOptions options)
	{
		PrintOptions defaults = PrintOptions.Default;

		writer.WriteStartObject();
		OutboxJobFile.WriteText(writer, "jobName", options.JobName);

		if (options.Copies != defaults.Copies)
		{
			writer.WriteNumber("copies", options.Copies);
		}

		if (options.PageRanges.Count > 0)
		{
			writer.WriteStartArray("pageRanges");

			foreach (PageRange range in options.PageRanges)
			{
				writer.WriteStartArray();
				writer.WriteNumberValue(range.First);
				writer.WriteNumberValue(range.Last);
				writer.WriteEndArray();
			}

			writer.WriteEndArray();
		}

		if (options.Collate is bool collate)
		{
			writer.WriteBoolean("collate", collate);
		}

		OutboxJobFile.WriteEnum(writer, "quality", options.Quality, defaults.Quality);

		if (options.Finishings.Count > 0)
		{
			writer.WriteStartArray("finishings");

			foreach (Finishing finishing in options.Finishings)
			{
				writer.WriteStringValue(finishing.ToString());
			}

			writer.WriteEndArray();
		}

		OutboxJobFile.WriteChoice(writer, "outputBin", options.OutputBin?.Id, options.OutputBin?.Name);
		OutboxJobFile.WriteChoice(writer, "mediaType", options.MediaType?.Id, options.MediaType?.Name);
		OutboxJobFile.WriteFlag(writer, "borderless", options.Borderless);
		OutboxJobFile.WriteFlag(writer, "hold", options.Hold);

		if (options.Priority is int priority)
		{
			writer.WriteNumber("priority", priority);
		}

		if (options.Resolution is PrintResolution resolution)
		{
			writer.WriteStartObject("resolution");
			writer.WriteNumber("across", resolution.Across);
			writer.WriteNumber("down", resolution.Down);
			writer.WriteEndObject();
		}

		if (options.PagesPerSheet != defaults.PagesPerSheet)
		{
			writer.WriteNumber("pagesPerSheet", options.PagesPerSheet);
		}

		OutboxJobFile.WriteEnum(writer, "bannerPages", options.BannerPages, defaults.BannerPages);
		OutboxJobFile.WriteEnum(writer, "optimizeFor", options.OptimizeFor, defaults.OptimizeFor);
		OutboxJobFile.WriteFlag(writer, "booklet", options.Booklet);

		if (options.Darkness is int darkness)
		{
			writer.WriteNumber("darkness", darkness);
		}

		if (options.PrintSpeed is double speed)
		{
			writer.WriteNumber("printSpeed", speed);
		}

		OutboxJobFile.WriteEnum(writer, "mediaTracking", options.MediaTracking, defaults.MediaTracking);
		OutboxJobFile.WriteEnum(writer, "duplex", options.Duplex, defaults.Duplex);
		OutboxJobFile.WriteEnum(writer, "orientation", options.Orientation, defaults.Orientation);

		if (options.MediaSize is MediaSize size)
		{
			writer.WriteStartObject("mediaSize");
			writer.WriteString("name", size.Name);
			writer.WriteString("displayName", size.DisplayName);
			writer.WriteNumber("widthMillimeters", size.WidthMillimeters);
			writer.WriteNumber("heightMillimeters", size.HeightMillimeters);
			writer.WriteEndObject();
		}

		OutboxJobFile.WriteEnum(writer, "colorMode", options.ColorMode, defaults.ColorMode);
		OutboxJobFile.WriteEnum(writer, "scaling", options.Scaling, defaults.Scaling);
		OutboxJobFile.WriteChoice(writer, "inputTray", options.InputTray?.Id, options.InputTray?.Name);

		if (options.VendorOptions.Count > 0)
		{
			writer.WriteStartObject("vendorOptions");

			foreach (KeyValuePair<string, string> option in options.VendorOptions)
			{
				writer.WriteString(option.Key, option.Value);
			}

			writer.WriteEndObject();
		}

		OutboxJobFile.WriteText(writer, "outputFile", options.OutputFile);
		writer.WriteEndObject();
	}

	/// <summary>
	/// Reads the settings, each missing one at its default.
	/// </summary>
	/// <param name="element">The options object.</param>
	/// <param name="path">The file's path, for messages.</param>
	/// <returns>The settings.</returns>
	private static PrintOptions ReadOptions(JsonElement element, string path)
	{
		PrintOptions defaults = PrintOptions.Default;

		foreach (JsonProperty property in element.EnumerateObject())
		{
			if (!OutboxJobFile.OptionNames.Contains(property.Name))
			{
				throw new FormatException(ExceptionMessages.FormatJobFileUnknownOption(path, property.Name));
			}
		}

		return new PrintOptions
		{
			JobName       = OutboxJobFile.Optional(element, "jobName")?.GetString(),
			Copies        = OutboxJobFile.Optional(element, "copies")?.GetInt32() ?? defaults.Copies,
			PageRanges    = OutboxJobFile.Optional(element, "pageRanges")?.EnumerateArray().Select(range => new PageRange(range[0].GetInt32(), range[1].GetInt32())).ToList() ?? defaults.PageRanges,
			Collate       = OutboxJobFile.Optional(element, "collate")?.GetBoolean(),
			Quality       = OutboxJobFile.ReadEnum(element, "quality", defaults.Quality),
			Finishings    = OutboxJobFile.Optional(element, "finishings")?.EnumerateArray().Select(OutboxJobFile.ReadEnum<Finishing>).ToList() ?? defaults.Finishings,
			OutputBin     = OutboxJobFile.ReadChoice(element, "outputBin", (id, name) => new OutputBin { Id = id, Name = name }),
			MediaType     = OutboxJobFile.ReadChoice(element, "mediaType", (id, name) => new MediaType { Id = id, Name = name }),
			Borderless    = OutboxJobFile.Optional(element, "borderless")?.GetBoolean() ?? defaults.Borderless,
			Hold          = OutboxJobFile.Optional(element, "hold")?.GetBoolean() ?? defaults.Hold,
			Priority      = OutboxJobFile.Optional(element, "priority")?.GetInt32(),
			Resolution    = OutboxJobFile.Optional(element, "resolution") is JsonElement resolution
								? new PrintResolution(resolution.GetProperty("across").GetInt32(), resolution.GetProperty("down").GetInt32())
								: null,
			PagesPerSheet = OutboxJobFile.Optional(element, "pagesPerSheet")?.GetInt32() ?? defaults.PagesPerSheet,
			BannerPages   = OutboxJobFile.ReadEnum(element, "bannerPages", defaults.BannerPages),
			OptimizeFor   = OutboxJobFile.ReadEnum(element, "optimizeFor", defaults.OptimizeFor),
			Booklet       = OutboxJobFile.Optional(element, "booklet")?.GetBoolean() ?? defaults.Booklet,
			Darkness      = OutboxJobFile.Optional(element, "darkness")?.GetInt32(),
			PrintSpeed    = OutboxJobFile.Optional(element, "printSpeed")?.GetDouble(),
			MediaTracking = OutboxJobFile.ReadEnum(element, "mediaTracking", defaults.MediaTracking),
			Duplex        = OutboxJobFile.ReadEnum(element, "duplex", defaults.Duplex),
			Orientation   = OutboxJobFile.ReadEnum(element, "orientation", defaults.Orientation),
			MediaSize     = OutboxJobFile.Optional(element, "mediaSize") is JsonElement size
								? new MediaSize
								{
									Name              = OutboxJobFile.RequiredText(size, "name", path),
									DisplayName       = OutboxJobFile.RequiredText(size, "displayName", path),
									WidthMillimeters  = OutboxJobFile.Required(size, "widthMillimeters", path).GetDouble(),
									HeightMillimeters = OutboxJobFile.Required(size, "heightMillimeters", path).GetDouble()
								}
								: null,
			ColorMode     = OutboxJobFile.ReadEnum(element, "colorMode", defaults.ColorMode),
			Scaling       = OutboxJobFile.ReadEnum(element, "scaling", defaults.Scaling),
			InputTray     = OutboxJobFile.ReadChoice(element, "inputTray", (id, name) => new InputTray { Id = id, Name = name }),
			VendorOptions = OutboxJobFile.Optional(element, "vendorOptions")?.EnumerateObject().ToDictionary(option => option.Name, option => option.Value.GetString() ?? throw new FormatException(), StringComparer.Ordinal) ?? defaults.VendorOptions,
			OutputFile    = OutboxJobFile.Optional(element, "outputFile")?.GetString()
		};
	}

	/// <summary>
	/// Gets the names the options are written under.
	/// </summary>
	private static HashSet<string> OptionNames { get; } = new HashSet<string>(StringComparer.Ordinal)
	{
		"jobName", "copies", "pageRanges", "collate", "quality", "finishings", "outputBin", "mediaType", "borderless",
		"hold", "priority", "resolution", "pagesPerSheet", "bannerPages", "optimizeFor", "booklet", "darkness",
		"printSpeed", "mediaTracking", "duplex", "orientation", "mediaSize", "colorMode", "scaling", "inputTray",
		"vendorOptions", "outputFile"
	};

	/// <summary>
	/// Writes text, unless there is none.
	/// </summary>
	/// <param name="writer">The writer.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="value">The text, or <see langword="null"/>.</param>
	private static void WriteText(Utf8JsonWriter writer, string name, string? value)
	{
		if (value is not null)
		{
			writer.WriteString(name, value);
		}
	}

	/// <summary>
	/// Writes a time, unless there is none.
	/// </summary>
	/// <param name="writer">The writer.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="value">The time, or <see langword="null"/>.</param>
	private static void WriteTime(Utf8JsonWriter writer, string name, DateTimeOffset? value)
	{
		if (value is DateTimeOffset time)
		{
			writer.WriteString(name, OutboxJobFile.FormatTime(time));
		}
	}

	/// <summary>
	/// Writes a flag that is set.
	/// </summary>
	/// <param name="writer">The writer.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="value">The flag.</param>
	private static void WriteFlag(Utf8JsonWriter writer, string name, bool value)
	{
		if (value)
		{
			writer.WriteBoolean(name, value);
		}
	}

	/// <summary>
	/// Writes an enumeration's value by name, unless it is the default.
	/// </summary>
	/// <typeparam name="T">The enumeration.</typeparam>
	/// <param name="writer">The writer.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="value">The value.</param>
	/// <param name="defaultValue">The default.</param>
	private static void WriteEnum<T>(Utf8JsonWriter writer, string name, T value, T defaultValue)
		where T : struct, Enum
	{
		if (!EqualityComparer<T>.Default.Equals(value, defaultValue))
		{
			writer.WriteString(name, value.ToString());
		}
	}

	/// <summary>
	/// Writes one of a printer's own choices, such as a tray, by its identifier and name, unless there is none.
	/// </summary>
	/// <param name="writer">The writer.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="id">The choice's identifier, or <see langword="null"/>.</param>
	/// <param name="displayName">The choice's name.</param>
	private static void WriteChoice(Utf8JsonWriter writer, string name, string? id, string? displayName)
	{
		if (id is not null)
		{
			writer.WriteStartObject(name);
			writer.WriteString("id", id);
			writer.WriteString("name", displayName);
			writer.WriteEndObject();
		}
	}

	/// <summary>
	/// Reads one of a printer's own choices, such as a tray.
	/// </summary>
	/// <typeparam name="T">The choice's type.</typeparam>
	/// <param name="element">The object holding it.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="create">Makes the choice from its identifier and name.</param>
	/// <returns>The choice, or <see langword="null"/> if there is none.</returns>
	private static T? ReadChoice<T>(JsonElement element, string name, Func<string, string, T> create)
		where T : class
	{
		if (OutboxJobFile.Optional(element, name) is not JsonElement choice)
		{
			return null;
		}

		return create(choice.GetProperty("id").GetString() ?? throw new FormatException(), choice.GetProperty("name").GetString() ?? throw new FormatException());
	}

	/// <summary>
	/// Reads an enumeration's value, given by name, or gives the default if there is none.
	/// </summary>
	/// <typeparam name="T">The enumeration.</typeparam>
	/// <param name="element">The object holding it.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="defaultValue">The default.</param>
	/// <returns>The value.</returns>
	private static T ReadEnum<T>(JsonElement element, string name, T defaultValue)
		where T : struct, Enum
	{
		return OutboxJobFile.Optional(element, name) is JsonElement value ? OutboxJobFile.ReadEnum<T>(value) : defaultValue;
	}

	/// <summary>
	/// Reads an enumeration's value, given by name.
	/// </summary>
	/// <typeparam name="T">The enumeration.</typeparam>
	/// <param name="value">The value.</param>
	/// <returns>The value.</returns>
	/// <exception cref="ArgumentException">It isn't one of the enumeration's names.</exception>
	private static T ReadEnum<T>(JsonElement value)
		where T : struct, Enum
	{
		string? text = value.GetString();

		// Names only: a number would be read by Enum.TryParse too, and mean nothing once the enumeration changes
		if (text is null || text.Length == 0 || !char.IsLetter(text[0]) || !Enum.TryParse(text, ignoreCase: false, out T parsed) || !Enum.IsDefined(parsed))
		{
			throw new ArgumentException($"'{text}' isn't a {typeof(T).Name}.");
		}

		return parsed;
	}

	/// <summary>
	/// Reads a time, if there is one.
	/// </summary>
	/// <param name="element">The object holding it.</param>
	/// <param name="name">The property's name.</param>
	/// <returns>The time, or <see langword="null"/>.</returns>
	private static DateTimeOffset? ReadTime(JsonElement element, string name)
	{
		return OutboxJobFile.Optional(element, name)?.GetString() is string text ? OutboxJobFile.ParseTime(text) : null;
	}

	/// <summary>
	/// Formats a time to the tick, with its offset.
	/// </summary>
	/// <param name="time">The time.</param>
	/// <returns>The text.</returns>
	private static string FormatTime(DateTimeOffset time)
	{
		return time.ToString("O", CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// Parses a time as <see cref="FormatTime"/> writes it.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The time.</returns>
	/// <exception cref="ArgumentException">It isn't such a time.</exception>
	private static DateTimeOffset ParseTime(string text)
	{
		if (!DateTimeOffset.TryParseExact(text, "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset time))
		{
			throw new ArgumentException($"'{text}' isn't a time.");
		}

		return time;
	}

	/// <summary>
	/// Gets a property that may be missing or null.
	/// </summary>
	/// <param name="element">The object.</param>
	/// <param name="name">The property's name.</param>
	/// <returns>Its value, or <see langword="null"/>.</returns>
	private static JsonElement? Optional(JsonElement element, string name)
	{
		return element.TryGetProperty(name, out JsonElement value) && value.ValueKind != JsonValueKind.Null ? value : null;
	}

	/// <summary>
	/// Gets a property every job has.
	/// </summary>
	/// <param name="element">The object.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="path">The file's path, for messages.</param>
	/// <returns>Its value.</returns>
	/// <exception cref="FormatException">It is missing.</exception>
	private static JsonElement Required(JsonElement element, string name, string path)
	{
		return OutboxJobFile.Optional(element, name) ?? throw OutboxJobFile.Unreadable(path, $"'{name}' is missing.");
	}

	/// <summary>
	/// Gets text every job has.
	/// </summary>
	/// <param name="element">The object.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="path">The file's path, for messages.</param>
	/// <returns>The text.</returns>
	/// <exception cref="FormatException">It is missing or empty.</exception>
	private static string RequiredText(JsonElement element, string name, string path)
	{
		string? text = OutboxJobFile.Required(element, name, path).GetString();

		return string.IsNullOrEmpty(text) ? throw OutboxJobFile.Unreadable(path, $"'{name}' is empty.") : text;
	}

	/// <summary>
	/// Makes the exception for a file that can't be read.
	/// </summary>
	/// <param name="path">The file's path.</param>
	/// <param name="why">Why.</param>
	/// <param name="innerException">What failed, if anything.</param>
	/// <returns>The exception.</returns>
	private static FormatException Unreadable(string path, string why, Exception? innerException = null)
	{
		return new FormatException(ExceptionMessages.FormatJobFileUnreadable(path, why), innerException);
	}
}
