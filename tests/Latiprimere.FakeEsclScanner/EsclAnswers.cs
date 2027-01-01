using System.Globalization;
using System.Xml.Linq;

namespace Latiprimere.FakeEsclScanner;

/// <summary>
/// Writes a fake scanner's XML, with the elements and names the captured scanners use (docs/scanning-sources.md).
/// </summary>
internal static class EsclAnswers
{
	private static readonly XNamespace Scan = "http://schemas.hp.com/imaging/escl/2011/05/03"; // HP's namespace, which most elements are in
	private static readonly XNamespace Pwg = "http://www.pwg.org/schemas/2010/12/sm";          // The PWG's

	/// <summary>
	/// Writes what a scanner can do.
	/// </summary>
	/// <param name="profile">The scanner.</param>
	/// <returns>The XML.</returns>
	internal static string WriteCapabilities(FakeScannerProfile profile)
	{
		XElement root = EsclAnswers.CreateRoot("ScannerCapabilities", profile);
		root.Add(new XElement(EsclAnswers.Pwg + "MakeAndModel", profile.MakeAndModel), new XElement(EsclAnswers.Pwg + "SerialNumber", "00000000"));

		if (profile.Platen is not null)
		{
			root.Add(new XElement(EsclAnswers.Scan + "Platen", EsclAnswers.CreateSource("PlatenInputCaps", profile.Platen, profile)));
		}

		if (profile.FeederSimplex is not null)
		{
			XElement feeder = new XElement(EsclAnswers.Scan + "Adf", EsclAnswers.CreateSource("AdfSimplexInputCaps", profile.FeederSimplex, profile));

			if (profile.FeederDuplex is not null)
			{
				feeder.Add(EsclAnswers.CreateSource("AdfDuplexInputCaps", profile.FeederDuplex, profile));
			}

			feeder.Add(new XElement(EsclAnswers.Scan + "FeederCapacity", profile.FeederCapacity));
			root.Add(feeder);
		}

		return EsclAnswers.Write(root);
	}

	/// <summary>
	/// Writes a scanner's status.
	/// </summary>
	/// <param name="profile">The scanner.</param>
	/// <param name="state">Its state.</param>
	/// <param name="feederState">Its feeder's state, or <see langword="null"/> without one.</param>
	/// <param name="jobs">Its scans, the latest first.</param>
	/// <param name="path">Its path.</param>
	/// <param name="now">The time.</param>
	/// <returns>The XML.</returns>
	internal static string WriteStatus(FakeScannerProfile profile, string state, string? feederState, IEnumerable<FakeScanJob> jobs, string path, DateTimeOffset now)
	{
		XElement root = EsclAnswers.CreateRoot("ScannerStatus", profile);
		root.Add(new XElement(EsclAnswers.Pwg + "State", state));

		if (feederState is not null)
		{
			root.Add(new XElement(EsclAnswers.Scan + "AdfState", feederState));
		}

		root.Add(new XElement(EsclAnswers.Scan + "Jobs", jobs.Select(job => EsclAnswers.CreateJob(job, profile, path, now))));

		return EsclAnswers.Write(root);
	}

	/// <summary>
	/// Creates an answer's root, with both namespaces.
	/// </summary>
	/// <param name="name">Its name.</param>
	/// <param name="profile">The scanner.</param>
	/// <returns>The element.</returns>
	private static XElement CreateRoot(string name, FakeScannerProfile profile)
	{
		return new XElement
		(
			EsclAnswers.Scan + name,
			new XAttribute(XNamespace.Xmlns + "scan", EsclAnswers.Scan.NamespaceName),
			new XAttribute(XNamespace.Xmlns + "pwg", EsclAnswers.Pwg.NamespaceName),
			new XElement(EsclAnswers.Pwg + "Version", profile.Version)
		);
	}

