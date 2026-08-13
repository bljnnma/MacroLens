using Scorecard.Api.Features.Ingestion;
using Xunit;

namespace Scorecard.Api.Tests.Scheduling;

/// <summary>
/// A scheduler that cannot tell a slow provider from a shutting-down host
/// records neither, and a source can then rot behind a schedule row that still
/// reads as healthy. These pin the distinction.
/// </summary>
public class SyncFailureClassificationTests
{
    /// <summary>
    /// The case that actually bit: HttpClient surfaces its own request timeout
    /// as a TaskCanceledException on an UNCANCELLED token. Treating that as a
    /// shutdown aborted the tick silently — no failure count, no error, no
    /// backoff, and every source ordered after it went unpolled.
    /// </summary>
    [Fact]
    public void A_provider_timeout_is_a_failure_not_a_shutdown()
    {
        Assert.False(SyncRunner.IsShutdown(new TaskCanceledException(), CancellationToken.None));
    }

    [Fact]
    public void A_cancelled_token_means_the_host_is_stopping()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.True(SyncRunner.IsShutdown(new OperationCanceledException(), cts.Token));
        Assert.True(SyncRunner.IsShutdown(new TaskCanceledException(), cts.Token));
    }

    /// <summary>
    /// An ordinary provider fault stays a failure even mid-shutdown: it is
    /// still true about the source, and losing it would hide a real outage
    /// behind an unlucky restart.
    /// </summary>
    [Fact]
    public void An_ordinary_fault_is_never_a_shutdown()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.False(SyncRunner.IsShutdown(new HttpRequestException("503"), cts.Token));
        Assert.False(SyncRunner.IsShutdown(new InvalidOperationException(), CancellationToken.None));
    }
}
