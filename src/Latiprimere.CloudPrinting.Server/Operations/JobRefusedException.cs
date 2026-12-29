using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Operations;

/// <summary>
/// A job that can't be taken, for a reason that whoever sent it can do something about. It never leaves the package: the
/// application is thrown a <see cref="PrintException"/>, and a client is answered.
/// </summary>
internal sealed class JobRefusedException : Exception
{
	/// <summary>
	/// Initialises a new instance of the <see cref="JobRefusedException"/> class.
	/// </summary>
	/// <param name="message">The reason, for the application.</param>
	/// <param name="status">The reason, in IPP.</param>
	/// <param name="clientMessage">The reason for a client, if the application's names its own settings.</param>
	/// <param name="attribute">The attribute that isn't taken, if it is one.</param>
	internal JobRefusedException(string message, IppStatusCode status, string? clientMessage = null, string? attribute = null)
		: base(message)
	{
		this.Status = status;
		this.ClientMessage = clientMessage ?? message;
		this.Attribute = attribute;
	}

	/// <summary>Gets the reason, in IPP.</summary>
	internal IppStatusCode Status { get; }

	/// <summary>Gets the reason, for a client.</summary>
	internal string ClientMessage { get; }

	/// <summary>Gets the attribute that isn't taken, if it is one.</summary>
	internal string? Attribute { get; }
}
