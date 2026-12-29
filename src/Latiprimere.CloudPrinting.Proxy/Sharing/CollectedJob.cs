using Latiprimere.Ipp.Raw;

namespace Latiprimere.CloudPrinting.Proxy.Sharing;

/// <summary>
/// A job being collected.
/// </summary>
/// <param name="Id">Its number in the cloud.</param>
/// <param name="Reference">What it is known by in the outbox.</param>
/// <param name="Attributes">What the cloud end says of it.</param>
internal sealed record CollectedJob(int Id, string Reference, IppAttributeSet Attributes);
