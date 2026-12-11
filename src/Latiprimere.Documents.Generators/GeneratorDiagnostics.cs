using Microsoft.CodeAnalysis;

namespace Latiprimere.Documents.Generators;

/// <summary>
/// The diagnostics the generator reports (ADR 0079, T4).
/// </summary>
internal static class GeneratorDiagnostics
{
	/// <summary>The category of them all.</summary>
	private const string Category = "Latiprimere.Documents";

	/// <summary>Gets a context the generator can't complete.</summary>
	public static DiagnosticDescriptor ContextInvalid { get; } = new DiagnosticDescriptor(
		"LPDT001",
		"A DocumentModelContext the generator can't complete",
		"{0} can't be completed as a DocumentModelContext: {1}",
		GeneratorDiagnostics.Category,
		DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	/// <summary>Gets a model type the context can't describe.</summary>
	public static DiagnosticDescriptor ModelInvalid { get; } = new DiagnosticDescriptor(
		"LPDT002",
		"A model type the context can't describe",
		"{0} can't be a model: {1}",
		GeneratorDiagnostics.Category,
		DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	/// <summary>Gets a property templates can't use.</summary>
	public static DiagnosticDescriptor PropertySkipped { get; } = new DiagnosticDescriptor(
		"LPDT003",
		"A property templates can't use",
		"{0}.{1} isn't described for templates: {2}",
		GeneratorDiagnostics.Category,
		DiagnosticSeverity.Info,
		isEnabledByDefault: true);

	/// <summary>Gets two model types with one name.</summary>
	public static DiagnosticDescriptor NameTaken { get; } = new DiagnosticDescriptor(
		"LPDT004",
		"Two model types with one name in a context",
		"{0} and {1} would both be named {2} in the context; describe them in different contexts",
		GeneratorDiagnostics.Category,
		DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	/// <summary>Gets a template's path that doesn't fit its model.</summary>
	public static DiagnosticDescriptor TemplatePath { get; } = new DiagnosticDescriptor(
		"LPDT010",
		"A template's path doesn't fit its model",
		"{0}: {1}",
		GeneratorDiagnostics.Category,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true);

	/// <summary>Gets a template that can't be checked.</summary>
	public static DiagnosticDescriptor TemplateUnreadable { get; } = new DiagnosticDescriptor(
		"LPDT011",
		"A template that can't be checked",
		"The template can't be checked: {0}",
		GeneratorDiagnostics.Category,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true);

	/// <summary>Gets a template for a model no context describes.</summary>
	public static DiagnosticDescriptor TemplateModelUnknown { get; } = new DiagnosticDescriptor(
		"LPDT012",
		"A template for a model no context describes",
		"The template is for the model {0}, which no DocumentModelContext in this project describes, so its paths can't be checked",
		GeneratorDiagnostics.Category,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true);
}
