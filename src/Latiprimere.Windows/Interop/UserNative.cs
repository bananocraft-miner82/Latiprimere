using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Latiprimere.Windows.Interop;

/// <summary>
/// Source-generated declarations for the user32.dll and kernel32.dll functions that close a driver's window.
/// </summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class UserNative
{
	/// <summary>WM_CLOSE: asks a window to close, as its close button does.</summary>
	internal const uint CloseMessage = 0x0010;

	private const string LibraryName = "user32.dll";

	/// <summary>GetCurrentThreadId.</summary>
	/// <returns>The calling thread's ID.</returns>
	[LibraryImport("kernel32.dll", EntryPoint = "GetCurrentThreadId")]
	internal static partial uint GetCurrentThreadId();

	/// <summary>EnumThreadWindows: calls a function for each top-level window of a thread.</summary>
	/// <param name="threadId">The thread.</param>
	/// <param name="callback">Called with the window and <paramref name="parameter"/>; returns 0 to stop.</param>
	/// <param name="parameter">Passed on.</param>
	/// <returns>Whether every window was seen.</returns>
	[LibraryImport(UserNative.LibraryName, EntryPoint = "EnumThreadWindows")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static partial bool EnumThreadWindows(uint threadId, delegate* unmanaged<nint, nint, int> callback, nint parameter);

	/// <summary>IsWindowVisible.</summary>
	/// <param name="window">The window.</param>
	/// <returns>Whether it is shown.</returns>
	[LibraryImport(UserNative.LibraryName, EntryPoint = "IsWindowVisible")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static partial bool IsWindowVisible(nint window);

	/// <summary>IsWindowEnabled.</summary>
	/// <param name="window">The window.</param>
	/// <returns>Whether it takes input, rather than waiting for a window it opened.</returns>
	[LibraryImport(UserNative.LibraryName, EntryPoint = "IsWindowEnabled")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static partial bool IsWindowEnabled(nint window);

	/// <summary>PostMessageW: leaves a message for a window, without waiting for it.</summary>
	/// <param name="window">The window.</param>
	/// <param name="message">The message.</param>
	/// <param name="wideParameter">Its first parameter.</param>
	/// <param name="longParameter">Its second.</param>
	/// <returns>Whether it was left.</returns>
	[LibraryImport(UserNative.LibraryName, EntryPoint = "PostMessageW")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static partial bool PostMessage(nint window, uint message, nint wideParameter, nint longParameter);
}
