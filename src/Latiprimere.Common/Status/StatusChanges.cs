namespace Latiprimere;

/// <summary>
/// Whether a job's or printer's status has changed in a way worth reporting, for the status watches of every print
/// system.
/// </summary>
internal static class StatusChanges
{
	/// <summary>
	/// Checks whether a job's status has changed in a way worth reporting: its timestamp always changes, so only the
	/// rest is compared.
	/// </summary>
	/// <param name="previous">The status last reported, or <see langword="null"/>.</param>
	/// <param name="current">The status just read.</param>
	/// <returns>Whether its state, whether it ended, its message, reasons or counts differ.</returns>
	internal static bool HasChanged(PrintJobStatus? previous, PrintJobStatus current)
	{
		return previous is null
			|| previous.State != current.State
			|| previous.IsEndUnknown != current.IsEndUnknown
			|| previous.StateMessage != current.StateMessage
			|| previous.PagesCompleted != current.PagesCompleted
			|| previous.ImpressionsCompleted != current.ImpressionsCompleted
			|| previous.SheetsCompleted != current.SheetsCompleted
			|| previous.ColorImpressionsCompleted != current.ColorImpressionsCompleted
			|| previous.MonochromeImpressionsCompleted != current.MonochromeImpressionsCompleted
			|| !previous.StateReasons.SequenceEqual(current.StateReasons, StringComparer.Ordinal);
	}

	/// <summary>
	/// Checks whether a printer's status has changed in a way worth reporting.
	/// </summary>
	/// <param name="previous">The status last reported, or <see langword="null"/>.</param>
	/// <param name="current">The status just read.</param>
	/// <returns>Whether its state, message, reasons, whether it accepts jobs, or its supplies differ.</returns>
	internal static bool HasChanged(PrinterStatus? previous, PrinterStatus current)
	{
		return previous is null
			|| previous.State != current.State
			|| previous.StateMessage != current.StateMessage
			|| previous.IsAcceptingJobs != current.IsAcceptingJobs
			|| !previous.StateReasons.SequenceEqual(current.StateReasons, StringComparer.Ordinal)
			|| !previous.Supplies.SequenceEqual(current.Supplies);
	}
}
