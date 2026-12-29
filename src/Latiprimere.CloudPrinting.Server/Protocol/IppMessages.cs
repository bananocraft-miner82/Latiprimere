using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using Latiprimere.Ipp.Raw;
using Microsoft.AspNetCore.Http;
using SharpIpp;
using SharpIpp.Protocol;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Protocol;

/// <summary>
/// Reads and writes IPP messages with SharpIppNext, in their raw form: its typed one refuses some valid requests, and
/// leaves out attributes it doesn't know (ADR 0094, CP-2).
/// </summary>
internal static class IppMessages
{
	private const int RequestIdOffset = 4;  // After the version and the status (RFC 8010, 3.1.1)

	/// <summary>
	/// Reads a request, leaving its document in the stream.
	/// </summary>
	/// <param name="stream">The stream.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The request.</returns>
	/// <exception cref="FormatException">It isn't a request that can be read.</exception>
	/// <exception cref="BadHttpRequestException">It is over a limit, or the connection failed.</exception>
	[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The bytes come from the internet, and SharpIppNext doesn't say what it throws for ones it can't read.")]
	internal static async Task<CloudRequest> ReadRequestAsync(Stream stream, CancellationToken cancellationToken)
	{
		IIppRequestMessage message;

		try
		{
			message = await new SharpIppServer(IppRawProtocol.Create()).ReceiveRawRequestAsync(stream, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			// The connection's own failures, such as a body over the limit, come wrapped in SharpIppNext's
			if ((exception as BadHttpRequestException ?? exception.InnerException as BadHttpRequestException) is { } refused)
			{
				throw new BadHttpRequestException(refused.Message, refused.StatusCode, exception);
			}

			throw new FormatException("The request can't be read.", exception);
		}

		return new CloudRequest
		{
			Version                = message.Version,
			Operation              = message.IppOperation,
			RequestId              = message.RequestId,
			OperationAttributes    = IppAttributeSet.Read(message.OperationAttributes),
			JobAttributes          = IppAttributeSet.Read(message.JobAttributes),
			DocumentAttributes     = IppAttributeSet.Read(message.DocumentAttributes),
			PrinterAttributes      = IppAttributeSet.Read(message.PrinterAttributes),
			SubscriptionAttributes = IppAttributeSet.Read(message.SubscriptionAttributes),
			Document               = stream
		};
	}

	/// <summary>
	/// Writes an answer, without its document.
	/// </summary>
	/// <param name="answer">The answer.</param>
	/// <param name="request">The request it answers.</param>
	/// <returns>The answer's bytes, made whole, so one that can't be written doesn't leave half of itself behind.</returns>
	internal static async Task<byte[]> ToBytesAsync(CloudAnswer answer, CloudRequest request)
	{
		IppResponseMessage message = new IppResponseMessage
		{
			Version    = request.HasKnownVersion ? request.Version : IppRawProtocol.Version,
			RequestId  = Math.Max(1, request.RequestId),
			StatusCode = answer.Status
		};

		IppAttributeSet operation = IppRawProtocol.CreateOperationAttributes();

		if (answer.StatusMessage is not null)
		{
			operation.Add(Tag.TextWithoutLanguage, "status-message", answer.StatusMessage);
		}

		foreach (string name in answer.OperationAttributes.Names)
		{
			operation.Copy(answer.OperationAttributes, name);
		}

		IppMessages.AddGroups(message, operation, answer);

		using MemoryStream buffer = new MemoryStream();
		await new SharpIppServer(IppRawProtocol.Create()).SendRawResponseAsync(message, buffer, CancellationToken.None).ConfigureAwait(false);

		// SharpIppNext doesn't write a number that isn't valid, but whoever sent it must get it back (RFC 8011, 4.1.1)
		byte[] bytes = buffer.ToArray();
		BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(IppMessages.RequestIdOffset), request.RequestId);

		return bytes;
	}

	/// <summary>
	/// Tells whether a job's attributes can be passed on in an answer. SharpIppNext reads values that are longer than IPP
	/// allows, but doesn't write them, so a job that has one could never be collected.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <param name="request">The request they came in.</param>
	/// <param name="maxBytes">The most bytes the answer can have.</param>
	/// <returns>Whether they can.</returns>
	[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "SharpIppNext doesn't say what it throws for a value it can't write.")]
	internal static async Task<bool> CanPassOnAsync(IppAttributeSet attributes, CloudRequest request, int maxBytes)
	{
		CloudAnswer answer = new CloudAnswer();
		answer.JobAttributes.Add(attributes);

		try
		{
			return (await IppMessages.ToBytesAsync(answer, request).ConfigureAwait(false)).Length <= maxBytes;
		}
		catch (Exception)
		{
			return false;
		}
	}

	/// <summary>
	/// Adds an answer's groups to its message.
	/// </summary>
	/// <param name="message">The message.</param>
	/// <param name="operation">The operation attributes.</param>
	/// <param name="answer">The answer.</param>
	private static void AddGroups(IppResponseMessage message, IppAttributeSet operation, CloudAnswer answer)
	{
		message.OperationAttributes.Add(operation.ToList());
		IppMessages.AddGroups(message.UnsupportedAttributes, answer.UnsupportedAttributes);
		IppMessages.AddGroups(message.PrinterAttributes, answer.PrinterAttributes);
		IppMessages.AddGroups(message.JobAttributes, answer.JobAttributes);
		IppMessages.AddGroups(message.DocumentAttributes, answer.DocumentAttributes);
		IppMessages.AddGroups(message.SubscriptionAttributes, answer.SubscriptionAttributes);
		IppMessages.AddGroups(message.EventNotificationAttributes, answer.EventAttributes);
	}

	/// <summary>
	/// Adds an answer's groups that have anything in them.
	/// </summary>
	/// <param name="target">Where to add them.</param>
	/// <param name="groups">The groups.</param>
	private static void AddGroups(List<List<IppAttribute>> target, IEnumerable<IppAttributeSet> groups)
	{
		target.AddRange(groups.Where(group => group.Names.Count > 0).Select(group => group.ToList()));
	}
}
