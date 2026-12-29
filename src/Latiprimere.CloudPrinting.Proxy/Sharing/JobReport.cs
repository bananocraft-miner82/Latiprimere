using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Proxy.Sharing;

/// <summary>
/// How a job stands in the office, as the cloud end is told.
/// </summary>
internal sealed record JobReport
{
	/// <summary>
	/// Gets the state.
	/// </summary>
	internal required PrintJobState State { get; init; }

	/// <summary>
	/// Gets whether nothing more will be known of it.
	/// </summary>
	internal bool IsFinal { get; init; }

	/// <summary>
	/// Gets what to say of it, or <see langword="null"/>.
	/// </summary>
	internal string? Message { get; init; }

	/// <summary>
	/// Gets the printer's reasons for the state, as IPP keywords.
	/// </summary>
	internal IReadOnlyList<string> Reasons { get; init; } = [];

	/// <summary>
	/// Gets how many impressions have been made, or <see langword="null"/>.
	/// </summary>
	internal int? Impressions { get; init; }

	/// <summary>
	/// Gets how many sheets have been printed, or <see langword="null"/>.
	/// </summary>
	internal int? Sheets { get; init; }

	/// <summary>
	/// Gets the state as IPP numbers it.
	/// </summary>
	internal int IppState
	{
		get
		{
			return this.State switch
			{
				PrintJobState.Pending    => 3,
				PrintJobState.Held       => 4,
				PrintJobState.Stopped    => 6,
				PrintJobState.Canceled   => 7,
				PrintJobState.Aborted    => 8,
				PrintJobState.Completed  => 9,
				_                        => 5
			};
		}
	}

	/// <summary>
	/// Adds the report to a request's job attributes.
	/// </summary>
	/// <param name="set">The attributes.</param>
	internal void AddTo(IppAttributeSet set)
	{
		// IPP has no state for this, but every attribute can be unknown (RFC 8011, 5.1)
		if (this is { State: PrintJobState.Unknown, IsFinal: true })
		{
			set.AddUnknown("output-device-job-state");
		}
		else
		{
			set.Add(Tag.Enum, "output-device-job-state", this.IppState);
		}

		foreach (string reason in this.Reasons.DefaultIfEmpty("none"))
		{
			set.Add(Tag.Keyword, "output-device-job-state-reasons", reason);
		}

		if (IppText.Clean(this.Message, 1023) is { } message)
		{
			set.Add(Tag.TextWithoutLanguage, "output-device-job-state-message", message);
		}

		if (this.Impressions is int impressions and >= 0)
		{
			set.Add(Tag.Integer, "job-impressions-completed", impressions);
		}

		if (this.Sheets is int sheets and >= 0)
		{
			set.Add(Tag.Integer, "job-media-sheets-completed", sheets);
		}
	}

	/// <summary>
	/// Tells whether another report says the same.
	/// </summary>
	/// <param name="other">The other.</param>
	/// <returns>Whether it does.</returns>
	internal bool SaysTheSame(JobReport? other)
	{
		return other is not null && this with { Reasons = other.Reasons } == other && this.Reasons.SequenceEqual(other.Reasons, StringComparer.Ordinal);
	}
}
