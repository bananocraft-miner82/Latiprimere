using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Latiprimere.Documents.Generators;

/// <summary>
/// Where a diagnostic is, kept as values rather than a <see cref="Location"/>, which holds the syntax tree and would
/// stop the generator's steps from being cached.
/// </summary>
/// <param name="Path">The file.</param>
/// <param name="Span">The characters.</param>
/// <param name="Lines">The lines and columns.</param>
internal sealed record LocationInfo(string Path, TextSpan Span, LinePositionSpan Lines)
{
	/// <summary>
	/// Keeps where a location is.
	/// </summary>
	/// <param name="location">The location.</param>
	/// <returns>Where it is, or <see langword="null"/> if it isn't in a file.</returns>
	public static LocationInfo? From(Location? location)
	{
		if (location is null || location.SourceTree is null)
		{
			return null;
		}

		return new LocationInfo(location.SourceTree.FilePath, location.SourceSpan, location.GetLineSpan().Span);
	}

	/// <summary>
	/// Gives the start of a file that isn't code, such as a template.
	/// </summary>
	/// <param name="path">The file.</param>
	/// <returns>Its start.</returns>
	public static LocationInfo File(string path)
	{
		return new LocationInfo(path, default, default);
	}

	/// <summary>
	/// Gives the location again.
	/// </summary>
	/// <returns>The location.</returns>
	public Location ToLocation()
	{
		return Location.Create(this.Path, this.Span, this.Lines);
	}
}
