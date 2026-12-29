using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Proxy.Connections;

/// <summary>
/// A request to the cloud end about one printer. What every request has, such as the printer's address, is added when
/// it is sent.
/// </summary>
internal sealed class CloudRequest
{
	/// <summary>
	/// Initialises a new instance of the <see cref="CloudRequest"/> class.
	/// </summary>
	/// <param name="operation">The operation.</param>
	internal CloudRequest(IppOperation operation)
	{
		this.Operation = operation;
	}

	/// <summary>
	/// Gets the operation.
	/// </summary>
	internal IppOperation Operation { get; }

	/// <summary>
	/// Gets the operation's attributes.
	/// </summary>
	internal IppAttributeSet OperationAttributes { get; } = new IppAttributeSet();

	/// <summary>
	/// Gets the job's attributes.
	/// </summary>
	internal IppAttributeSet JobAttributes { get; } = new IppAttributeSet();

	/// <summary>
	/// Gets the subscription's attributes.
	/// </summary>
	internal IppAttributeSet SubscriptionAttributes { get; } = new IppAttributeSet();

	/// <summary>
	/// Gets the printer's attributes.
	/// </summary>
	internal IppAttributeSet PrinterAttributes { get; init; } = new IppAttributeSet();

	/// <summary>
	/// Gets the printer's attributes to remove.
	/// </summary>
	internal IReadOnlyCollection<string> RemovedPrinterAttributes { get; init; } = [];

	/// <summary>
	/// Gets how long the answer may take.
	/// </summary>
	internal TimeSpan AnswerWithin { get; init; } = TimeSpan.FromSeconds(60);
}
