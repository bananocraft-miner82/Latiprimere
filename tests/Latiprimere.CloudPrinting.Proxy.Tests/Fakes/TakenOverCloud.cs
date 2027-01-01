using System.Buffers.Binary;
using System.Text;
using Microsoft.AspNetCore.Http;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Proxy.Tests.Fakes;

/// <summary>
/// Changes what our own cloud end answers into what one that was taken over could.
/// </summary>
internal static class TakenOverCloud
{
	private const byte EndOfAttributes = 3;  // IPP's tag before the document

	/// <summary>
	/// Changes the answers to an operation.
	/// </summary>
	/// <param name="operation">The operation.</param>
	/// <param name="change">Changes an answer's bytes.</param>
	/// <returns>What to intercept requests with.</returns>
	internal static Func<IppOperation, HttpContext, Func<Task>, Task> Answer(IppOperation operation, Func<byte[], byte[]> change)
	{
		return async (asked, context, next) =>
		{
			if (asked != operation)
			{
				await next().ConfigureAwait(false);

				return;
			}

			Stream body = context.Response.Body;
			using MemoryStream answer = new MemoryStream();
			context.Response.Body = answer;

			try
			{
				await next().ConfigureAwait(false);
			}
			finally
			{
				context.Response.Body = body;
			}

			byte[] changed = change(answer.ToArray());
			context.Response.ContentLength = changed.Length;
			await body.WriteAsync(changed, context.RequestAborted).ConfigureAwait(false);
		};
	}

	/// <summary>
	/// Changes every value that is a text into another.
	/// </summary>
	/// <param name="answer">The answer.</param>
	/// <param name="from">The text.</param>
	/// <param name="to">The other.</param>
	/// <returns>The answer, changed.</returns>
	internal static byte[] ChangeText(byte[] answer, string from, string to)
	{
		byte[] old = TakenOverCloud.WithLength(from);
		List<byte> changed = [];
		int read = 0;

		while (answer.AsSpan(read).IndexOf(old) is int found and >= 0)
		{
			changed.AddRange(answer.AsSpan(read, found));
			changed.AddRange(TakenOverCloud.WithLength(to));
			read += found + old.Length;
		}

		return read == 0 ? throw new InvalidOperationException($"The answer hasn't got {from}.") : [.. changed, .. answer.AsSpan(read)];
	}

	/// <summary>
	/// Changes the document.
	/// </summary>
	/// <param name="answer">The answer, with <see cref="Server.Tests.Fakes.CloudTestHost.Pdf"/> as its document.</param>
	/// <param name="document">The other document.</param>
	/// <returns>The answer, changed.</returns>
	internal static byte[] ChangeDocument(byte[] answer, byte[] document)
	{
		int end = answer.AsSpan().LastIndexOf(Server.Tests.Fakes.CloudTestHost.Pdf);

		return end < 0 ? throw new InvalidOperationException("The answer hasn't got the document.") : [.. answer.AsSpan(0, end), .. document];
	}

	/// <summary>
	/// Adds an attribute to the last group of an answer without a document.
	/// </summary>
	/// <param name="answer">The answer.</param>
	/// <param name="tag">The attribute's tag.</param>
	/// <param name="name">Its name.</param>
	/// <param name="value">Its value.</param>
	/// <returns>The answer, changed.</returns>
	internal static byte[] AddAttribute(byte[] answer, Tag tag, string name, string value)
	{
		return answer[^1] != TakenOverCloud.EndOfAttributes
			? throw new InvalidOperationException("The answer has a document.")
			: [.. answer.AsSpan(0, answer.Length - 1), (byte)tag, .. TakenOverCloud.WithLength(name), .. TakenOverCloud.WithLength(value), TakenOverCloud.EndOfAttributes];
	}

	/// <summary>
	/// Encodes a text as IPP does, after its length.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The bytes.</returns>
	private static byte[] WithLength(string text)
	{
		byte[] length = new byte[2];
		byte[] bytes = Encoding.UTF8.GetBytes(text);
		BinaryPrimitives.WriteInt16BigEndian(length, (short)bytes.Length);

		return [.. length, .. bytes];
	}
}
