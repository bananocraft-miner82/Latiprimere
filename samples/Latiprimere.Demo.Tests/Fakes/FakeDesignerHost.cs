using Latiprimere.Demo.Presentation;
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
}
