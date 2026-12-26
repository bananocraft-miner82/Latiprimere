using Latiprimere.Demo.Presentation;
using Latiprimere.Documents.Designer;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// The Designer page's control without a window: what it's given, kept.
/// </summary>
internal sealed class FakeDesignerHost : IDesignerHost
{
	/// <summary>Gets the templates opened.</summary>
	public List<DocumentTemplate> Opened { get; } = [];

	/// <summary>Gets the names of the sample data given.</summary>
	public List<string> SampleData { get; } = [];

	/// <inheritdoc/>
	public void Open(DocumentTemplate template)
	{
		this.Opened.Add(template);
	}

	/// <inheritdoc/>
	public void OpenSampleData(string json, string name)
	{
		this.SampleData.Add(name);
	}

	/// <inheritdoc/>
	public DocumentTemplate ToTemplate()
	{
		return this.Opened[^1];
	}

	/// <summary>Gets each list of blocks given.</summary>
	public List<IReadOnlyList<SavedBlock>> Blocks { get; } = [];

	/// <summary>Gets what keeps a change to the blocks.</summary>
	public Action<SavedBlocksChangedEventArgs>? Keep { get; private set; }

	/// <inheritdoc/>
	public void UseBlocks(IReadOnlyList<SavedBlock> blocks, Action<SavedBlocksChangedEventArgs> keep)
	{
		this.Blocks.Add(blocks);
		this.Keep = keep;
	}
}
