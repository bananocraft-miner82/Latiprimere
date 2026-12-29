using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Protocol;

/// <summary>
/// An IPP request to one of the cloud's printers.
/// </summary>
internal sealed record CloudRequest
{
	private const int MaxMajorVersion = 2;  // The latest IPP that is understood

	/// <summary>Gets the protocol version, which the answer repeats if it is one that is understood.</summary>
	internal required IppVersion Version { get; init; }

	/// <summary>Gets a value indicating whether the version is one that is understood.</summary>
	internal bool HasKnownVersion
	{
		get
		{
			return this.Version.Major is >= 1 and <= CloudRequest.MaxMajorVersion;
		}
	}

	/// <summary>Gets what is asked.</summary>
	internal required IppOperation Operation { get; init; }

	/// <summary>Gets the request's number, which the answer repeats.</summary>
	internal required int RequestId { get; init; }

	/// <summary>Gets the operation attributes.</summary>
	internal required IppAttributeSet OperationAttributes { get; init; }

	/// <summary>Gets the job attributes.</summary>
	internal required IppAttributeSet JobAttributes { get; init; }

	/// <summary>Gets the document attributes.</summary>
	internal required IppAttributeSet DocumentAttributes { get; init; }

	/// <summary>Gets the printer attributes.</summary>
	internal required IppAttributeSet PrinterAttributes { get; init; }

	/// <summary>Gets the subscription attributes.</summary>
	internal required IppAttributeSet SubscriptionAttributes { get; init; }

	/// <summary>Gets the stream the request came from, at its document.</summary>
	internal required Stream Document { get; init; }

	/// <summary>Gets the office the request is for or from. It never comes from the message.</summary>
	internal string OfficeId { get; init; } = string.Empty;

	/// <summary>Gets the client the request is from, by its sign-in, or <see langword="null"/> if it isn't from one.</summary>
	internal string? ClientId { get; init; }

	/// <summary>Gets how a client signed in, as IPP's <c>uri-authentication-supported</c> has it.</summary>
	internal string Authentication { get; init; } = "none";

	/// <summary>Gets the printer the request is to, from its address.</summary>
	internal string PrinterName { get; init; } = string.Empty;

	/// <summary>Gets the printer's address, as whoever asks reaches it.</summary>
	internal string PrinterUri { get; init; } = string.Empty;

	/// <summary>Gets the job the request is about, from its number or address; 0 if it names none.</summary>
	internal int JobId
	{
		get
		{
			if (this.OperationAttributes.GetInteger("job-id") is int jobId)
			{
				return jobId;
			}

			string? uri = this.OperationAttributes.GetText("job-uri");

			return uri is not null
				&& int.TryParse(uri[(uri.LastIndexOf('/') + 1)..], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number)
				? number
				: 0;
		}
	}
}
