namespace Latiprimere;

/// <summary>
/// A printer whose driver has a settings window of its own, as printers on Windows do. It is the only way to reach some
/// drivers' features (ADR 0096).
/// </summary>
/// <remarks>
/// Ask for it with <see cref="IPrinter.GetFeature{T}"/>, not a cast. Printers that Latiprimere reaches without a driver
/// don't have it.
/// <code>
/// if (printer.GetFeature&lt;IPrinterSettingsWindow&gt;() is { } settings)
/// {
///     options = await settings.ShowSettingsAsync(options, windowHandle) ?? options;
/// }
/// </code>
/// </remarks>
public interface IPrinterSettingsWindow
{
	/// <summary>
	/// Shows the driver's settings window, starting from a job's options, and gives the options with what the user chose.
	/// It changes nothing about the printer itself.
	/// </summary>
	/// <param name="options">The options to start from.</param>
	/// <param name="ownerWindow">The native handle of the window it belongs to, an HWND on Windows, which can't be used
	/// while it is open; or zero for none.</param>
	/// <param name="cancellationToken">Closes the window, as if the user had cancelled it.</param>
	/// <returns>
	/// The options to print with, or <see langword="null"/> if the user cancelled. What the driver keeps to itself is in
	/// <see cref="PrintOptions.VendorOptions"/>, for this printer only. The settings Latiprimere has a name for are there
	/// under that name, but only those the user changed; the others stay as they were in <paramref name="options"/>.
	/// </returns>
	/// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">An option's value isn't one the printer has.</exception>
	/// <exception cref="NotSupportedException">The printer can't do what an option asks.</exception>
	/// <exception cref="PrintException">The window couldn't be shown, or the printer is gone.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
	/// <remarks>
	/// It can be called from any thread, and doesn't block it: the window runs on a thread of its own. The owner's thread
	/// has to go on handling its window's messages, so don't wait there with <c>Task.Wait</c> or <c>Task.Result</c>.
	/// </remarks>
	Task<PrintOptions?> ShowSettingsAsync(PrintOptions options, nint ownerWindow = 0, CancellationToken cancellationToken = default);
}
