namespace Latiprimere.Ipp.Documents;

/// <summary>
/// How the reverse orientations turn a page laid out in the forward one (ADR 0067): reverse landscape is landscape
/// turned the other way, and reverse portrait is portrait upside down.
/// </summary>
internal static class PageTurns
{
	/// <summary>
	/// Checks whether an orientation is one of the reverse ones.
	/// </summary>
	/// <param name="orientation">The orientation.</param>
	/// <returns>Whether it is <see cref="PageOrientation.ReverseLandscape"/> or
	/// <see cref="PageOrientation.ReversePortrait"/>.</returns>
	internal static bool IsReverse(PageOrientation orientation)
	{
		return orientation is PageOrientation.ReverseLandscape or PageOrientation.ReversePortrait;
	}

	/// <summary>
	/// Gives the orientation a page is laid out in: a reverse orientation's forward one.
	/// </summary>
	/// <param name="orientation">The job's orientation.</param>
	/// <returns><see cref="PageOrientation.Landscape"/> for reverse landscape, <see cref="PageOrientation.Portrait"/>
	/// for reverse portrait, and any other as it is.</returns>
	internal static PageOrientation ToForward(PageOrientation orientation)
	{
		return orientation switch
		{
			PageOrientation.ReverseLandscape => PageOrientation.Landscape,
			PageOrientation.ReversePortrait  => PageOrientation.Portrait,
			_                                => orientation,
		};
	}

	/// <summary>
	/// Gives the reverse of a forward orientation, for a page laid out in it that is to be printed reversed.
	/// </summary>
	/// <param name="isLandscape">Whether the page is laid out landscape.</param>
	/// <param name="reversed">Whether it is printed reversed.</param>
	/// <returns>The orientation to print it in.</returns>
	internal static PageOrientation ToOrientation(bool isLandscape, bool reversed)
	{
		return (isLandscape, reversed) switch
		{
			(true, true)   => PageOrientation.ReverseLandscape,
			(true, false)  => PageOrientation.Landscape,
			(false, true)  => PageOrientation.ReversePortrait,
			(false, false) => PageOrientation.Portrait,
		};
	}

	/// <summary>
	/// Works out how far a page laid out in an orientation's forward one is turned clockwise as it is printed, as a
	/// PDF page's <c>/Rotate</c> says: reverse landscape a quarter, so the top of a landscape page is along the
	/// paper's right edge, as IPP's <c>reverse-landscape</c> has it; reverse portrait half way round.
	/// </summary>
	/// <param name="orientation">The job's orientation.</param>
	/// <returns>The turn in degrees: 0, 90 or 180.</returns>
	internal static int ToPdfRotation(PageOrientation orientation)
	{
		return orientation switch
		{
			PageOrientation.ReverseLandscape => 90,
			PageOrientation.ReversePortrait  => 180,
			_                                => 0,
		};
	}
}
