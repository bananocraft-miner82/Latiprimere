using Latiprimere.Scanning.Escl.Discovery;
using Xunit;

namespace Latiprimere.Scanning.Escl.Tests;

public sealed class KnownScannersTests
{
	[Fact]
	public void GivenAFloodOfNamesWhenRememberedThenTheNumberIsLimitedAndOneReachedOverHttpsIsKept()
	{
		// Arrange
		KnownScanners known = new KnownScanners();
		known.Remember(KnownScannersTests.Create("Office"));
		known.RememberReachedOverHttps("office");

		// Act
		for (int index = 0; index < KnownScanners.MaxScanners + 10; index++)
		{
			known.Remember(KnownScannersTests.Create("Flood " + index));
		}

		// Assert
		Assert.True(known.Find("Office").ReachedOverHttps);
		Assert.Null(known.Find("Flood 0").Scanner);
		Assert.NotNull(known.Find("Flood 265").Scanner);
	}

	/// <summary>
	/// Creates a scanner with a name.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>The scanner.</returns>
	private static DiscoveredScanner Create(string name)
	{
		return new DiscoveredScanner { InstanceName = name, ScannerUri = new Uri("http://192.168.1.20/eSCL") };
	}
}
