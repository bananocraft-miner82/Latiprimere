using Latiprimere.Dialogs.Avalonia.Printing;

namespace Latiprimere.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// A save window in which the user picks the file given, or cancels.
/// </summary>
internal sealed class MemoryPdfFilePicker : IPdfFilePicker
{
	/// <inheritdoc/>
	public bool CanPick { get; init; } = true;

	/// <summary>Gets or sets the file picked, or <see langword="null"/> when the user cancels.</summary>
	public MemoryPdfFile? File { get; set; } = new MemoryPdfFile();

	/// <summary>Gets or sets what the user waits for before picking, or <see langword="null"/>.</summary>
	public Task? Picking { get; set; }

	/// <summary>Gets the names suggested.</summary>
	public List<string> Suggested { get; } = [];

	/// <inheritdoc/>
	public async Task<IPdfFile?> PickAsync(string suggestedName)
	{
		this.Suggested.Add(suggestedName);

		if (this.Picking is not null)
		{
			await this.Picking;
		}

		return this.File;
	}
}
