using GameBackend.Services;

namespace GameBackend.Tests.Fakes;

/// <summary>Test seam for IClock: lets tests pin "server UTC date" to a known value.</summary>
public class FixedClock : IClock
{
    public FixedClock(DateTime utcNow) => UtcNow = utcNow;

    public DateTime UtcNow { get; set; }
}
