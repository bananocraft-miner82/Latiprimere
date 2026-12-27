using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A colour used before in this designer, offered again.
/// </summary>
/// <param name="Hex">The colour, such as <c>#1F4E79</c>.</param>
/// <param name="Brush">It, to paint its swatch.</param>
internal sealed record RecentColor(string Hex, IBrush Brush)
{
	/// <summary>
	/// Gives a colour by its hexadecimal value.
	/// </summary>
	/// <param name="hex">The value.</param>
	/// <returns>The colour.</returns>
	public static RecentColor For(string hex)
	{
		return new RecentColor(hex, new ImmutableSolidColorBrush(Avalonia.Media.Color.Parse(hex)));
	}
}
