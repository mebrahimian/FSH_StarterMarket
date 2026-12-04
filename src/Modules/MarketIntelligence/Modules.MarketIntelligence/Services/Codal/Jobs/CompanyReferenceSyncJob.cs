using FSH.Modules.MarketIntelligence.Services.Jobs;
using Hangfire;

namespace FSH.Modules.MarketIntelligence.Services.Codal.Jobs;

public sealed class CompanyReferenceSyncJob(
    CodalCompanyReferenceSyncService syncService,
    BackgroundJobStatusService jobStatusService)
{
    [AutomaticRetry(Attempts = 0)]
    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public async Task RunAsync(
        CancellationToken cancellationToken)
    {
        await jobStatusService.ExecuteAsync(
            "company-reference-sync",
            "Company Reference Sync",
            async () =>
            {
                await syncService
                    .SyncAsync(cancellationToken)
                    .ConfigureAwait(false);
            },
            cancellationToken)
            .ConfigureAwait(false);
    }
}