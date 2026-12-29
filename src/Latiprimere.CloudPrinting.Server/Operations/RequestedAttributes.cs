using Latiprimere.CloudPrinting.Server.Protocol;
using Latiprimere.Ipp.Raw;

namespace Latiprimere.CloudPrinting.Server.Operations;

/// <summary>
/// Which attributes a request asks for, by name or by IPP's names for groups of them.
/// </summary>
internal static class RequestedAttributes
{
	private const string Name = "requested-attributes";
	private const string All = "all";
	private const string MediaDatabase = "media-col-database";  // Thousands of values, so only given when named (PWG 5100.7)

	/// <summary>
	/// Keeps what a request asks for of a printer or a job.
	/// </summary>
	/// <param name="attributes">What there is.</param>
	/// <param name="request">The request.</param>
	/// <param name="templateNames">Which of them belong to the group <c>job-template</c>.</param>
	/// <param name="defaults">What is given if the request doesn't say; <see langword="null"/> for everything.</param>
	/// <returns>What it asks for.</returns>
	internal static IppAttributeSet Select(IppAttributeSet attributes, CloudRequest request, Func<string, bool> templateNames, IReadOnlyList<string>? defaults = null)
	{
		IReadOnlyList<string> asked = request.OperationAttributes.GetTexts(RequestedAttributes.Name);

		if (asked.Count == 0)
		{
			asked = defaults ?? [RequestedAttributes.All];
		}

		HashSet<string> names = asked.ToHashSet(StringComparer.Ordinal);
		bool isAll = names.Contains(RequestedAttributes.All);
		bool isTemplate = names.Contains("job-template");
		bool isDescription = names.Contains("printer-description") || names.Contains("job-description") || names.Contains("job-status");

		return attributes.Where
		(
			name => names.Contains(name)
				|| (name != RequestedAttributes.MediaDatabase && (isAll || (templateNames(name) ? isTemplate : isDescription)))
		);
	}
}
