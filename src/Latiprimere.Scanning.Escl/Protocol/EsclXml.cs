using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Latiprimere.Scanning.Escl.Protocol;

/// <summary>
/// Reads scanners' XML. A scanner isn't trusted, so document types and external entities are refused.
/// </summary>
/// <remarks>
/// Elements are found by name alone, whatever their namespace, as makers put the same one in different namespaces
/// (docs/scanning-sources.md).
/// </remarks>
internal static class EsclXml
{
	/// <summary>The namespace most elements are in.</summary>
	internal static readonly XNamespace Scan = "http://schemas.hp.com/imaging/escl/2011/05/03";

	/// <summary>The Printer Working Group's namespace, which the rest are in.</summary>
	internal static readonly XNamespace Pwg = "http://www.pwg.org/schemas/2010/12/sm";

	/// <summary>
	/// Reads an answer.
	/// </summary>
	/// <param name="content">The answer, already held to a size.</param>
	/// <param name="rootName">The name its root must have.</param>
	/// <returns>The root.</returns>
	/// <exception cref="XmlException">It isn't XML, has a document type, or has another root.</exception>
	internal static XElement Read(Stream content, string rootName)
	{
		XmlReaderSettings settings = new XmlReaderSettings
		{
			DtdProcessing  = DtdProcessing.Prohibit,
			XmlResolver    = null,
			IgnoreComments = true
		};

		using XmlReader reader = XmlReader.Create(content, settings);
		XElement? root = XDocument.Load(reader).Root;

		return root?.Name.LocalName == rootName ? root : throw new XmlException($"The root is '{root?.Name.LocalName}', not '{rootName}'.");
	}

	/// <summary>
	/// Finds the elements with a name, at any depth.
	/// </summary>
	/// <param name="parent">Where to look.</param>
	/// <param name="name">The name.</param>
	/// <returns>The elements, in order.</returns>
	internal static IEnumerable<XElement> FindAll(XElement parent, string name)
	{
		return parent.Descendants().Where(element => element.Name.LocalName == name);
	}

	/// <summary>
	/// Gets the text of the first element with a name, at any depth.
	/// </summary>
	/// <param name="parent">Where to look.</param>
	/// <param name="name">The name.</param>
	/// <returns>Its text, or <see langword="null"/> if there is none or it is blank.</returns>
	internal static string? GetText(XElement parent, string name)
	{
		string? text = EsclXml.FindAll(parent, name).FirstOrDefault()?.Value.Trim();

		return string.IsNullOrEmpty(text) ? null : text;
	}

	/// <summary>
	/// Gets the whole number in the first element with a name, at any depth.
	/// </summary>
	/// <param name="parent">Where to look.</param>
	/// <param name="name">The name.</param>
	/// <returns>The number, or <see langword="null"/> if there is none, or it is negative or too large.</returns>
	internal static int? GetNumber(XElement parent, string name)
	{
		return int.TryParse(EsclXml.GetText(parent, name), NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : null;
	}
}
