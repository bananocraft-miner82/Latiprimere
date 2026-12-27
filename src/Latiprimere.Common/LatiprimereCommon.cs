namespace Latiprimere;

/// <summary>
/// Marks an assembly that compiles Latiprimere.Common's source (ADR 0085, D4).
/// </summary>
/// <remarks>
/// Every library that links an area compiles this type too, and names it here. A library that also sees another
/// assembly's copy, through <c>InternalsVisibleTo</c>, then fails to build with CS0436, rather than carrying a second
/// copy that nothing reports until it's used.
/// </remarks>
internal static class LatiprimereCommon
{
	/// <summary>
	/// Gets this type, named so that a second copy in sight is always reported.
	/// </summary>
	internal static Type Marker { get; } = typeof(LatiprimereCommon);
}
