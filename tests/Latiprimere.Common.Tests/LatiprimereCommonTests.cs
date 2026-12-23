using System.Reflection;
using Xunit;

namespace Latiprimere.Common.Tests;

/// <summary>
/// Latiprimere.Common is compiled into libraries, internal, so it has no public type that would become theirs, and its
/// marker names itself for the check against a second copy.
/// </summary>
public sealed class LatiprimereCommonTests
{
	[Fact]
	public void GivenLatiprimereCommonWhenItsTypesAreListedThenNoneIsPublic()
	{
		// Arrange
		Assembly common = typeof(LatiprimereCommon).Assembly;

		// Act
		Type[] exported = common.GetExportedTypes();

		// Assert
		Assert.Empty(exported);
	}

	[Fact]
	public void GivenTheMarkerWhenReadThenItIsItsOwnType()
	{
		// Arrange (nothing to arrange)

		// Act
		Type marker = LatiprimereCommon.Marker;

		// Assert
		Assert.Equal(typeof(LatiprimereCommon), marker);
	}
}
