using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// Reads a model description, the <c>.lpdm</c> file the source generator writes (ADR 0081, D9), as the model to
/// design for. <see cref="DocumentModelDescription"/> reads it, refusing names it doesn't know and files beyond its
/// limits.
/// </summary>
internal static class ModelDescriptionReader
{
	/// <summary>
	/// Reads a description.
	/// </summary>
	/// <param name="stream">The file. It isn't disposed.</param>
	/// <param name="sourceName">The file's name, which the model panel shows, or <see langword="null"/>.</param>
	/// <param name="modelName">The model to design for, the one the document names, or <see langword="null"/> for
	/// the description's first.</param>
	/// <returns>The model.</returns>
	/// <exception cref="InvalidDataException">The file isn't a model description; the message says why.</exception>
	public static DesignModel Read(Stream stream, string? sourceName, string? modelName)
	{
		ArgumentNullException.ThrowIfNull(stream);

		DocumentModelDescription description = DocumentModelDescription.Read(stream);
		DocumentModelType root = (modelName is null ? null : description.Find(modelName)) ?? description.Models[0];

		return new DesignModel(ModelSource.Description, sourceName, description.Models, root, null, null);
	}
}
