using System.Text;
using Latiprimere.Demo.Presentation;
using Latiprimere.Documents.Designer;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Demo.Views;

/// <summary>
/// The Designer page's control, as its view model uses it.
/// </summary>
/// <param name="designer">The control.</param>
internal sealed class DesignerHost(DocumentDesigner designer) : IDesignerHost
{
	/// <inheritdoc/>
	public void Open(DocumentTemplate template)
	{
		designer.Open(template);
	}

	/// <inheritdoc/>
	public void OpenSampleData(string json, string name)
	{
		using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
		designer.OpenSampleData(stream, name);
	}

	/// <inheritdoc/>
	public DocumentTemplate ToTemplate()
	{
		return designer.ToTemplate();
	}

	/// <inheritdoc/>
	public void UseBlocks(IReadOnlyList<SavedBlock> blocks, Action<SavedBlocksChangedEventArgs> keep)
	{
		designer.SavedBlocks = blocks;
		designer.SavedBlocksChanged += (sender, e) => keep(e);
	}
}
