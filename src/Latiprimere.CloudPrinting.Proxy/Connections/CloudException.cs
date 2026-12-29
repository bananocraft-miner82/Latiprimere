using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Proxy.Connections;

/// <summary>
/// A request to the cloud end failed.
/// </summary>
internal sealed class CloudException : Exception
{
	/// <summary>
	/// Initialises a new instance of the <see cref="CloudException"/> class.
	/// </summary>
	/// <param name="failure">How it failed.</param>
	/// <param name="message">What to tell the person who looks after the office.</param>
	/// <param name="innerException">What failed, if anything did.</param>
	internal CloudException(CloudFailure failure, string message, Exception? innerException = null)
		: base(message, innerException)
	{
		this.Failure = failure;
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudException"/> class, for an IPP error. One of the server's own is
	/// a failure like any other, to try again; only one of the request's is an answer to it.
	/// </summary>
	/// <param name="status">The error.</param>
	/// <param name="message">What to tell the person who looks after the office.</param>
	internal CloudException(IppStatusCode status, string message)
		: base(message)
	{
		this.Failure = (int)status < 0x0500 ? CloudFailure.Answered : CloudFailure.Unreachable;
		this.Status = status;
	}

	/// <summary>
	/// Gets how it failed.
	/// </summary>
	internal CloudFailure Failure { get; }

	/// <summary>
	/// Gets the IPP error, if the cloud end answered with one.
	/// </summary>
	internal IppStatusCode? Status { get; }
}
