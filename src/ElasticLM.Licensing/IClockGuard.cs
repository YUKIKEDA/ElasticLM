namespace ElasticLM.Licensing;

// design §11.4.

/// <summary>
/// Detects a clock set back past the last time a token was accepted.
/// </summary>
public interface IClockGuard
{
    /// <summary>
    /// Checks the current time against the last time seen, and records the new time when the check passes.
    /// </summary>
    /// <param name="now">The current time from the verifier's <see cref="TimeProvider"/>.</param>
    /// <param name="tokenIssuedAt">The <c>iat</c> of the verified token. It is a floor the clock cannot go below.</param>
    /// <param name="allowedSkew">The allowed clock skew.</param>
    /// <returns><see langword="true"/> when the clock has not been set back; otherwise <see langword="false"/>.</returns>
    bool Observe(DateTimeOffset now, DateTimeOffset tokenIssuedAt, TimeSpan allowedSkew);

    // design §11.4 step 4.

    /// <summary>
    /// Takes the service's time as the last time seen, after the license file of an online activation, trial, or refresh
    /// is kept, so a device whose clock was set forward and back recovers. The time is the <c>iat</c> of a token checked without this guard. A
    /// guard without state does nothing.
    /// </summary>
    /// <param name="serverTime">The service's time.</param>
    void AcceptServerTime(DateTimeOffset serverTime) { }
}

// design §11.2 step 6.

/// <summary>
/// A clock guard without state. It accepts every time; the verifier still rejects a token issued in the future.
/// </summary>
public sealed class StatelessClockGuard : IClockGuard
{
    /// <summary>Gets the shared instance.</summary>
    public static StatelessClockGuard Instance { get; } = new();

    /// <inheritdoc />
    public bool Observe(DateTimeOffset now, DateTimeOffset tokenIssuedAt, TimeSpan allowedSkew) => true;
}
