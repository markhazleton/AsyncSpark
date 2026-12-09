namespace AsyncSpark.Tests.Support;

/// <summary>A clock whose timers run only when a test explicitly advances time.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private readonly object _sync = new();
    private readonly List<ManualTimer> _timers = [];
    private readonly List<(TimeSpan Delay, TaskCompletionSource Ready)> _waiting = [];
    private long _ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() { lock (_sync) return _ticks; }
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(GetTimestamp());
    public int ActiveTimers { get { lock (_sync) return _timers.Count(t => t.Active); } }
    public int TimersCreated { get { lock (_sync) return _timers.Count; } }

    public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state);
        lock (_sync) _timers.Add(timer);
        timer.Change(dueTime, period);
        return timer;
    }

    public Task WaitForDelayAsync(TimeSpan delay)
    {
        lock (_sync)
        {
            if (_timers.Any(t => t.Active && t.Delay == delay)) return Task.CompletedTask;
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _waiting.Add((delay, ready));
            return ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    public void Advance(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        ManualTimer[] due;
        lock (_sync)
        {
            _ticks += elapsed.Ticks;
            due = _timers.Where(t => t.Active && t.Due <= _ticks).ToArray();
        }
        foreach (var timer in due) timer.Fire();
    }

    private sealed class ManualTimer(ManualTimeProvider owner, TimerCallback callback, object state) : ITimer
    {
        private bool _disposed;
        private TimeSpan _period;
        public TimeSpan Delay { get; private set; }
        public long Due { get; private set; } = long.MaxValue;
        public bool Active => !_disposed && Due != long.MaxValue;

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (owner._sync)
            {
                if (_disposed) return false;
                Delay = dueTime;
                Due = dueTime == Timeout.InfiniteTimeSpan ? long.MaxValue : owner._ticks + dueTime.Ticks;
                _period = period;
                foreach (var item in owner._waiting.Where(w => w.Delay == dueTime).ToArray())
                {
                    item.Ready.TrySetResult();
                    owner._waiting.Remove(item);
                }
                return true;
            }
        }

        public void Fire()
        {
            lock (owner._sync)
            {
                if (!Active || Due > owner._ticks) return;
                Due = _period > TimeSpan.Zero ? owner._ticks + _period.Ticks : long.MaxValue;
            }
            callback(state);
        }

        public void Dispose() { lock (owner._sync) { _disposed = true; Due = long.MaxValue; } }
        public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
    }
}
