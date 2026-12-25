namespace Latiprimere;

/// <summary>
/// The checks every print system makes of the documents of a job, before anything is read or sent (ADR 0087).
/// </summary>
internal static class DocumentListChecks
{
	/// <summary>
	/// Checks a job's documents: there is at least one, none is null, and no two read the same stream, which can be read
	/// only once. The same document twice reads the same stream too.
	/// </summary>
	/// <param name="documents">The documents.</param>
	/// <param name="paramName">The parameter's name, for the exception.</param>
	/// <exception cref="ArgumentNullException"><paramref name="documents"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">There are none, one is null, or two read the same stream.</exception>
	internal static void Check(IReadOnlyList<PrintContent> documents, string paramName)
	{
		ArgumentNullException.ThrowIfNull(documents, paramName);

		if (documents.Count == 0)
		{
			throw new ArgumentException(JobMessages.DocumentListEmpty, paramName);
		}

		Dictionary<Stream, int> positions = new Dictionary<Stream, int>(documents.Count, ReferenceEqualityComparer.Instance);

		for (int index = 0; index < documents.Count; index++)
		{
			PrintContent? document = documents[index];

			if (document is null)
			{
				throw new ArgumentException(JobMessages.FormatDocumentListHoldsNull(index + 1), paramName);
			}

			if (!positions.TryAdd(document.Content, index))
			{
				throw new ArgumentException(JobMessages.FormatDocumentListHoldsDuplicate(positions[document.Content] + 1, index + 1), paramName);
			}
		}
	}
}
