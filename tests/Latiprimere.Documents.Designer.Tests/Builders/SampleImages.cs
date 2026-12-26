namespace Latiprimere.Documents.Designer.Tests.Builders;

/// <summary>
/// Pictures for the tests.
/// </summary>
internal static class SampleImages
{
	/// <summary>
	/// Makes a picture twice as wide as it's high: a red PNG of four pixels by two.
	/// </summary>
	/// <returns>The picture.</returns>
	public static DocumentImage Wide()
	{
		return DocumentImage.FromBytes(SampleImages.WidePng());
	}

	/// <summary>
	/// Gets the bytes of a picture twice as wide as it's high: a red PNG of four pixels by two.
	/// </summary>
	/// <returns>The bytes.</returns>
	public static byte[] WidePng()
	{
		return Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAQAAAACCAIAAADwyuo0AAAAEklEQVR4nGP4z8AARwjWfwYGAG+qB/lC/d2tAAAAAElFTkSuQmCC");
	}
}
