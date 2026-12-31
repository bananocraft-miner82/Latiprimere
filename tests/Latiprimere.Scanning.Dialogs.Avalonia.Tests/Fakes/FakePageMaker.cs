using Latiprimere.Scanning.Dialogs.Avalonia.Pages;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// Makes pages again without decoding them, which Avalonia's headless platform can't, and records what was asked for.
/// </summary>
internal sealed class FakePageMaker : IPageMaker
{
	/// <summary>Gets what each page was to be made with, in order.</summary>
	public List<PageAdjustments> Asked { get; } = new List<PageAdjustments>();

	/// <summary>Gets or sets what it makes of a page, by default one of 7 bytes.</summary>
	public Func<byte[], CancellationToken, Task<byte[]>> Make { get; set; } = (_, _) => Task.FromResult(new byte[7]);

	/// <inheritdoc/>
	public Task<byte[]> MakeAsync(byte[] jpeg, int? resolution, PageAdjustments adjustments, CancellationToken cancellationToken)
	{
		this.Asked.Add(adjustments);

		return this.Make(jpeg, cancellationToken);
	}
}
