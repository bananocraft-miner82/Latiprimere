namespace Latiprimere.Ipp.Testing.Fakes;

/// <summary>
/// A clock whose time, and timers, move only when a test moves it: a timer made on it, such as one behind
/// <see cref="CancellationTokenSource(TimeSpan, TimeProvider)"/>, fires when <see cref="Advance"/> passes its time,
/// on the thread that moved it, however busy the machine. <see cref="ManualTimeProvider"/>'s timers run on real time.
/// </summary>
public sealed class ManualClock : TimeProvider
{
	private readonly Lock gate = new Lock();                        // Guards the time and the timers
	private readonly List<ManualClockTimer> timers = new List<ManualClockTimer>(); // Every timer not disposed
	private DateTimeOffset now = new DateTimeOffset(2026, 11, 18, 12, 0, 0, TimeSpan.Zero); // The time it gives

	/// <inheritdoc/>
	/// <remarks>Ticks, so a timestamp is the time it gives.</remarks>
	public override long TimestampFrequency
	{
		get
		{
			return TimeSpan.TicksPerSecond;
		}
	}

	/// <inheritdoc/>
	public override long GetTimestamp()
	{
		return this.GetUtcNow().UtcTicks;
	}

	/// <inheritdoc/>
	public override DateTimeOffset GetUtcNow()
	{
		lock (this.gate)
		{
			return this.now;
		}
	}

	/// <inheritdoc/>
	public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
	{
		ArgumentNullException.ThrowIfNull(callback);

		ManualClockTimer timer = new ManualClockTimer(this, callback, state);

		lock (this.gate)
		{
			this.timers.Add(timer);
		}

		timer.Change(dueTime, period);

		return timer;
	}

	/// <summary>
	/// Moves the time on, firing each timer whose time it passes, in the order they come due.
	/// </summary>
	/// <param name="time">How far.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="time"/> is negative.</exception>
	public void Advance(TimeSpan time)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(time, TimeSpan.Zero);

		DateTimeOffset target;

		lock (this.gate)
		{
			target = this.now + time;
		}

		while (true)
		{
			ManualClockTimer? due;

			lock (this.gate)
			{
				due = this.timers
					.Where(timer => timer.DueAt is DateTimeOffset dueAt && dueAt <= target)
					.MinBy(timer => timer.DueAt);

				if (due is null)
				{
					this.now = target;

					return;
				}

				this.now = due.DueAt!.Value;
				due.DueAt = due.Period > TimeSpan.Zero ? this.now + due.Period : null;
			}

			// Outside the lock, so the callback can set timers of its own
			due.Fire();
		}
	}

	/// <summary>
	/// Sets when a timer next fires.
	/// </summary>
	/// <param name="timer">The timer.</param>
	/// <param name="dueTime">The time from now, or <see cref="Timeout.InfiniteTimeSpan"/> for never.</param>
	/// <param name="period">The time between later firings, or <see cref="Timeout.InfiniteTimeSpan"/> or zero for
	/// none.</param>
	/// <returns>Whether the timer could be set, as it isn't disposed.</returns>
	private bool Change(ManualClockTimer timer, TimeSpan dueTime, TimeSpan period)
	{
		lock (this.gate)
		{
			if (!this.timers.Contains(timer))
			{
				return false;
			}

			timer.DueAt = dueTime == Timeout.InfiniteTimeSpan ? null : this.now + dueTime;
			timer.Period = period;

			return true;
		}
	}

	/// <summary>
	/// Stops a timer for good.
	/// </summary>
	/// <param name="timer">The timer.</param>
	private void Remove(ManualClockTimer timer)
	{
		lock (this.gate)
		{
			this.timers.Remove(timer);
		}
	}

	/// <summary>
	/// A timer on a <see cref="ManualClock"/>.
	/// </summary>
	private sealed class ManualClockTimer : ITimer
	{
		private readonly ManualClock clock;      // The clock it runs on
		private readonly TimerCallback callback; // What it calls
		private readonly object? state;          // What it passes

		/// <summary>
		/// Initialises a new instance of the <see cref="ManualClockTimer"/> class, not yet set.
		/// </summary>
		/// <param name="clock">The clock it runs on.</param>
		/// <param name="callback">What it calls.</param>
		/// <param name="state">What it passes.</param>
		public ManualClockTimer(ManualClock clock, TimerCallback callback, object? state)
		{
			this.clock = clock;
			this.callback = callback;
			this.state = state;
		}

		/// <summary>Gets or sets when it next fires, or <see langword="null"/> for never; guarded by the clock.</summary>
		public DateTimeOffset? DueAt { get; set; }

		/// <summary>Gets or sets the time between firings; guarded by the clock.</summary>
		public TimeSpan Period { get; set; }

		/// <inheritdoc/>
		public bool Change(TimeSpan dueTime, TimeSpan period)
		{
			return this.clock.Change(this, dueTime, period);
		}

		/// <summary>
		/// Calls the callback.
		/// </summary>
		public void Fire()
		{
			this.callback(this.state);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			this.clock.Remove(this);
		}

		/// <inheritdoc/>
		public ValueTask DisposeAsync()
		{
			this.Dispose();

			return ValueTask.CompletedTask;
		}
	}
}
