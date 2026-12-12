namespace DynamicIsland;

sealed class Countdown(TimeProvider? time = null)
{
    TimeSpan _remaining;
    readonly TimeProvider _clock = time ?? TimeProvider.System;
    long _resumedAt;

    public TimeSpan Total { get; private set; }

    public bool IsActive { get; private set; }

    public bool IsRunning { get; private set; }

    public TimeSpan Remaining
    {
        get
        {
            TimeSpan left = IsRunning ? _remaining - _clock.GetElapsedTime(_resumedAt) : _remaining;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    public double RemainingShare => Total > TimeSpan.Zero ? Remaining / Total : 0;

    public void Start(TimeSpan total)
    {
        Total = _remaining = total;
        _resumedAt = _clock.GetTimestamp();
        IsActive = IsRunning = true;
    }

    public void Toggle()
    {
        if (!IsActive) return;
        if (IsRunning) _remaining = Remaining;
        else _resumedAt = _clock.GetTimestamp();
        IsRunning = !IsRunning;
    }

    public void Stop()
    {
        IsActive = IsRunning = false;
        _remaining = TimeSpan.Zero;
    }
}
