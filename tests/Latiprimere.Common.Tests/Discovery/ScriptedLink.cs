using System.Collections.Concurrent;
using System.Net;
using System.Threading.Channels;

namespace Latiprimere.Common.Tests.Discovery;

/// <summary>
/// A network whose devices answer as a script says.
/// </summary>
internal sealed class ScriptedLink : IDnsSdLink
{
	/// <summary>A device on this network, answering from multicast DNS's port.</summary>
	internal static readonly IPEndPoint Device = new IPEndPoint(IPAddress.Parse("192.168.1.20"), 5353);

	private readonly Channel<object> arriving = Channel.CreateUnbounded<object>(); // A message, or what goes wrong
	private readonly Func<ScriptedLink, byte[], Task> answer;

	/// <summary>
	/// Initialises a new instance of the <see cref="ScriptedLink"/> class.
	/// </summary>
	/// <param name="answer">What to do with each question: usually, to call <see cref="Reply"/>.</param>
	public ScriptedLink(Func<ScriptedLink, byte[], Task> answer)
	{
		this.answer = answer;
	}

	/// <summary>Gets the questions sent, in order.</summary>
	public ConcurrentQueue<byte[]> Sent { get; } = new ConcurrentQueue<byte[]>();

	/// <summary>Gets a value indicating whether it was closed.</summary>
	public bool IsDisposed { get; private set; }

	/// <inheritdoc/>
	public TimeSpan Delay { get; init; }

	/// <summary>
	/// Reads the ID of a question.
	/// </summary>
	/// <param name="question">The question.</param>
	/// <returns>The ID.</returns>
	public static ushort IdOf(byte[] question)
	{
		return (ushort)((question[0] << 8) | question[1]);
	}

	/// <summary>
	/// Has a message arrive.
	/// </summary>
	/// <param name="message">The message.</param>
	/// <param name="sender">Who sent it: <see cref="Device"/> unless given.</param>
	public void Reply(byte[] message, IPEndPoint? sender = null)
	{
		this.arriving.Writer.TryWrite((message, sender ?? ScriptedLink.Device));
	}

	/// <summary>
	/// Has receiving fail once.
	/// </summary>
	/// <param name="exception">What is thrown.</param>
	public void Fail(Exception exception)
	{
		this.arriving.Writer.TryWrite(exception);
	}

	/// <inheritdoc/>
	public async Task SendAsync(ReadOnlyMemory<byte> message, CancellationToken cancellationToken)
	{
		this.Sent.Enqueue(message.ToArray());
		await this.answer(this, message.ToArray());
	}

	/// <inheritdoc/>
	public async Task<(int Length, IPEndPoint Sender)> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
	{
		object next = await this.arriving.Reader.ReadAsync(cancellationToken);

		if (next is Exception exception)
		{
			throw exception;
		}

		(byte[] message, IPEndPoint sender) = ((byte[], IPEndPoint))next;
		message.CopyTo(buffer);

		return (message.Length, sender);
	}

	/// <inheritdoc/>
	public bool IsResponder(IPEndPoint sender)
	{
		return sender.Equals(ScriptedLink.Device);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.IsDisposed = true;
	}
}
