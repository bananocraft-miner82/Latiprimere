using System.Buffers;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Latiprimere.Ipp.Raw;
using Microsoft.AspNetCore.DataProtection;

namespace Latiprimere.CloudPrinting.Server.Queue;

/// <summary>
/// Encrypts printers and jobs for the store with ASP.NET Core Data Protection, and decrypts them. Each is bound to its
/// office, its printer and, for a job, its key, so one put in another's place can't be read there.
/// </summary>
internal sealed class RecordProtector
{
	private const string Purpose = "Latiprimere.CloudPrinting.Server.v1";
	private const string PrinterPurpose = "printer";
	private const string JobPurpose = "job";

	private readonly IDataProtectionProvider provider;  // The application's keys

	/// <summary>
	/// Initialises a new instance of the <see cref="RecordProtector"/> class.
	/// </summary>
	/// <param name="provider">The application's keys.</param>
	internal RecordProtector(IDataProtectionProvider provider)
	{
		this.provider = provider;
	}

	/// <summary>
	/// Encrypts a printer.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <returns>The printer to store.</returns>
	internal async Task<StoredCloudPrinter> ProtectAsync(CloudPrinter printer)
	{
		byte[] attributes = await IppRawProtocol.ToBytesAsync(printer.Attributes).ConfigureAwait(false);
		byte[] plain = RecordProtector.WriteJson
		(
			writer =>
			{
				writer.WriteString("deviceId", printer.DeviceId);
				writer.WriteBoolean("isShared", printer.IsShared);
				RecordProtector.WriteTime(writer, "lastSeenAt", printer.LastSeenAt);
				writer.WriteBase64String("attributes", attributes);
			}
		);

		return new StoredCloudPrinter
		{
			OfficeId    = printer.OfficeId,
			PrinterName = printer.Name,
			Version     = printer.Version,
			Data        = this.CreateProtector(RecordProtector.PrinterPurpose, printer.OfficeId, printer.Name).Protect(plain)
		};
	}

	/// <summary>
	/// Decrypts a printer.
	/// </summary>
	/// <param name="stored">The stored printer.</param>
	/// <returns>The printer.</returns>
	/// <exception cref="CryptographicException">It wasn't encrypted for this printer with these keys.</exception>
	/// <exception cref="FormatException">It can't be read.</exception>
	internal async Task<CloudPrinter> UnprotectAsync(StoredCloudPrinter stored)
	{
		byte[] plain = this.CreateProtector(RecordProtector.PrinterPurpose, stored.OfficeId, stored.PrinterName).Unprotect(stored.Data.ToArray());
		using JsonDocument json = RecordProtector.ReadJson(plain);
		JsonElement root = json.RootElement;

		return new CloudPrinter
		{
			OfficeId   = stored.OfficeId,
			Name       = stored.PrinterName,
			Version    = stored.Version,
			DeviceId   = root.GetProperty("deviceId").GetString() ?? string.Empty,
			IsShared   = root.GetProperty("isShared").GetBoolean(),
			LastSeenAt = root.GetProperty("lastSeenAt").GetDateTimeOffset(),
			Attributes = await IppRawProtocol.FromBytesAsync(root.GetProperty("attributes").GetBytesFromBase64()).ConfigureAwait(false)
		};
	}

	/// <summary>
	/// Encrypts a job.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="changedAt">When it changed.</param>
	/// <returns>The job to store.</returns>
	internal StoredCloudJob Protect(CloudJob job, DateTimeOffset changedAt)
	{
		byte[] plain = RecordProtector.WriteJson
		(
			writer =>
			{
				writer.WriteString("name", job.Name);
				writer.WriteString("userName", job.UserName);
				writer.WriteString("clientId", job.ClientId);
				writer.WriteString("format", job.Format);
				writer.WriteNumber("documentBytes", job.DocumentBytes);
				writer.WriteBase64String("documentKey", job.DocumentKey);
				writer.WriteBase64String("ticket", job.Ticket);
				RecordProtector.WriteTime(writer, "createdAt", job.CreatedAt);
				RecordProtector.WriteTime(writer, "processingAt", job.ProcessingAt);
				RecordProtector.WriteTime(writer, "finishedAt", job.FinishedAt);
				writer.WriteNumber("state", (int)job.State);
				writer.WriteStartArray("reasons");

				foreach (string reason in job.Reasons)
				{
					writer.WriteStringValue(reason);
				}

				writer.WriteEndArray();
				writer.WriteString("message", job.Message);
				writer.WriteString("deviceId", job.DeviceId);
				writer.WriteBoolean("isDocumentFetched", job.IsDocumentFetched);
				writer.WriteBoolean("isDocumentAcknowledged", job.IsDocumentAcknowledged);
				writer.WriteBoolean("isCancelRequested", job.IsCancelRequested);
				RecordProtector.WriteCount(writer, "impressions", job.Impressions);
				RecordProtector.WriteCount(writer, "sheets", job.Sheets);
			}
		);

		StoredCloudJob stored = job.Stored;

		return stored with
		{
			IsFinished = job.IsFinished,
			ChangedAt  = changedAt,
			Data       = this.CreateProtector(RecordProtector.JobPurpose, stored.OfficeId, stored.PrinterName, stored.Key).Protect(plain)
		};
	}

