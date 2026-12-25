namespace Latiprimere.Outbox.Tests.Fakes;

/// <summary>
/// A clock that moves only when told to, with timers that fire as it moves, so hours of waiting pass at once.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
	private readonly object sync = new object();               // Guards the time and the timers
	private readonly List<ManualTimer> timers = [];            // Timers not yet disposed
	private DateTimeOffset now;                                // The time it gives

	/// <summary>
	/// Initialises a new instance of the <see cref="ManualTimeProvider"/> class.
	/// </summary>
	/// <param name="now">The time it starts at.</param>
	public ManualTimeProvider(DateTimeOffset now)
	{
		this.now = now;
	}

	/// <summary>
	/// Gets how many timers are waiting to fire.
	/// </summary>
	public int PendingTimers
	{
		get
		{
			lock (this.sync)
			{
				return this.timers.Count(timer => timer.Due is not null);
			}
		}
	}

	/// <inheritdoc/>
	public override DateTimeOffset GetUtcNow()
	{
		lock (this.sync)
		{
			return this.now;
		}
	}

	/// <inheritdoc/>
	public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
	{
		ManualTimer timer = new ManualTimer(this, callback, state);

		lock (this.sync)
		{
			this.timers.Add(timer);
		}

		timer.Change(dueTime, period);
		this.Advance(TimeSpan.Zero);

		return timer;
	}

	/// <summary>
	/// Moves the clock on, firing each timer that falls due, in order. Each fires on the thread pool, as a real timer
	/// does, not on the caller's thread: there, the outbox's continuations ran inside the test's own call and could hang
	/// it. It never moves the clock back: a timer made on another thread advances by nothing, and finishing after a
	/// test's own advance mustn't undo it, which left a retry waiting for a time that had already passed.
	/// </summary>
	/// <param name="by">How far.</param>
	public void Advance(TimeSpan by)
	{
		DateTimeOffset until;

		lock (this.sync)
		{
			until = this.now + by;
		}

		while (true)
		{
			ManualTimer? next;

			lock (this.sync)
			{
				next = this.timers.Where(timer => timer.Due is DateTimeOffset due && due <= until).MinBy(timer => timer.Due);

				if (next is null)
				{
					if (until > this.now)
					{
						this.now = until;
					}

					return;
				}

				if (next.Due > this.now)
				{
					this.now = next.Due.Value;
				}

				next.Due = next.Period is TimeSpan period ? this.now + period : null;
			}

			ThreadPool.UnsafeQueueUserWorkItem(static timer => timer.Fire(), next, preferLocal: false);
		}
	}

	/// <summary>
	/// Waits, in real time, until at least a number of timers are waiting to fire.
	/// </summary>
	/// <param name="count">How many.</param>
	/// <returns>A task that completes once they are.</returns>
	/// <exception cref="TimeoutException">They weren't, within 10 seconds.</exception>
	public async Task WaitForTimersAsync(int count)
	{
		DateTime giveUp = DateTime.UtcNow.AddSeconds(10);

		while (this.PendingTimers < count)
		{
			if (DateTime.UtcNow > giveUp)
			{
				throw new TimeoutException($"{this.PendingTimers} timers were waiting, not {count}.");
			}

			await Task.Delay(5);
		}
	}

	/// <summary>
	/// A timer of the manual clock.
	/// </summary>
	private sealed class ManualTimer : ITimer
	{
		private readonly ManualTimeProvider clock;              // The clock it belongs to
		private readonly TimerCallback callback;                // What it calls
		private readonly object? state;                         // What it passes

		/// <summary>
		/// Initialises a new instance of the <see cref="ManualTimer"/> class.
		/// </summary>
		/// <param name="clock">The clock it belongs to.</param>
		/// <param name="callback">What it calls.</param>
		/// <param name="state">What it passes.</param>
		public ManualTimer(ManualTimeProvider clock, TimerCallback callback, object? state)
		{
			this.clock = clock;
			this.callback = callback;
			this.state = state;
		}

		/// <summary>
		/// Gets or sets when it fires next, or <see langword="null"/> for not at all. Guarded by the clock.
		/// </summary>
		public DateTimeOffset? Due { get; set; }

		/// <summary>
		/// Gets or sets how often it fires after that, or <see langword="null"/> for once.
		/// </summary>
		public TimeSpan? Period { get; set; }

		/// <inheritdoc/>
		public bool Change(TimeSpan dueTime, TimeSpan period)
		{
			lock (this.clock.sync)
			{
				this.Due = dueTime == Timeout.InfiniteTimeSpan ? null : this.clock.now + dueTime;
				this.Period = period == Timeout.InfiniteTimeSpan || period == TimeSpan.Zero ? null : period;
			}

			return true;
		}

		/// <summary>
		/// Calls its callback.
		/// </summary>
		public void Fire()
		{
			this.callback(this.state);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			lock (this.clock.sync)
			{
				this.Due = null;
				this.clock.timers.Remove(this);
			}
		}

		/// <inheritdoc/>
		public ValueTask DisposeAsync()
		{
			this.Dispose();

			return ValueTask.CompletedTask;
		}
	}
}
