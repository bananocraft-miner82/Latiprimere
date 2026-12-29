using System.Buffers;
using System.Globalization;
using System.Text.Json;
using Latiprimere.CloudPrinting.Server.Resources;

namespace Latiprimere.CloudPrinting.Server.Storage;

/// <summary>
/// Writes and reads the files the file store keeps a printer and a job in: JSON, whose <c>data</c> is encrypted.
/// </summary>
internal static class StoredFiles
{
	private const int FormatVersion = 1;                                  // The version written, and the latest read
	private const string PrinterFormat = "latiprimere-cloud-printer";     // What each file says it is
	private const string JobFormat = "latiprimere-cloud-job";

	/// <summary>
	/// Writes a printer.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <returns>The file.</returns>
	internal static byte[] Write(StoredCloudPrinter printer)
	{
		return StoredFiles.Write
		(
			StoredFiles.PrinterFormat,
			writer =>
			{
				writer.WriteNumber("number", printer.Version);
				writer.WriteBase64String("data", printer.Data.Span);
			}
		);
	}

	/// <summary>
	/// Writes a job.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <returns>The file.</returns>
	internal static byte[] Write(StoredCloudJob job)
	{
		return StoredFiles.Write
		(
			StoredFiles.JobFormat,
			writer =>
			{
				writer.WriteNumber("id", job.JobId);
				writer.WriteNumber("number", job.Version);
				writer.WriteBoolean("isFinished", job.IsFinished);
				writer.WriteString("changedAt", job.ChangedAt.ToString("O", CultureInfo.InvariantCulture));
				writer.WriteBase64String("data", job.Data.Span);
			}
		);
	}

	/// <summary>
	/// Reads a printer.
	/// </summary>
	/// <param name="json">The file.</param>
	/// <param name="path">Its path, for messages.</param>
	/// <param name="officeId">The office whose folder it is in.</param>
	/// <param name="printerName">The printer whose folder it is in.</param>
	/// <returns>The printer.</returns>
	/// <exception cref="FormatException">The file can't be read.</exception>
	internal static StoredCloudPrinter ReadPrinter(byte[] json, string path, string officeId, string printerName)
	{
		return StoredFiles.Read
		(
			json,
			path,
			StoredFiles.PrinterFormat,
			root => new StoredCloudPrinter
			{
				OfficeId    = officeId,
				PrinterName = printerName,
				Version     = root.GetProperty("number").GetInt32(),
				Data        = root.GetProperty("data").GetBytesFromBase64()
			}
		);
	}

	/// <summary>
	/// Reads a job.
	/// </summary>
	/// <param name="json">The file.</param>
	/// <param name="path">Its path, for messages.</param>
	/// <param name="officeId">The office whose folder it is in.</param>
	/// <param name="printerName">The printer whose folder it is in.</param>
	/// <param name="key">The job's key, from the file's name.</param>
	/// <returns>The job.</returns>
	/// <exception cref="FormatException">The file can't be read.</exception>
	internal static StoredCloudJob ReadJob(byte[] json, string path, string officeId, string printerName, string key)
	{
		return StoredFiles.Read
		(
			json,
			path,
			StoredFiles.JobFormat,
			root => new StoredCloudJob
			{
				OfficeId    = officeId,
				PrinterName = printerName,
				Key         = key,
				JobId       = root.GetProperty("id").GetInt32(),
				Version     = root.GetProperty("number").GetInt32(),
				IsFinished  = root.GetProperty("isFinished").GetBoolean(),
				ChangedAt   = root.GetProperty("changedAt").GetDateTimeOffset(),
				Data        = root.GetProperty("data").GetBytesFromBase64()
			}
		);
	}

	/// <summary>
	/// Writes a file.
	/// </summary>
	/// <param name="format">What it says it is.</param>
	/// <param name="writeBody">Writes the rest.</param>
	/// <returns>The file.</returns>
	private static byte[] Write(string format, Action<Utf8JsonWriter> writeBody)
	{
		ArrayBufferWriter<byte> buffer = new ArrayBufferWriter<byte>();

		using (Utf8JsonWriter writer = new Utf8JsonWriter(buffer))
		{
			writer.WriteStartObject();
			writer.WriteString("format", format);
			writer.WriteNumber("version", StoredFiles.FormatVersion);
			writeBody(writer);
			writer.WriteEndObject();
		}

		return buffer.WrittenSpan.ToArray();
	}

	/// <summary>
	/// Reads a file.
	/// </summary>
	/// <typeparam name="T">What it holds.</typeparam>
	/// <param name="json">The file.</param>
	/// <param name="path">Its path, for messages.</param>
	/// <param name="format">What it must say it is.</param>
	/// <param name="readBody">Reads the rest.</param>
	/// <returns>What it holds.</returns>
	/// <exception cref="FormatException">The file can't be read.</exception>
	private static T Read<T>(byte[] json, string path, string format, Func<JsonElement, T> readBody)
	{
		try
		{
			using JsonDocument document = JsonDocument.Parse(json);
			JsonElement root = document.RootElement;

			if (root.GetProperty("format").GetString() != format || root.GetProperty("version").GetInt32() is < 1 or > StoredFiles.FormatVersion)
			{
				throw new FormatException(ExceptionMessages.FormatStoredFileNotKnown(path));
			}

			return readBody(root);
		}
		catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException)
		{
			throw new FormatException(ExceptionMessages.FormatStoredFileNotKnown(path), exception);
		}
	}
}