	/// <summary>
	/// Decrypts a job.
	/// </summary>
	/// <param name="stored">The stored job.</param>
	/// <returns>The job.</returns>
	/// <exception cref="CryptographicException">It wasn't encrypted for this job with these keys.</exception>
	/// <exception cref="FormatException">It can't be read.</exception>
	internal CloudJob Unprotect(StoredCloudJob stored)
	{
		byte[] plain = this.CreateProtector(RecordProtector.JobPurpose, stored.OfficeId, stored.PrinterName, stored.Key).Unprotect(stored.Data.ToArray());
		using JsonDocument json = RecordProtector.ReadJson(plain);
		JsonElement root = json.RootElement;

		return new CloudJob
		{
			Stored                 = stored,
			Name                   = root.GetProperty("name").GetString(),
			UserName               = root.GetProperty("userName").GetString() ?? string.Empty,
			ClientId               = root.GetProperty("clientId").GetString(),
			Format                 = root.GetProperty("format").GetString() ?? string.Empty,
			DocumentBytes          = root.GetProperty("documentBytes").GetInt64(),
			DocumentKey            = root.GetProperty("documentKey").GetBytesFromBase64(),
			Ticket                 = root.GetProperty("ticket").GetBytesFromBase64(),
			CreatedAt              = root.GetProperty("createdAt").GetDateTimeOffset(),
			ProcessingAt           = RecordProtector.ReadTime(root, "processingAt"),
			FinishedAt             = RecordProtector.ReadTime(root, "finishedAt"),
			State                  = (CloudJobState)root.GetProperty("state").GetInt32(),
			Reasons                = root.GetProperty("reasons").EnumerateArray().Select(reason => reason.GetString()).OfType<string>().ToList(),
			Message                = root.GetProperty("message").GetString(),
			DeviceId               = root.GetProperty("deviceId").GetString(),
			IsDocumentFetched      = root.GetProperty("isDocumentFetched").GetBoolean(),
			IsDocumentAcknowledged = root.GetProperty("isDocumentAcknowledged").GetBoolean(),
			IsCancelRequested      = root.GetProperty("isCancelRequested").GetBoolean(),
			Impressions            = RecordProtector.ReadCount(root, "impressions"),
			Sheets                 = RecordProtector.ReadCount(root, "sheets")
		};
	}

	/// <summary>
	/// Writes a record.
	/// </summary>
	/// <param name="writeBody">Writes what it holds.</param>
	/// <returns>The record.</returns>
	private static byte[] WriteJson(Action<Utf8JsonWriter> writeBody)
	{
		ArrayBufferWriter<byte> buffer = new ArrayBufferWriter<byte>();

		using (Utf8JsonWriter writer = new Utf8JsonWriter(buffer))
		{
			writer.WriteStartObject();
			writeBody(writer);
			writer.WriteEndObject();
		}

		return buffer.WrittenSpan.ToArray();
	}

	/// <summary>
	/// Reads a record. It was authenticated, so what is in it is what was written.
	/// </summary>
	/// <param name="plain">The record.</param>
	/// <returns>What it holds.</returns>
	/// <exception cref="FormatException">It isn't one.</exception>
	private static JsonDocument ReadJson(byte[] plain)
	{
		try
		{
			return JsonDocument.Parse(plain);
		}
		catch (JsonException exception)
		{
			throw new FormatException("The record can't be read.", exception);
		}
	}

	/// <summary>
	/// Writes a time, or nothing if there is none.
	/// </summary>
	/// <param name="writer">The writer.</param>
	/// <param name="name">The property.</param>
	/// <param name="time">The time.</param>
	private static void WriteTime(Utf8JsonWriter writer, string name, DateTimeOffset? time)
	{
		if (time is { } value)
		{
			writer.WriteString(name, value.ToString("O", CultureInfo.InvariantCulture));
		}
	}

	/// <summary>
	/// Writes a number, or nothing if there is none.
	/// </summary>
	/// <param name="writer">The writer.</param>
	/// <param name="name">The property.</param>
	/// <param name="count">The number.</param>
	private static void WriteCount(Utf8JsonWriter writer, string name, int? count)
	{
		if (count is int value)
		{
			writer.WriteNumber(name, value);
		}
	}

	/// <summary>
	/// Reads a time.
	/// </summary>
	/// <param name="root">The record.</param>
	/// <param name="name">The property.</param>
	/// <returns>The time, or <see langword="null"/> if there is none.</returns>
	private static DateTimeOffset? ReadTime(JsonElement root, string name)
	{
		return root.TryGetProperty(name, out JsonElement value) ? value.GetDateTimeOffset() : null;
	}

	/// <summary>
	/// Reads a number.
	/// </summary>
	/// <param name="root">The record.</param>
	/// <param name="name">The property.</param>
	/// <returns>The number, or <see langword="null"/> if there is none.</returns>
	private static int? ReadCount(JsonElement root, string name)
	{
		return root.TryGetProperty(name, out JsonElement value) ? value.GetInt32() : null;
	}

	/// <summary>
	/// Creates what encrypts one record.
	/// </summary>
	/// <param name="purposes">What the record is, and whose.</param>
	/// <returns>The protector.</returns>
	private IDataProtector CreateProtector(params string[] purposes)
	{
		return this.provider.CreateProtector(RecordProtector.Purpose, purposes);
	}
}
