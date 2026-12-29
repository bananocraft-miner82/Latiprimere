using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Configuration;

namespace LatiprimereCloudPrintingWeb;

/// <summary>
/// Reads offices and clients from the app's settings.
/// </summary>
internal static class Settings
{
	/// <summary>
	/// Finds an entry by a name someone signed in with. The name is only compared, never used as a path, as a colon in
	/// one would reach other settings.
	/// </summary>
	/// <param name="section">The settings to look in.</param>
	/// <param name="name">The name.</param>
	/// <returns>The entry, or <see langword="null"/>.</returns>
	internal static IConfigurationSection? Find(IConfigurationSection section, string name)
	{
		return section.GetChildren().FirstOrDefault(entry => string.Equals(entry.Key, name, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>
	/// Reads a list of texts.
	/// </summary>
	/// <param name="entry">The entry.</param>
	/// <param name="name">The list's name.</param>
	/// <returns>The texts, without empty ones.</returns>
	internal static IReadOnlyList<string> ReadList(IConfigurationSection entry, string name)
	{
		return entry.GetSection(name).GetChildren().Select(item => item.Value).Where(value => !string.IsNullOrEmpty(value)).OfType<string>().ToList();
	}
}
