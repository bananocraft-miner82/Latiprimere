using Latiprimere.Preview;
using Latiprimere.Preview.Resources;
using Latiprimere.Rendering;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers the print preview with a dependency injection container.
/// </summary>
public static class LatiprimerePreviewServiceCollectionExtensions
{
	/// <summary>
	/// Registers <see cref="PrintPreview"/> as a singleton. It needs a PDF rasteriser, registered with
	/// <c>AddLatiprimerePdfium()</c> from the Latiprimere.Rendering.Pdfium package, as every page is drawn through
	/// one.
	/// </summary>
	/// <param name="services">The service collection to add to.</param>
	/// <returns>The same service collection, for chaining.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
	/// <remarks>
	/// Resolving <see cref="PrintPreview"/> from a container with no <see cref="IPdfRasterizer"/> throws
	/// <see cref="InvalidOperationException"/>, saying to register PDFium.
	/// </remarks>
	public static IServiceCollection AddLatiprimerePreview(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.TryAddSingleton
		(
			serviceProvider => new PrintPreview
			(
				serviceProvider.GetService<IPdfRasterizer>()
					?? throw new InvalidOperationException(ExceptionMessages.RasterizerNotRegistered)
			)
		);

		return services;
	}
}
