using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Latiprimere.AppSocket.Tests;

public sealed class AppSocketPrintSystemFactoryTests
{
	[Theory]
	[InlineData("ipp://10.0.0.5/ipp/print")]
	[InlineData("socket://10.0.0.5/raw")]
	public void GivenAPrinterWithAnAddressThatIsNotASocketUriWhenCreatedThenItIsRefused(string address)
	{
		// Arrange — address isn't socket://host[:port] (provided by InlineData above)
		AppSocketOptions options = new AppSocketOptions();
		options.Printers.Add(new AppSocketPrinterSettings { Address = new Uri(address) });

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => AppSocketPrintSystemFactory.Create(options));

		// Assert
		Assert.Contains(address, exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GivenAnAddressWithCredentialsWhenCreatedThenItIsRefusedWithoutRepeatingThem(bool isDefault)
	{
		// Arrange — the address as a printer's, or as the default printer's (provided by InlineData above)
		Uri address = new Uri("socket://alice:s3cret@10.0.0.5:9100");
		AppSocketOptions options = new AppSocketOptions { DefaultPrinterAddress = isDefault ? address : null };
		options.Printers.Add(new AppSocketPrinterSettings { Address = isDefault ? new Uri("socket://10.0.0.5") : address });

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => AppSocketPrintSystemFactory.Create(options));

		// Assert
		Assert.Contains("socket://10.0.0.5:9100", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("alice", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("s3cret", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenTheSamePrinterTwiceWhenCreatedThenItIsRefused()
	{
		// Arrange — the same address, once without its port and once in capitals
		AppSocketOptions options = new AppSocketOptions();
		options.Printers.Add(new AppSocketPrinterSettings { Address = new Uri("socket://labels") });
		options.Printers.Add(new AppSocketPrinterSettings { Address = new Uri("socket://LABELS:9100") });

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => AppSocketPrintSystemFactory.Create(options));

		// Assert
		Assert.Contains("socket://labels:9100", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenADefaultPrinterThatIsNotConfiguredWhenCreatedThenItIsRefused()
	{
		// Arrange
		AppSocketOptions options = new AppSocketOptions { DefaultPrinterAddress = new Uri("socket://receipts") };
		options.Printers.Add(new AppSocketPrinterSettings { Address = new Uri("socket://labels") });

		// Act and assert
		Assert.Throws<ArgumentException>(() => AppSocketPrintSystemFactory.Create(options));
	}

	[Fact]
	public void GivenNoSettingsForAPrinterWhenCreatedThenItIsRefused()
	{
		// Arrange
		AppSocketOptions options = new AppSocketOptions();
		options.Printers.Add(null!);

		// Act and assert
		Assert.Throws<ArgumentException>(() => AppSocketPrintSystemFactory.Create(options));
	}

	[Fact]
	public async Task GivenNoOptionsWhenCreatedThenThePrintSystemListsNothing()
	{
		// Arrange — nothing configured

		// Act
		using IPrintSystem printSystem = AppSocketPrintSystemFactory.Create();

		// Assert
		Assert.Equal("AppSocket", printSystem.Name);
		Assert.Empty(await printSystem.GetPrintersAsync(TestContext.Current.CancellationToken));
	}

	[Fact]
	public void GivenAnInvalidAddressWhenRegisteredThenItIsRefusedAtOnce()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();

		// Act and assert — refused where the mistake was made, not when the catalog is first resolved
		Assert.Throws<ArgumentException>
		(
			() => services.AddLatiprimereAppSocket
			(
				options => options.Printers.Add(new AppSocketPrinterSettings { Address = new Uri("http://labels") })
			)
		);
	}

	[Fact]
	public void GivenTheRegistrationTwiceWhenResolvedThenThereIsOnePrintSystem()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();
		services.AddLatiprimereAppSocket();
		services.AddLatiprimereAppSocket();

		// Act
		using ServiceProvider provider = services.BuildServiceProvider();
		List<IPrintSystem> printSystems = provider.GetServices<IPrintSystem>().ToList();

		// Assert
		IPrintSystem printSystem = Assert.Single(printSystems);
		Assert.Equal("AppSocket", printSystem.Name);
	}
}
