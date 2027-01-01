using System.Text.RegularExpressions;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests;

/// <summary>
/// The dialog's logic, which a dialog for another framework is to share.
/// </summary>
public sealed partial class SharedCodeTests
{
	[Fact]
	public void GivenTheCodeToShareWhenReadThenItUsesNoAvaloniaTypes()
	{
		// Arrange — the source, copied beside the tests (ADR 0099, D1)
		string[] files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Files", "Shared"), "*.cs");

		// Act
		string[] offending = [.. files.Where(file => SharedCodeTests.AvaloniaType().IsMatch(File.ReadAllText(file)))];

		// Assert
		Assert.NotEmpty(files);
		Assert.Empty(offending);
	}

	/// <summary>Finds Avalonia's own namespaces, but not this package's name.</summary>
	[GeneratedRegex(@"(?<!Latiprimere\.Scanning\.Dialogs\.)\bAvalonia\.[A-Z]")]
	private static partial Regex AvaloniaType();
}
