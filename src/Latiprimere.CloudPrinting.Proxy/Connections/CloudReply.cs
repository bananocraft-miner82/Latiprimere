using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Proxy.Connections;

/// <summary>
/// The cloud end's answer to a request. Disposing it ends the connection its document comes over, if it has one.
/// </summary>
internal sealed class CloudReply : IDisposable
{
	private readonly HttpResponseMessage response;  // The answer, which the document is read from

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudReply"/> class.
	/// </summary>
	/// <param name="response">The HTTP answer.</param>
	internal CloudReply(HttpResponseMessage response)
	{
		this.response = response;
	}

	/// <summary>
	/// Gets the status.
	/// </summary>
	internal required IppStatusCode Status { get; init; }

	/// <summary>
	/// Gets the operation's attributes.
	/// </summary>
	internal required IppAttributeSet OperationAttributes { get; init; }

	/// <summary>
	/// Gets the attributes the cloud end doesn't take.
	/// </summary>
	internal required IReadOnlyList<IppAttributeSet> UnsupportedAttributes { get; init; }

	/// <summary>
	/// Gets each job's attributes.
	/// </summary>
	internal required IReadOnlyList<IppAttributeSet> JobAttributes { get; init; }

	/// <summary>
	/// Gets each document's attributes.
	/// </summary>
	internal required IReadOnlyList<IppAttributeSet> DocumentAttributes { get; init; }

	/// <summary>
	/// Gets each subscription's attributes.
	/// </summary>
	internal required IReadOnlyList<IppAttributeSet> SubscriptionAttributes { get; init; }

	/// <summary>
	/// Gets each event's attributes.
	/// </summary>
	internal required IReadOnlyList<IppAttributeSet> EventAttributes { get; init; }

	/// <summary>
	/// Gets the document after the attributes, still to be read.
	/// </summary>
	internal required Stream Document { get; init; }

	/// <inheritdoc/>
	public void Dispose()
	{
		this.response.Dispose();
	}
}
