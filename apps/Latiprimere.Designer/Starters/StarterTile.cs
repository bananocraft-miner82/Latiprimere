using Avalonia.Media.Imaging;

namespace Latiprimere.Designer.Starters;

/// <summary>
/// A <see cref="Starter"/> as the New window shows it, with its picture.
/// </summary>
/// <param name="Starter">What's started from.</param>
/// <param name="Picture">Its first page, or <see langword="null"/> for a blank one.</param>
internal sealed record StarterTile(Starter Starter, Bitmap? Picture)
{
	/// <summary>
	/// Makes the tile of a starter, reading its picture.
	/// </summary>
	/// <param name="starter">The starter.</param>
	/// <returns>The tile.</returns>
	public static StarterTile For(Starter starter)
	{
		ArgumentNullException.ThrowIfNull(starter);

		using Stream? picture = starter.OpenPicture();

		return new StarterTile(starter, picture is null ? null : new Bitmap(picture));
	}
}
