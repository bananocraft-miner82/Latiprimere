using Xunit;

namespace Latiprimere.Scanning.Escl.Tests;

public sealed class EsclAddressTests
{
	private static readonly Uri ScannerUri = new Uri("https://192.168.1.20:8443/eSCL");

	[Theory]
	[InlineData("http://192.168.1.20", "http://192.168.1.20/eSCL")]
	[InlineData("http://192.168.1.20:80/", "http://192.168.1.20/eSCL")]
	[InlineData("https://Scanner.local/eSCL/?a=b#c", "https://scanner.local/eSCL")]
	[InlineData("http://ann:secret@[2001:db8::20]:8080/scan/eSCL", "http://[2001:db8::20]:8080/scan/eSCL")]
	public void GivenAnAddressWhenNormalizedThenItHasOneForm(string address, string expected)
	{
		// Act
		Uri normalized = EsclAddress.Normalize(new Uri(address));

		// Assert
		Assert.Equal(expected, normalized.AbsoluteUri);
	}

	[Theory]
	[InlineData("/eSCL/ScanJobs/1001", "https://192.168.1.20:8443/eSCL/ScanJobs/1001", "1001")]
	[InlineData("http://192.168.1.20/eSCL/ScanJobs/1001/", "https://192.168.1.20:8443/eSCL/ScanJobs/1001", "1001")]
	[InlineData("http://169.254.169.254/latest/meta-data", "https://192.168.1.20:8443/latest/meta-data", "meta-data")]
	[InlineData("//evil.example/eSCL/ScanJobs/7", "https://192.168.1.20:8443/eSCL/ScanJobs/7", "7")]
	[InlineData("/eSCL/ScanJobs/urn:uuid:4509a320-00a0", "https://192.168.1.20:8443/eSCL/ScanJobs/urn:uuid:4509a320-00a0", "urn:uuid:4509a320-00a0")]
	public void GivenAScansAddressWhenReadThenItIsAtTheScannerItself(string location, string expected, string id)
	{
		// Act
		Uri? jobUri = EsclAddress.TryReadJobUri(EsclAddressTests.ScannerUri, location);

		// Assert
		Assert.Equal(expected, jobUri?.AbsoluteUri);
		Assert.Equal(id, EsclAddress.GetJobId(jobUri!.AbsolutePath));
	}

	[Theory]
	[InlineData(null)]
	[InlineData(" ")]
	[InlineData("ftp://192.168.1.20/a")]
	[InlineData("urn:uuid:4509a320-00a0")]
	[InlineData("http://192.168.1.20")]
	public void GivenNoAddressForAScanWhenReadThenNone(string? location)
	{
		// Act
		Uri? jobUri = EsclAddress.TryReadJobUri(EsclAddressTests.ScannerUri, location);

		// Assert
		Assert.Null(jobUri);
	}
}
