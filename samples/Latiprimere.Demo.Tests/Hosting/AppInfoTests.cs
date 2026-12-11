using Latiprimere.Demo.Hosting;
using Xunit;

namespace Latiprimere.Demo.Tests.Hosting;

public sealed class AppInfoTests
{
	[Fact]
	public void GivenThisProcessWhenReadThenGivesLatiprimeresVersionWithoutTheCommit()
	{
		// Arrange
		string expectedPrefix = typeof(PrinterCatalog).Assembly.GetName().Version!.ToString(3);

		// Act
		AppInfo info = AppInfo.ForCurrentProcess();

		// Assert
		Assert.StartsWith(expectedPrefix, info.LatiprimereVersion, StringComparison.Ordinal);
		Assert.DoesNotContain('+', info.LatiprimereVersion);
		Assert.False(string.IsNullOrEmpty(info.OperatingSystem));
		Assert.False(string.IsNullOrEmpty(info.Architecture));
		Assert.StartsWith(".NET", info.Runtime, StringComparison.Ordinal);
	}
}
