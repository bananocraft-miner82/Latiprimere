using System.Linq;
using Microsoft.CodeAnalysis;

namespace Latiprimere.Documents.Generators;

/// <summary>
/// A diagnostic to report, kept as values so the generator's steps can be cached.
/// </summary>
/// <param name="Descriptor">What it is.</param>
/// <param name="Location">Where, or <see langword="null"/>.</param>
/// <param name="Arguments">Its message's arguments.</param>
internal sealed record DiagnosticInfo(DiagnosticDescriptor Descriptor, LocationInfo? Location, EquatableArray<string> Arguments)
{
	/// <summary>
	/// Makes a diagnostic to report.
	/// </summary>
	/// <param name="descriptor">What it is.</param>
	/// <param name="location">Where, or <see langword="null"/>.</param>
	/// <param name="arguments">Its message's arguments.</param>
	/// <returns>The diagnostic.</returns>
	public static DiagnosticInfo Create(DiagnosticDescriptor descriptor, LocationInfo? location, params string[] arguments)
	{
		return new DiagnosticInfo(descriptor, location, new EquatableArray<string>(arguments));
	}

	/// <summary>
	/// Gives the diagnostic.
	/// </summary>
	/// <returns>The diagnostic.</returns>
	public Diagnostic ToDiagnostic()
	{
		return Diagnostic.Create(this.Descriptor, this.Location?.ToLocation() ?? Microsoft.CodeAnalysis.Location.None, this.Arguments.Cast<object>().ToArray());
	}
}
