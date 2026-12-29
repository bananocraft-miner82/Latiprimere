namespace Latiprimere.CloudPrinting.Server.Queue;

/// <summary>
/// A job, decrypted.
/// </summary>
internal sealed record CloudJob
{
	/// <summary>Gets the job as it was stored, or is to be.</summary>
	internal required StoredCloudJob Stored { get; init; }

	/// <summary>Gets the job's name.</summary>
	internal string? Name { get; init; }

	/// <summary>Gets the name of the user who submitted it.</summary>
	internal required string UserName { get; init; }

	/// <summary>Gets the client that sent it, or <see langword="null"/> if the application did.</summary>
	internal string? ClientId { get; init; }

	/// <summary>Gets the document's MIME type.</summary>
	internal required string Format { get; init; }

	/// <summary>Gets the document's size, before it was encrypted.</summary>
	internal long DocumentBytes { get; init; }

	/// <summary>Gets the document's key.</summary>
	internal required byte[] DocumentKey { get; init; }

	/// <summary>Gets the job's settings, as IPP's job attributes in an IPP message.</summary>
	internal required byte[] Ticket { get; init; }

	/// <summary>Gets when the job was submitted.</summary>
	internal required DateTimeOffset CreatedAt { get; init; }

	/// <summary>Gets when the office took the job.</summary>
	internal DateTimeOffset? ProcessingAt { get; init; }

	/// <summary>Gets when the job finished.</summary>
	internal DateTimeOffset? FinishedAt { get; init; }

	/// <summary>Gets the job's state.</summary>
	internal CloudJobState State { get; init; } = CloudJobState.Pending;

	/// <summary>Gets IPP's keywords for why the job is in its state.</summary>
	internal IReadOnlyList<string> Reasons { get; init; } = [];

	/// <summary>Gets more on the state, in words.</summary>
	internal string? Message { get; init; }

	/// <summary>Gets the device in the office that took the job, or <see langword="null"/> if none has.</summary>
	internal string? DeviceId { get; init; }

	/// <summary>Gets a value indicating whether the office began to collect the document, so it may have printed.</summary>
	internal bool IsDocumentFetched { get; init; }

	/// <summary>Gets a value indicating whether the office said it has the whole document.</summary>
	internal bool IsDocumentAcknowledged { get; init; }

	/// <summary>Gets a value indicating whether the application cancelled the job while the office had it.</summary>
	internal bool IsCancelRequested { get; init; }

	/// <summary>Gets how many sides have printed, if the office said.</summary>
	internal int? Impressions { get; init; }

	/// <summary>Gets how many sheets have printed, if the office said.</summary>
	internal int? Sheets { get; init; }

	/// <summary>Gets the job's number.</summary>
	internal int Id
	{
		get
		{
			return this.Stored.JobId;
		}
	}

	/// <summary>Gets a value indicating whether the job has finished, however it ended.</summary>
	internal bool IsFinished
	{
		get
		{
			return this.State is CloudJobState.Canceled or CloudJobState.Aborted or CloudJobState.Completed or CloudJobState.Unknown;
		}
	}

	/// <summary>Gets a value indicating whether an office can take the job.</summary>
	internal bool IsFetchable
	{
		get
		{
			return this.State == CloudJobState.Pending && this.DeviceId is null;
		}
	}

	/// <summary>
	/// Ends the job.
	/// </summary>
	/// <param name="state">How it ended.</param>
	/// <param name="reasons">IPP's keywords for why.</param>
	/// <param name="message">More on that, in words.</param>
	/// <param name="now">When.</param>
	/// <returns>The job, finished.</returns>
	internal CloudJob Finish(CloudJobState state, IReadOnlyList<string> reasons, string? message, DateTimeOffset now)
	{
		// Nobody collects it any more, and its settings would be kept in memory for as long as it can be asked about
		return this with { State = state, Reasons = reasons, Message = message, FinishedAt = now, Ticket = [] };
	}
}
