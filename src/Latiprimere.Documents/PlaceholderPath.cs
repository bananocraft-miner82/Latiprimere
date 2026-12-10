namespace Latiprimere.Documents;

/// <summary>
/// A placeholder's path, read: from the model or the item, its names, or the item's number (ADR 0079, T3).
/// </summary>
/// <param name="FromRoot">Whether it starts from the model, not the item.</param>
/// <param name="IsIndex">Whether it is <c>$index</c>, the item's number.</param>
/// <param name="Names">The names along it.</param>
internal sealed record PlaceholderPath(bool FromRoot, bool IsIndex, string[] Names)
{
	/// <summary>The item's number.</summary>
	public const string Index = "$index";

	/// <summary>What starts a path from the model.</summary>
	public const string Root = "$root.";

	/// <summary>The longest path read: 256 characters.</summary>
	private const int MaxLength = 256;

	/// <summary>
	/// Reads a path.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <returns>It read, or <see langword="null"/> if it isn't one.</returns>
	public static PlaceholderPath? Parse(string? path)
	{
		if (string.IsNullOrEmpty(path) || path.Length > PlaceholderPath.MaxLength)
		{
			return null;
		}

		if (path == PlaceholderPath.Index)
		{
			return new PlaceholderPath(false, true, []);
		}

		bool fromRoot = path.StartsWith(PlaceholderPath.Root, StringComparison.Ordinal);
		string[] names = (fromRoot ? path[PlaceholderPath.Root.Length..] : path).Split('.');

		foreach (string name in names)
		{
			if (name.Length == 0 || char.IsAsciiDigit(name[0]) || !name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'))
			{
				return null;
			}
		}

		return new PlaceholderPath(fromRoot, false, names);
	}
}
