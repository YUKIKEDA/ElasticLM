using ElasticLM.Client;
using Microsoft.Extensions.Time.Testing;

namespace ElasticLM.Service.Tests;

/// <summary>
/// Moves a fake clock through the renewal and the retries of one lease (design §12.7.3) one renewal at a time: each move
/// reaches the next renewal's due time, and the clock stands still until the client has ended that renewal, so that the
/// 30-second time limit of a renewal that reached the server (design §12.1) does not run out while the server answers.
/// </summary>
/// <remarks>
/// Until Issue #588 the tests moved the clock 5 s at a time with 20 ms of real time between the moves. Six moves while one
/// renewal was out ended it, and the client named it in the next retry as a request that was written and not answered
/// (design §10.4 step 2): the failure on windows-latest had that shape, and a wait of 300 ms put into the service's renewal
/// brought it in every run.
/// </remarks>
internal sealed class RenewalRetries : IDisposable
{
    private static readonly TimeSpan FirstRetry = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan LastRetry = TimeSpan.FromSeconds(60);

    private readonly LicenseClient _client;
    private readonly FakeTimeProvider _time;
    private readonly Recorder _relay;
    private int _ended;

    /// <summary>
    /// Initializes a new instance of the <see cref="RenewalRetries"/> class.
    /// </summary>
    /// <param name="client">The client that holds the lease, its only lease that renews.</param>
    /// <param name="time">The client's clock.</param>
    /// <param name="relay">The relay the client sends through.</param>
    public RenewalRetries(LicenseClient client, FakeTimeProvider time, Recorder relay)
    {
        _client = client;
        _time = time;
        _relay = relay;
        _client.LeaseStateChanged += OnChanged;
    }

    /// <summary>
    /// Moves the clock by <paramref name="by"/>, to the due time of the next renewal or retry, and waits until the client
    /// has ended it: the renewal fails, or it changes the lease's state. A renewal that the relay holds is ended by moving
    /// the clock its 30-second time limit once the relay holds it.
    /// </summary>
    /// <param name="by">How far the next renewal or retry is.</param>
    /// <returns>A task that completes when the client has ended the renewal and set the next one.</returns>
    public async Task RenewAsync(TimeSpan by)
    {
        int ended = Volatile.Read(ref _ended);
        int held = _relay.HeldRenewals().Length;
        _time.Advance(by);
        await TestService.WaitForAsync(() => Task.FromResult(Volatile.Read(ref _ended) > ended || _relay.HeldRenewals().Length > held));
        if (Volatile.Read(ref _ended) == ended)
        {
            // The renewal's time limit was set when it was sent, at the time of the move above, and the clock has not moved
            // since.
            _time.Advance(BoundedAnswer.Deadline);
            await TestService.WaitForAsync(() => Task.FromResult(Volatile.Read(ref _ended) > ended));
        }
    }

    /// <summary>
    /// Moves the clock to each retry in turn, 15 s, 30 s, and then 60 s after each failure, until <paramref name="lease"/>
    /// is no longer Retrying. A retry that comes later than its move fails the test; one that comes earlier is not seen, so
    /// the intervals themselves are not checked here. The 60 moves pass a lease's expiry when an hour's lease is renewed
    /// after 20 minutes (15 s + 30 s + 58 × 60 s = 3,525 s against 2,400 s left), where the lease is Lost.
    /// </summary>
    /// <param name="lease">The lease, Retrying after its first failed renewal.</param>
    /// <returns>A task that completes when the lease is no longer Retrying.</returns>
    public async Task UntilSettledAsync(Lease lease)
    {
        TimeSpan delay = FirstRetry;
        for (int i = 0; i < 60 && lease.State == LeaseState.Retrying; i++)
        {
            await RenewAsync(delay);
            delay = delay * 2 > LastRetry ? LastRetry : delay * 2;
        }

        Assert.NotEqual(LeaseState.Retrying, lease.State);
    }

    /// <inheritdoc/>
    public void Dispose() => _client.LeaseStateChanged -= OnChanged;

    // The client raises one event at the end of each renewal that fails (Retrying with the error) or that changes the state
    // (Held after Retrying, Lost); a renewal from Held that succeeds raises none, so the renewals moved to here are of those
    // kinds. It raises the event after it set the next renewal, so the next move of the clock finds that timer. A renewal that
    // an on-premises server answers ELM_UNKNOWN_LEASE raises more than one (Reclaiming, then the state after the reclaim);
    // the waits count with >, so they still end, but none of these tests reaches it.
    private void OnChanged(object? sender, LeaseStateChangedEventArgs e) => Interlocked.Increment(ref _ended);
}
