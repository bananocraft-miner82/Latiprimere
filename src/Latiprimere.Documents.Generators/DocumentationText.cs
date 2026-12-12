using System;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Latiprimere.Documents.Generators;

/// <summary>
/// Reads a property's documentation comment as plain text, for a model description (ADR 0081, D9).
/// </summary>
internal static class DocumentationText
{
	/// <summary>The longest summary kept, in characters; a longer one is cut, ending in an ellipsis.</summary>
	public const int MaxLength = 1000;

	/// <summary>
	/// Gets a property's <c>summary</c> as plain text: a reference as its name, white space run together.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <returns>The text, or <see langword="null"/> if there's none, or the comment can't be read.</returns>
	public static string? Summary(IPropertySymbol property)
	{
		string? xml = property.GetDocumentationCommentXml(expandIncludes: false);

		if (string.IsNullOrWhiteSpace(xml))
		{
			return null;
		}

		try
		{
			XElement? summary = XElement.Parse(xml).Element("summary");

			if (summary is null)
			{
				return null;
			}

			StringBuilder text = new StringBuilder();
			DocumentationText.Append(summary, text);
			string plain = string.Join(" ", text.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

			return plain.Length == 0 ? null
				: plain.Length > DocumentationText.MaxLength ? plain.Substring(0, DocumentationText.MaxLength - 1) + "…"
				: plain;
		}
		catch (XmlException)
		{
			return null;
		}
	}

	/// <summary>
	/// Appends an element's text, with each reference as the name it refers to.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="text">Where the text goes.</param>
	private static void Append(XElement element, StringBuilder text)
	{
		foreach (XNode node in element.Nodes())
		{
			switch (node)
			{
				case XText part:
					text.Append(part.Value);
					break;

				case XElement child when (string?)child.Attribute("cref") is string cref && !child.Nodes().Any():
					// "T:Shop.Order" or "P:Shop.Order.Number" as Number
					string name = cref.Substring(cref.IndexOf(':') + 1);
					int generic = name.IndexOf('`');
					name = generic < 0 ? name : name.Substring(0, generic);
					int open = name.IndexOf('(');
					name = open < 0 ? name : name.Substring(0, open);
					text.Append(name.Substring(name.LastIndexOf('.') + 1));
					break;

				case XElement child when ((string?)child.Attribute("langword") ?? (string?)child.Attribute("name")) is string word && !child.Nodes().Any():
					text.Append(word);
					break;

				case XElement child:
					DocumentationText.Append(child, text);
					break;
			}
		}
	}
}
