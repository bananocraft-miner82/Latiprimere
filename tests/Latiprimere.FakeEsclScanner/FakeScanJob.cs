namespace Latiprimere.FakeEsclScanner;

/// <summary>
/// A scan the fake scanner has started.
/// </summary>
internal sealed class FakeScanJob
{
	/// <summary>Gets the last part of its address: a number, or a <c>urn:uuid:</c>.</summary>
	public required string Id { get; init; }

	/// <summary>Gets how it was asked for.</summary>
	public required FakeScanSettings Settings { get; init; }

	/// <summary>Gets when it started.</summary>
	public required DateTimeOffset StartedAt { get; init; }

	/// <summary>Gets or sets its state: <c>Processing</c>, <c>Completed</c>, <c>Canceled</c> or <c>Aborted</c>.</summary>
	public string State { get; set; } = "Processing";

	/// <summary>Gets or sets why it ended, or <see langword="null"/> where no source says.</summary>
	public string? EndReason { get; set; }

	/// <summary>Gets or sets how many sides of paper have been scanned.</summary>
	public int Images { get; set; }

	/// <summary>Gets or sets how many documents have been given: fewer than the images as PDF.</summary>
	public int Documents { get; set; }

	/// <summary>Gets or sets how many times the next page has been answered as not ready.</summary>
	public int NotReadyAnswers { get; set; }

	/// <summary>Gets or sets a value indicating whether the sheet in hand still has its other side to give.</summary>
	public bool HasOtherSide { get; set; }

	/// <summary>Gets a value indicating whether it is still going on.</summary>
	public bool IsActive
	{
		get
		{
			return this.State == "Processing";
		}
	}
}
