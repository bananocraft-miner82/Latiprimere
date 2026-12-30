using System.Diagnostics;
using Avalonia.Input;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Views;

/// <summary>
/// Tells a key that is held down from one pressed again, which Avalonia doesn't say, so that holding a key deletes one page
/// rather than all of them.
/// </summary>
internal sealed class KeyHold
{
	/// <summary>
	/// How soon after a key is let go of it can't have been pressed again by hand. On Linux, a key that is held is let go of
	/// and pressed again for each repeat, at the same moment.
	/// </summary>
	private static readonly TimeSpan RepeatGap = TimeSpan.FromMilliseconds(50);

	/// <summary>The key, or <see langword="null"/> for none.</summary>
	private Key? held;

	/// <summary>When it was let go of, or <see langword="null"/> while it is down.</summary>
	private long? releasedAt;

	/// <summary>
	/// Starts with a key that has just done something.
	/// </summary>
	/// <param name="key">The key.</param>
	public void Start(Key key)
	{
		this.held = key;
		this.releasedAt = null;
	}

	/// <summary>
	/// Says whether a key that goes down is only still held.
	/// </summary>
	/// <param name="key">The key.</param>
	/// <returns>Whether it is, and should do nothing.</returns>
	public bool IsRepeat(Key key)
	{
		if (key != this.held)
		{
			return false;
		}

		if (this.releasedAt is long released && Stopwatch.GetElapsedTime(released) > KeyHold.RepeatGap)
		{
			this.held = null;

			return false;
		}

		this.releasedAt = null;

		return true;
	}

	/// <summary>
	/// Notes that a key is let go of.
	/// </summary>
	/// <param name="key">The key.</param>
	public void End(Key key)
	{
		if (key == this.held)
		{
			this.releasedAt = Stopwatch.GetTimestamp();
		}
	}

	/// <summary>
	/// Forgets the key, as when another window gets the keyboard, and with it the key's release.
	/// </summary>
	public void Clear()
	{
		this.held = null;
	}
}