	/// <summary>
	/// Creates what a scanner can do from one place.
	/// </summary>
	/// <param name="name">The element's name.</param>
	/// <param name="source">What it can do.</param>
	/// <param name="profile">The scanner.</param>
	/// <returns>The element.</returns>
	private static XElement CreateSource(string name, FakeScannerSource source, FakeScannerProfile profile)
	{
		XNamespace contentTypes = profile.HasPwgContentTypes ? EsclAnswers.Pwg : EsclAnswers.Scan;

		XElement settings = new XElement
		(
			EsclAnswers.Scan + "SettingProfile",
			EsclAnswers.CreateList("ColorModes", EsclAnswers.Scan + "ColorMode", source.ColorModes),
			EsclAnswers.CreateList("ContentTypes", contentTypes + "ContentType", ["Photo", "Text", "TextAndPhoto"]),
			EsclAnswers.CreateList("DocumentFormats", EsclAnswers.Pwg + "DocumentFormat", source.Formats),
			new XElement
			(
				EsclAnswers.Scan + "SupportedResolutions",
				new XElement
				(
					EsclAnswers.Scan + "DiscreteResolutions",
					source.Resolutions.Select
					(
						resolution => new XElement
						(
							EsclAnswers.Scan + "DiscreteResolution",
							new XElement(EsclAnswers.Scan + "XResolution", resolution.X),
							new XElement(EsclAnswers.Scan + "YResolution", resolution.Y)
						)
					)
				)
			)
		);

		return new XElement
		(
			EsclAnswers.Scan + name,
			new XElement(EsclAnswers.Scan + "MinWidth", source.Minimum.Width),
			new XElement(EsclAnswers.Scan + "MaxWidth", source.Maximum.Width),
			new XElement(EsclAnswers.Scan + "MinHeight", source.Minimum.Height),
			new XElement(EsclAnswers.Scan + "MaxHeight", source.Maximum.Height),
			new XElement(EsclAnswers.Scan + "SettingProfiles", settings),
			EsclAnswers.CreateList("SupportedIntents", EsclAnswers.Scan + profile.IntentElement, ["Document", "Photo", "Preview", "TextAndGraphic"])
		);
	}

	/// <summary>
	/// Creates an element with a list of values.
	/// </summary>
	/// <param name="name">The list's name.</param>
	/// <param name="itemName">Each value's name, with its namespace.</param>
	/// <param name="values">The values.</param>
	/// <returns>The element.</returns>
	private static XElement CreateList(string name, XName itemName, IEnumerable<string> values)
	{
		return new XElement(EsclAnswers.Scan + name, values.Select(value => new XElement(itemName, value)));
	}

	/// <summary>
	/// Creates a scan's part of the status.
	/// </summary>
	/// <param name="job">The scan.</param>
	/// <param name="profile">The scanner.</param>
	/// <param name="path">Its path.</param>
	/// <param name="now">The time.</param>
	/// <returns>The element.</returns>
	private static XElement CreateJob(FakeScanJob job, FakeScannerProfile profile, string path, DateTimeOffset now)
	{
		string reason = job.State switch
		{
			"Processing" => "JobScanningAndTransferring",
			"Completed"  => "JobCompletedSuccessfully",
			_            => job.EndReason ?? "None" // Of those that end badly, no source gives a jam's
		};

		return new XElement
		(
			EsclAnswers.Scan + "JobInfo",
			new XElement(EsclAnswers.Pwg + "JobUri", $"{path}/ScanJobs/{job.Id}"),
			new XElement(EsclAnswers.Pwg + "JobUuid", job.Id),
			new XElement(EsclAnswers.Scan + "Age", ((int)(now - job.StartedAt).TotalSeconds).ToString(CultureInfo.InvariantCulture)),
			new XElement(EsclAnswers.Pwg + "ImagesCompleted", job.Images),
			profile.ReportsImagesToTransfer ? new XElement(EsclAnswers.Pwg + "ImagesToTransfer", 0) : null,
			new XElement(EsclAnswers.Pwg + "JobState", job.State),
			new XElement(EsclAnswers.Pwg + "JobStateReasons", new XElement(EsclAnswers.Pwg + "JobStateReason", reason))
		);
	}

	/// <summary>
	/// Writes an answer.
	/// </summary>
	/// <param name="root">Its root.</param>
	/// <returns>The XML, with its declaration.</returns>
	private static string Write(XElement root)
	{
		return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + root;
	}
}
