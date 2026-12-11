using Latiprimere.Demo.Presentation;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// The picture loader, link opener, clipboard and file dialogs in one, recording what they were asked.
/// </summary>
internal sealed class FakeViewServices : IIconLoader, ILinkOpener, IClipboardWriter, IFileDialogs
{
	/// <summary>Gets or sets the picture every load gives, or null for none.</summary>
	public byte[]? Icon { get; set; }

	/// <summary>Gets the pictures asked for.</summary>
	public List<Uri> IconsLoaded { get; } = [];

	/// <summary>Gets the links opened.</summary>
	public List<Uri> LinksOpened { get; } = [];

	/// <summary>Gets the text last copied, or null.</summary>
	public string? Copied { get; private set; }

	/// <summary>Gets or sets the file the open dialog gives, or null as if cancelled.</summary>
	public string? FileToPrint { get; set; }

	/// <summary>Gets or sets the file the save dialog gives, or null as if cancelled.</summary>
	public string? OutputFile { get; set; }

	/// <summary>Gets or sets the JSON file the data dialog gives, or null as if cancelled.</summary>
	public string? TemplateData { get; set; }

	/// <summary>Gets or sets the file the template's save dialog gives, or null as if cancelled.</summary>
	public string? TemplateFile { get; set; }

	/// <inheritdoc/>
	public Task<byte[]?> LoadAsync(Uri uri, CancellationToken cancellationToken)
	{
		this.IconsLoaded.Add(uri);

		return Task.FromResult(this.Icon);
	}

	/// <inheritdoc/>
	public Task<bool> OpenAsync(Uri uri)
	{
		this.LinksOpened.Add(uri);

		return Task.FromResult(true);
	}

	/// <inheritdoc/>
	public Task SetTextAsync(string text)
	{
		this.Copied = text;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public Task<string?> PickFileToPrintAsync()
	{
		return Task.FromResult(this.FileToPrint);
	}

	/// <inheritdoc/>
	public Task<string?> PickOutputFileAsync(string suggestedName)
	{
		return Task.FromResult(this.OutputFile);
	}

	/// <inheritdoc/>
	public Task<string?> PickTemplateDataAsync()
	{
		return Task.FromResult(this.TemplateData);
	}

	/// <inheritdoc/>
	public Task<string?> PickTemplateSaveFileAsync(string suggestedName)
	{
		return Task.FromResult(this.TemplateFile);
	}
}
