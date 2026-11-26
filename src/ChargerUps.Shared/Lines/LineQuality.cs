namespace ChargerUps.Shared.Lines;

/// <summary>
/// How the last attempts on a line went: the percent answered, over a sliding window.
/// A request that got an answer brings its misses along; one lost for good counts only in a line test,
/// so a device switched off does not pass for a bad line.
/// </summary>
public sealed class LineQuality(int size = 100)
{
    private readonly bool[] _answered = new bool[size];
    private readonly Lock _gate = new();
    private int _count;
    private int _next;
    private int _good;
    private volatile int _percent = -1;

    public int Size => _answered.Length;

    /// <summary>Rounded down, so 100 means not a single miss; null until the line has carried a request.</summary>
    public int? Percent
    {
        get
        {
            var percent = _percent;
            return percent < 0 ? null : percent;
        }
    }

    /// <summary>Raised on the thread that made the request, only when the percent moves.</summary>
    public event EventHandler<int?>? Changed;

    /// <summary>For the transport: one request, the attempts it missed, and whether one was answered.</summary>
    public void Count(int misses, bool answered)
    {
        bool changed;
        lock (_gate)
        {
            for (var i = 0; i < misses; i++)
            {
                Put(false);
            }
            if (answered)
            {
                Put(true);
            }
            var percent = _good * 100 / _count;
            changed = percent != _percent;
            _percent = percent;
        }
        if (changed)
        {
            Changed?.Invoke(this, Percent);
        }
    }

    private void Put(bool answered)
    {
        if (_count < _answered.Length)
        {
            _count++;
        }
        else if (_answered[_next])
        {
            _good--;
        }
        _answered[_next] = answered;
        if (answered)
        {
            _good++;
        }
        _next = (_next + 1) % _answered.Length;
    }
}
