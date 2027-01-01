using Latiprimere.CloudPrinting.Server.Protocol;
using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;
using IppRange = SharpIpp.Protocol.Models.Range;

namespace Latiprimere.CloudPrinting.Server.Operations;

/// <summary>
/// The settings of a client's job, divided into those its printer has and those it hasn't. IPP software sends many that a
/// printer may not know, and expects those to be left out and named in the answer (RFC 8011, 4.1.7). Passed on, the office
/// would refuse the job for them, when the client may no longer be looking.
/// </summary>
internal sealed class ClientJobSettings
{
	private const string PrintDarkness = "print-darkness";  // Its printer lists how many levels it has, not which

	private static readonly string[] NoDelay = ["no-hold", "no-delay-output"];

	/// <summary>
	/// Initialises a new instance of the <see cref="ClientJobSettings"/> class.
	/// </summary>
	/// <param name="taken">Those the printer has.</param>
	/// <param name="ignored">Those it hasn't.</param>
	private ClientJobSettings(IppAttributeSet taken, IppAttributeSet ignored)
	{
		this.Taken = taken;
		this.Ignored = ignored;
	}

	/// <summary>Gets the settings the printer has.</summary>
	internal IppAttributeSet Taken { get; }

	/// <summary>Gets those it hasn't, as an answer names them.</summary>
	internal IppAttributeSet Ignored { get; }

	/// <summary>
	/// Divides a job's settings.
	/// </summary>
	/// <param name="request">The job.</param>
	/// <param name="printer">What is said of the printer.</param>
	/// <returns>The settings.</returns>
	internal static ClientJobSettings Divide(CloudRequest request, IppAttributeSet printer)
	{
		IReadOnlyList<string> settings = printer.GetTexts("job-creation-attributes-supported");
		IppAttributeSet taken = new IppAttributeSet();
		IppAttributeSet ignored = new IppAttributeSet();

		foreach (string name in request.JobAttributes.Names)
		{
			// A delay that isn't one says nothing; one that is has been refused by now
			if (ClientJobSettings.NoDelay.Contains(request.JobAttributes.GetText(name)))
			{
				continue;
			}

			string supported = name + "-supported";

			if (settings.Count > 0 ? !settings.Contains(name, StringComparer.Ordinal) : !printer.Has(supported))
			{
				ignored.AddUnsupported(name);

				continue;
			}

			IReadOnlyList<IppAttribute> values = request.JobAttributes.GetPlainAttributes(name);

			// What is in a collection, such as a paper size, is for the office to judge
			if (values.Count == 0 || name == ClientJobSettings.PrintDarkness)
			{
				taken.Copy(request.JobAttributes, name);

				continue;
			}

			foreach (IppAttribute value in values)
			{
				(ClientJobSettings.IsSupported(value.Value, printer, supported) ? taken : ignored).Add(name, value);
			}
		}

		return new ClientJobSettings(taken, ignored);
	}

	/// <summary>
	/// Tells whether the job is only to be printed with settings that the printer hasn't.
	/// </summary>
	/// <param name="request">The job.</param>
	/// <returns>Whether it is.</returns>
	internal bool AreNeeded(CloudRequest request)
	{
		return this.Ignored.Names.Count > 0
			&& (request.OperationAttributes.IsTrue("ipp-attribute-fidelity")
				|| request.OperationAttributes.GetTexts("job-mandatory-attributes").Any(this.Ignored.Has));
	}

	/// <summary>
	/// Checks whether a printer lists a value.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <param name="printer">What is said of the printer.</param>
	/// <param name="name">The attribute that lists the values.</param>
	/// <returns>Whether it does, or doesn't list any of that kind.</returns>
	private static bool IsSupported(object value, IppAttributeSet printer, string name)
	{
		switch (value)
		{
			case string or StringWithLanguage:
				string text = value is StringWithLanguage worded ? worded.Value : (string)value;
				IReadOnlyList<string> texts = printer.GetTexts(name);

				// A size of the client's own is a name that isn't listed; the office knows whether it fits
				return texts.Count == 0
					|| texts.Contains(text, StringComparer.Ordinal)
					|| (text.StartsWith("custom_", StringComparison.Ordinal) && texts.Any(listed => listed.StartsWith("custom_min_", StringComparison.Ordinal) || listed.StartsWith("roll_min_", StringComparison.Ordinal)));

			case int number:
				IReadOnlyList<IppRange> ranges = printer.GetRanges(name);

				return ranges.Count == 0 || ranges.Any(range => number >= range.Lower && number <= range.Upper);

			case IppRange:
				return printer.GetPlainAttributes(name) is not [{ Value: false }];

			case Resolution:
				return printer.GetPlainAttributes(name).Any(listed => listed.Value.Equals(value));

			default:
				return true;
		}
	}
}
