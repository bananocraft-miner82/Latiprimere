using System.Diagnostics.CodeAnalysis;
using SharpIpp.Protocol;
using SharpIpp.Protocol.Models;

namespace Latiprimere.Ipp.Raw;

/// <summary>
/// What both ends of cloud printing need to read and write IPP messages with SharpIppNext in their raw form: its typed
/// one refuses some valid requests, and leaves out attributes it doesn't know (ADR 0094, CP-2).
/// </summary>
internal static class IppRawProtocol
{
	/// <summary>
	/// The MIME type of an IPP message.
	/// </summary>
	internal const string ContentType = "application/ipp";

	/// <summary>
	/// The most a message can hold, before its document.
	/// </summary>
	internal const int MaxMessageBytes = 2 * 1024 * 1024;

	/// <summary>
	/// The most attributes in a message; a printer's paper sizes can be thousands.
	/// </summary>
	internal const int MaxAttributes = 50_000;

	private const int OwnAttributes = 10;  // More than a message has besides those given

	/// <summary>
	/// The version of IPP that messages are sent in.
	/// </summary>
	internal static readonly IppVersion Version = new IppVersion(2, 0);

	/// <summary>
	/// Creates what reads and writes messages, with its limits, leaving a document unread.
	/// </summary>
	/// <returns>The protocol.</returns>
	internal static IppProtocol Create()
	{
		return new IppProtocol
		{
			ReadDocumentStream        = false,
			MaxMessageAttributesCount = IppRawProtocol.MaxAttributes,
			MaxMessageAttributesBytes = IppRawProtocol.MaxMessageBytes
		};
	}

	/// <summary>
	/// Creates the attributes every message starts with.
	/// </summary>
	/// <returns>The attributes.</returns>
	internal static IppAttributeSet CreateOperationAttributes()
	{
		return new IppAttributeSet()
			.Add(Tag.Charset, "attributes-charset", "utf-8")
			.Add(Tag.NaturalLanguage, "attributes-natural-language", "en");
	}

	/// <summary>
	/// Writes a request, without a document.
	/// </summary>
	/// <param name="message">The request.</param>
	/// <returns>Its bytes.</returns>
	internal static async Task<byte[]> ToBytesAsync(IppRequestMessage message)
	{
		using MemoryStream stream = new MemoryStream();
		await IppRawProtocol.Create().WriteIppRequestAsync(message, stream, writeDocument: false, CancellationToken.None).ConfigureAwait(false);

		return stream.ToArray();
	}

	/// <summary>
	/// Writes attributes on their own, to store them, as a message with one group.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <returns>The message.</returns>
	/// <exception cref="FormatException">They are more than could be read again.</exception>
	internal static async Task<byte[]> ToBytesAsync(IppAttributeSet attributes)
	{
		List<IppAttribute> list = attributes.ToList();

		if (list.Count > IppRawProtocol.MaxAttributes - IppRawProtocol.OwnAttributes)
		{
			throw new FormatException("There are too many attributes.");
		}

		IppRequestMessage message = new IppRequestMessage { Version = IppRawProtocol.Version, IppOperation = IppOperation.GetPrinterAttributes, RequestId = 1 };
		message.OperationAttributes.AddRange(IppRawProtocol.CreateOperationAttributes().ToList());
		message.PrinterAttributes.AddRange(list);
		byte[] bytes = await IppRawProtocol.ToBytesAsync(message).ConfigureAwait(false);

		return bytes.Length > IppRawProtocol.MaxMessageBytes ? throw new FormatException("The attributes are too large.") : bytes;
	}

	/// <summary>
	/// Reads attributes that <see cref="ToBytesAsync(IppAttributeSet)"/> wrote.
	/// </summary>
	/// <param name="bytes">The message.</param>
	/// <returns>The attributes.</returns>
	/// <exception cref="FormatException">The message can't be read.</exception>
	[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "SharpIppNext doesn't say what it throws for bytes it can't read.")]
	internal static async Task<IppAttributeSet> FromBytesAsync(byte[] bytes)
	{
		using MemoryStream stream = new MemoryStream(bytes);

		try
		{
			IIppRequestMessage message = await IppRawProtocol.Create().ReadIppRequestAsync(stream, CancellationToken.None).ConfigureAwait(false);

			return IppAttributeSet.Read(message.PrinterAttributes);
		}
		catch (Exception exception) when (exception is not FormatException)
		{
			throw new FormatException("The attributes can't be read.", exception);
		}
	}
}
