using System.Globalization;
using System.Resources;

namespace Latiprimere.Ipp.Resources;

/// <summary>
/// The messages of the PNG reader shared from <c>Latiprimere.Ipp</c>, read from the same resource file, which this
/// package embeds under its own name (ADR 0072). <c>Latiprimere.Ipp</c>'s copy of this class is generated.
/// </summary>
internal static class ImageMessages
{
	/// <summary>The embedded resources.</summary>
	private static readonly ResourceManager Resources = new ResourceManager("Latiprimere.Documents.Commands.Shared.ImageMessages", typeof(ImageMessages).Assembly);

	/// <summary>Gets the message for data that isn't a PNG.</summary>
	internal static string ImageNotPng
	{
		get
		{
			return ImageMessages.Get(nameof(ImageMessages.ImageNotPng));
		}
	}

	/// <summary>Gets the message for image data that ends early or can't be decompressed.</summary>
	internal static string ImagePngDataDamaged
	{
		get
		{
			return ImageMessages.Get(nameof(ImageMessages.ImagePngDataDamaged));
		}
	}

	/// <summary>Formats the message for a damaged chunk.</summary>
	/// <param name="type">The chunk's type.</param>
	/// <returns>The message.</returns>
	internal static string FormatImagePngChunkDamaged(object? type)
	{
		return string.Format(CultureInfo.CurrentCulture, ImageMessages.Get("ImagePngChunkDamaged"), type);
	}

	/// <summary>Formats the message for a header that isn't valid.</summary>
	/// <param name="width">The width.</param>
	/// <param name="height">The height.</param>
	/// <param name="bitDepth">The bit depth.</param>
	/// <param name="colorType">The colour type.</param>
	/// <returns>The message.</returns>
	internal static string FormatImagePngHeaderInvalid(object? width, object? height, object? bitDepth, object? colorType)
	{
		return string.Format(CultureInfo.CurrentCulture, ImageMessages.Get("ImagePngHeaderInvalid"), width, height, bitDepth, colorType);
	}

	/// <summary>Formats the message for an image too large.</summary>
	/// <param name="width">The width.</param>
	/// <param name="height">The height.</param>
	/// <returns>The message.</returns>
	internal static string FormatImageTooLarge(object? width, object? height)
	{
		return string.Format(CultureInfo.CurrentCulture, ImageMessages.Get("ImageTooLarge"), width, height);
	}

	/// <summary>Formats the message for an interlaced image too large to put together.</summary>
	/// <param name="width">The width.</param>
	/// <param name="height">The height.</param>
	/// <param name="mebibytes">The mebibytes it would need.</param>
	/// <param name="most">The most.</param>
	/// <returns>The message.</returns>
	internal static string FormatImagePngInterlacedTooLarge(object? width, object? height, object? mebibytes, object? most)
	{
		return string.Format(CultureInfo.CurrentCulture, ImageMessages.Get("ImagePngInterlacedTooLarge"), width, height, mebibytes, most);
	}

	/// <summary>Reads one message.</summary>
	/// <param name="name">Its name.</param>
	/// <returns>The message.</returns>
	private static string Get(string name)
	{
		return ImageMessages.Resources.GetString(name, CultureInfo.CurrentUICulture) ?? name;
	}
}
