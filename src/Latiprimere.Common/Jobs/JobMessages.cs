using System.Globalization;
using System.Resources;

namespace Latiprimere;

/// <summary>
/// The messages of the checks of a job's documents, read from <c>JobMessages.resx</c> beside it, which each library
/// that links this area embeds under the same name (ADR 0085, D5). Written by hand, as the source generator can't name
/// a class for a file outside the project.
/// </summary>
internal static class JobMessages
{
	/// <summary>The embedded resources.</summary>
	private static readonly ResourceManager Resources = new ResourceManager("Latiprimere.Common.Jobs.JobMessages", typeof(JobMessages).Assembly);

	/// <summary>Gets the message for a job without documents.</summary>
	internal static string DocumentListEmpty
	{
		get
		{
			return JobMessages.Get(nameof(JobMessages.DocumentListEmpty));
		}
	}

	/// <summary>Formats the message for a document that is null.</summary>
	/// <param name="position">Its position, counted from 1.</param>
	/// <returns>The message.</returns>
	internal static string FormatDocumentListHoldsNull(object? position)
	{
		return string.Format(CultureInfo.CurrentCulture, JobMessages.Get("DocumentListHoldsNull"), position);
	}

	/// <summary>Formats the message for two documents that read the same stream.</summary>
	/// <param name="first">The first one's position, counted from 1.</param>
	/// <param name="second">The second one's position, counted from 1.</param>
	/// <returns>The message.</returns>
	internal static string FormatDocumentListHoldsDuplicate(object? first, object? second)
	{
		return string.Format(CultureInfo.CurrentCulture, JobMessages.Get("DocumentListHoldsDuplicate"), first, second);
	}

	/// <summary>Reads one message.</summary>
	/// <param name="name">Its name.</param>
	/// <returns>The message.</returns>
	private static string Get(string name)
	{
		return JobMessages.Resources.GetString(name, CultureInfo.CurrentUICulture) ?? name;
	}
}
