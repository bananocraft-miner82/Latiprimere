using Avalonia.Input;

namespace Latiprimere.Documents.Designer.Tests.Fakes;

/// <summary>
/// Text on the clipboard that's given only when a test says so, as from a program or another computer that takes a while.
/// </summary>
internal sealed class SlowClipboardText : IAsyncDataTransfer, IAsyncDataTransferItem
{
	private readonly TaskCompletionSource<object?> text = new TaskCompletionSource<object?>();

	/// <inheritdoc/>
	public IReadOnlyList<DataFormat> Formats { get; } = [DataFormat.Text];

	/// <inheritdoc/>
	public IReadOnlyList<IAsyncDataTransferItem> Items
	{
		get
		{
			return [this];
		}
	}

	/// <summary>
	/// Gives the text to whoever is waiting for it.
	/// </summary>
	/// <param name="words">The text.</param>
	public void Give(string words)
	{
		this.text.SetResult(words);
	}

	/// <inheritdoc/>
	public Task<object?> TryGetRawAsync(DataFormat format)
	{
		return this.text.Task;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
	}
}
