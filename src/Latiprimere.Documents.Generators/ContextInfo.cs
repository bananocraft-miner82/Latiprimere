namespace Latiprimere.Documents.Generators;

/// <summary>
/// A <c>DocumentModelContext</c> to complete: where it is declared and the model types it describes.
/// </summary>
/// <param name="HintName">The generated file's name.</param>
/// <param name="Namespace">Its namespace, or <see langword="null"/> for the global one.</param>
/// <param name="Containers">The declarations of the types it is nested in, outermost first.</param>
/// <param name="Name">Its name, as C# writes it.</param>
/// <param name="IsValid">Whether it can be completed.</param>
/// <param name="Types">The model types it describes.</param>
/// <param name="Diagnostics">What to report about it.</param>
/// <param name="FullName">Its full name, without <c>global::</c>, which names its model description.</param>
/// <param name="Models">The names of the models it was given, in its attributes' order.</param>
internal sealed record ContextInfo(
	string HintName,
	string? Namespace,
	EquatableArray<string> Containers,
	string Name,
	bool IsValid,
	EquatableArray<ModelTypeInfo> Types,
	EquatableArray<DiagnosticInfo> Diagnostics,
	string FullName,
	EquatableArray<string> Models);
