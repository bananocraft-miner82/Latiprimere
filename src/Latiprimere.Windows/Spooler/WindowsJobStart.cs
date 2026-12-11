namespace Latiprimere.Windows.Spooler;

/// <summary>
/// What is set on a spooler job as soon as its ID is known, before any of its data is written: paused, so it isn't
/// printed until it's resumed, and its priority (ADR 0077).
/// </summary>
/// <param name="Hold">Whether to pause the job.</param>
/// <param name="Priority">The spooler priority to give it, 1 to 99, or <see langword="null"/> for the queue's
/// default.</param>
internal readonly record struct WindowsJobStart(bool Hold, int? Priority)
{
	/// <summary>The spooler's highest job priority (MAX_PRIORITY).</summary>
	internal const int MaximumSpoolerPriority = 99;

	/// <summary>Gets a start that sets nothing.</summary>
	internal static WindowsJobStart None
	{
		get
		{
			return default;
		}
	}

	/// <summary>Gets a value indicating whether anything is set.</summary>
	internal bool IsSet
	{
		get
		{
			return this.Hold || this.Priority is not null;
		}
	}

	/// <summary>
	/// Reads what a job's options set: <see cref="PrintOptions.Hold"/>, and <see cref="PrintOptions.Priority"/> on the
	/// spooler's scale, where 100 becomes 99.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <returns>The start.</returns>
	internal static WindowsJobStart From(PrintOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		return new WindowsJobStart(options.Hold, options.Priority is int priority ? WindowsJobStart.ToSpoolerPriority(priority) : null);
	}

	/// <summary>
	/// Puts a priority from 1 to 100 on the spooler's 1 to 99.
	/// </summary>
	/// <param name="priority">The priority, 1 to 100.</param>
	/// <returns>The spooler's priority.</returns>
	internal static int ToSpoolerPriority(int priority)
	{
		return Math.Min(priority, WindowsJobStart.MaximumSpoolerPriority);
	}
}
