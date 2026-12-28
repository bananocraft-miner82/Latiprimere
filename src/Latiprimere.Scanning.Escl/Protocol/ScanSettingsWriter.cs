using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Latiprimere.Scanning.Escl.Protocol;

/// <summary>
/// Writes what a scan is asked for with, <c>ScanSettings</c>: its elements, and their order, are those Apple's client
/// sends (docs/scanning-sources.md, source A).
/// </summary>
internal static class ScanSettingsWriter
{
	/// <summary>
	/// Writes a scan's settings.
	/// </summary>
	/// <param name="options">How to scan, with nothing left to the scanner.</param>
	/// <param name="source">What the scanner does from there.</param>
	/// <param name="version">The version of eSCL it speaks.</param>
	/// <returns>The XML, in UTF-8.</returns>
	internal static byte[] Write(ScanOptions options, EsclSource source, string version)
	{
		XNamespace scan = EsclXml.Scan;
		XNamespace pwg = EsclXml.Pwg;
		int resolution = options.Resolution ?? ScanOptions.PreferredResolution;
		int width = options.MediaSize is null ? source.Width.Maximum : EsclSource.ToUnits(options.MediaSize.WidthMillimeters, source.Width);
		int height = options.MediaSize is null ? source.Height.Maximum : EsclSource.ToUnits(options.MediaSize.HeightMillimeters, source.Height);
		bool isFromFeeder = options.Source == ScanSource.Feeder;

		XElement settings = new XElement
		(
			scan + "ScanSettings",
			new XAttribute(XNamespace.Xmlns + "scan", scan.NamespaceName),
			new XAttribute(XNamespace.Xmlns + "pwg", pwg.NamespaceName),
			new XElement(pwg + "Version", version),
			new XElement
			(
				pwg + "ScanRegions",
				new XAttribute(pwg + "MustHonor", "true"),
				new XElement
				(
					pwg + "ScanRegion",
					new XElement(pwg + "ContentRegionUnits", "escl:ThreeHundredthsOfInches"),
					new XElement(pwg + "Width", width),
					new XElement(pwg + "Height", height),
					new XElement(pwg + "XOffset", 0),
					new XElement(pwg + "YOffset", 0)
				)
			),
			new XElement(pwg + "DocumentFormat", EsclNames.FromFormat(options.Format)),
			new XElement(pwg + "InputSource", isFromFeeder ? "Feeder" : "Platen"),
			new XElement(scan + "ColorMode", EsclNames.FromColorMode(options.ColorMode)),
			new XElement(scan + "XResolution", resolution),
			new XElement(scan + "YResolution", resolution),
			// Left out for the glass, as some scanners refuse it there
			isFromFeeder ? new XElement(scan + "Duplex", options.Duplex) : null
		);

		using MemoryStream stream = new MemoryStream();

		// Without a byte order mark, which nothing says scanners take
		using (XmlWriter writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), Indent = true }))
		{
			settings.Save(writer);
		}

		return stream.ToArray();
	}
}
