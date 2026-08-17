namespace GameBackend.Services;

/// <summary>
/// Injectable time seam so the "server UTC date" business rule is testable
/// without depending on the real system clock.
/// </summary>
public interface IClock
{
    DateTime UtcNow { get; }
}

public class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
