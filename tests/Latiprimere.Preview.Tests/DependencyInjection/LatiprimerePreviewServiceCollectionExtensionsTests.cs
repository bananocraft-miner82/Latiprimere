using Latiprimere.Preview.Tests.Fakes;
using Latiprimere.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Latiprimere.Preview.Tests.DependencyInjection;

/// <summary>
/// Registering the preview (ADR 0074, D3).
/// </summary>
public sealed class LatiprimerePreviewServiceCollectionExtensionsTests
{
	[Fact]
	public void GivenPdfiumWhenThePreviewIsRegisteredThenOneIsResolvedForTheApplication()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();
		services.AddLatiprimerePdfium();

		// Act
		services.AddLatiprimerePreview();
		services.AddLatiprimerePreview();
		using ServiceProvider provider = services.BuildServiceProvider();

		// Assert
		PrintPreview preview = provider.GetRequiredService<PrintPreview>();
		Assert.Same(preview, provider.GetRequiredService<PrintPreview>());
		Assert.Single(services, service => service.ServiceType == typeof(PrintPreview));
	}

	[Fact]
	public void GivenAnyRasteriserWhenThePreviewIsResolvedThenItUsesIt()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();
		services.AddSingleton<IPdfRasterizer>(new QuadrantRasterizer(PreviewTestData.PortraitA4));
		services.AddLatiprimerePreview();
		using ServiceProvider provider = services.BuildServiceProvider();

		// Act
		PrintPreview? preview = provider.GetService<PrintPreview>();

		// Assert
		Assert.NotNull(preview);
	}

	[Fact]
	public void GivenNoRasteriserWhenThePreviewIsResolvedThenTheMessageSaysToRegisterPdfium()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();
		services.AddLatiprimerePreview();
		using ServiceProvider provider = services.BuildServiceProvider();

		// Act
		Exception? exception = Record.Exception(() => provider.GetRequiredService<PrintPreview>());

		// Assert
		InvalidOperationException refusal = Assert.IsType<InvalidOperationException>(exception);
		Assert.Contains("AddLatiprimerePdfium", refusal.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenNoServicesWhenThePreviewIsRegisteredThenItIsRefused()
	{
		// Arrange
		IServiceCollection? services = null;

		// Act
		Exception? exception = Record.Exception(() => services!.AddLatiprimerePreview());

		// Assert
		Assert.IsType<ArgumentNullException>(exception);
	}
}
