using Latiprimere.Demo.Presentation;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// The picture loader, link opener and clipboard in one, recording what they were asked.
/// </summary>
internal sealed class FakeViewServices : IIconLoader, ILinkOpener, IClipboardWriter
{
	/// <summary>Gets or sets the picture every load gives, or null for none.</summary>
	public byte[]? Icon { get; set; }

	/// <summary>Gets the pictures asked for.</summary>
	public List<Uri> IconsLoaded { get; } = [];

	/// <summary>Gets the links opened.</summary>
	public List<Uri> LinksOpened { get; } = [];

	/// <summary>Gets the text last copied, or null.</summary>
	public string? Copied { get; private set; }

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
}
