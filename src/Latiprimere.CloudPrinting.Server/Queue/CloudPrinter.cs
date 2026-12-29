using Latiprimere.Ipp.Raw;

namespace Latiprimere.CloudPrinting.Server.Queue;

/// <summary>
/// An office's printer, decrypted.
/// </summary>
internal sealed record CloudPrinter
{
	/// <summary>Gets the office the printer is in.</summary>
	internal required string OfficeId { get; init; }

	/// <summary>Gets the printer's name.</summary>
	internal required string Name { get; init; }

	/// <summary>Gets the version that was stored; 0 if it isn't yet.</summary>
	internal int Version { get; init; }

	/// <summary>Gets the device in the office that prints its jobs.</summary>
	internal required string DeviceId { get; init; }

	/// <summary>Gets a value indicating whether the office shares it now. One it took back keeps its jobs.</summary>
	internal bool IsShared { get; init; }

	/// <summary>Gets when the office was last heard from.</summary>
	internal DateTimeOffset LastSeenAt { get; init; }

	/// <summary>Gets what the office says of the printer, as IPP's printer attributes.</summary>
	internal required IppAttributeSet Attributes { get; init; }
}
