using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Protocol;

/// <summary>
/// An answer to a <see cref="CloudRequest"/>.
/// </summary>
internal sealed class CloudAnswer
{
	/// <summary>
	/// Initialises a new instance of the <see cref="CloudAnswer"/> class.
	/// </summary>
	/// <param name="status">How the request went.</param>
	/// <param name="statusMessage">More on that, for whoever reads the office's or client's log.</param>
	/// <param name="unsupported">
	/// The name of the attribute that wasn't taken, if one wasn't. An answer that says so without naming one can't be
	/// written.
	/// </param>
	internal CloudAnswer(IppStatusCode status = IppStatusCode.SuccessfulOk, string? statusMessage = null, string? unsupported = null)
	{
		this.Status = status;
		this.StatusMessage = statusMessage;

		if (unsupported is not null)
		{
			this.UnsupportedAttributes.Add(new IppAttributeSet().AddUnsupported(unsupported));
		}
	}

	/// <summary>Gets how the request went.</summary>
	internal IppStatusCode Status { get; }

	/// <summary>Gets more on how it went.</summary>
	internal string? StatusMessage { get; }

	/// <summary>Gets the operation attributes, after those every answer has.</summary>
	internal IppAttributeSet OperationAttributes { get; } = new IppAttributeSet();

	/// <summary>Gets the attributes that weren't taken.</summary>
	internal List<IppAttributeSet> UnsupportedAttributes { get; } = [];

	/// <summary>Gets the printer's attributes.</summary>
	internal List<IppAttributeSet> PrinterAttributes { get; } = [];

	/// <summary>Gets each job's attributes.</summary>
	internal List<IppAttributeSet> JobAttributes { get; } = [];

	/// <summary>Gets each document's attributes.</summary>
	internal List<IppAttributeSet> DocumentAttributes { get; } = [];

	/// <summary>Gets each subscription's attributes.</summary>
	internal List<IppAttributeSet> SubscriptionAttributes { get; } = [];

	/// <summary>Gets each event's attributes.</summary>
	internal List<IppAttributeSet> EventAttributes { get; } = [];

	/// <summary>Gets the document that follows the answer, decrypted as it is read; the answer's sender disposes it.</summary>
	internal Stream? Document { get; init; }
}
