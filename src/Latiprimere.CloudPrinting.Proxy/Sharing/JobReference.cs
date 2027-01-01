using System.Globalization;
using Latiprimere.Ipp.Raw;

namespace Latiprimere.CloudPrinting.Proxy.Sharing;

/// <summary>
/// What a cloud job is known by in the office's outbox: the printer's address in the cloud, the job's number, and when
/// it was made, as a cloud end whose folder is lost gives the same numbers again.
/// </summary>
internal static class JobReference
{
	/// <summary>
	/// The attributes it is made of, to ask for.
	/// </summary>
	internal static readonly string[] Attributes = ["job-id", "date-time-at-creation", "time-at-creation"];

	/// <summary>
	/// Makes a job's reference.
	/// </summary>
	/// <param name="printerUri">The printer's address in the cloud.</param>
	/// <param name="job">The job's attributes.</param>
	/// <returns>The reference.</returns>
	internal static string Create(string printerUri, IppAttributeSet job)
	{
		string made = job.GetTime("date-time-at-creation") is { } time
			? time.UtcDateTime.ToString("yyyyMMdd'T'HHmmssf", CultureInfo.InvariantCulture)
			: job.GetInteger("time-at-creation")?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

		return string.Create(CultureInfo.InvariantCulture, $"{printerUri}#{job.GetInteger("job-id")}@{made}");
	}

	/// <summary>
	/// Reads a job's number from its reference, if it is of one printer.
	/// </summary>
	/// <param name="printerUri">The printer's address in the cloud.</param>
	/// <param name="reference">The reference, or <see langword="null"/>.</param>
	/// <returns>The number, or <see langword="null"/> if it is of another.</returns>
	internal static int? ReadId(string printerUri, string? reference)
	{
		return reference is not null
			&& reference.StartsWith(printerUri + "#", StringComparison.Ordinal)
			&& int.TryParse(reference[(printerUri.Length + 1)..].Split('@')[0], NumberStyles.None, CultureInfo.InvariantCulture, out int id)
			? id
			: null;
	}
}
