using FSH.Framework.Jobs.Services;
using FSH.Modules.MarketIntelligence.Services.Jobs;
using Hangfire;
using Microsoft.Extensions.Logging;

namespace FSH.Modules.MarketIntelligence.Services.Tsetmc.Jobs;

public sealed class TsetmcBackgroundJob(
    PriceHistoryCollectorService priceHistoryCollector,
    TsetmcShareChangeCollectorService shareChangeCollector,
    BackgroundJobStatusService jobStatusService,
    IJobService jobService,
    ILogger<TsetmcBackgroundJob> logger)
{
    public async Task RunIncrementalAsync(
        CancellationToken cancellationToken)
    {
        await jobStatusService.ExecuteAsync(
            "tsetmc-daily-price",
            "TSETMC Daily Price",
            async () =>
            {
                await priceHistoryCollector
                    .RunIncrementalAsync(cancellationToken)
                    .ConfigureAwait(false);
            },
            cancellationToken)
            .ConfigureAwait(false);
    }

    [AutomaticRetry(Attempts = 0)]
    public async Task RunPriceIncrementalWithShareChangesAsync(
        CancellationToken cancellationToken)
    {
        await jobStatusService.ExecuteAsync(
            "tsetmc-daily-price-share-changes",
            "TSETMC Daily Price + Share Changes",
            async () =>
            {
                await priceHistoryCollector
                    .RunIncrementalAsync(cancellationToken)
                    .ConfigureAwait(false);

                try
                {
                    await shareChangeCollector
                        .CollectAsync(cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (InvalidOperationException ex)
                    when (ex.Message.StartsWith(
                        "TSETMC share changes incomplete.",
                        StringComparison.Ordinal))
                {
                    logger.LogWarning(
                        ex,
                        "DailyPrice and valuations completed, but ShareChanges was partially unsuccessful: {Details}",
                        ex.Message);
                }
            },
            cancellationToken)
            .ConfigureAwait(false);
    }

    [AutomaticRetry(Attempts = 0)]
    public async Task RunShareChangesAsync(
        CancellationToken cancellationToken)
    {
        await jobStatusService.ExecuteAsync(
            "tsetmc-share-changes",
            "TSETMC Share Changes",
            async () =>
            {
                await shareChangeCollector
                    .CollectAsync(cancellationToken)
                    .ConfigureAwait(false);
            },
            cancellationToken)
            .ConfigureAwait(false);
    }

    // Nightly reconciliation dispatcher

    [AutomaticRetry(Attempts = 0)]
    public async Task RunNightlyReconciliationAsync(
        CancellationToken cancellationToken)
    {
        await jobStatusService.ExecuteAsync(
            "tsetmc-nightly-reconciliation",
            "TSETMC Nightly Reconciliation Dispatch",
            async () =>
            {
                int[] instrumentIds =
                    await priceHistoryCollector
                        .GetDailyReconciliationInstrumentIdsAsync(
                            cancellationToken)
                        .ConfigureAwait(false);

                if (instrumentIds.Length == 0)
                {
                    logger.LogInformation(
                        "TSETMC nightly reconciliation skipped. No instruments.");

                    return;
                }

                const int workerCount = 5;

                int batchSize =
                    (instrumentIds.Length + workerCount - 1) /
                    workerCount;

                int batchNumber = 0;

                foreach (int[] batch in instrumentIds.Chunk(batchSize))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    batchNumber++;

                    int currentBatchNumber = batchNumber;

                    string jobId =
                        jobService.Enqueue<TsetmcBackgroundJob>(
                            job => job.RunNightlyReconciliationBatchAsync(
                                currentBatchNumber,
                                batch,
                                CancellationToken.None));

                    if (logger.IsEnabled(LogLevel.Information))
                    {
                        logger.LogInformation(
                            "TSETMC reconciliation batch queued. Batch={Batch}, Total={Total}, JobId={JobId}",
                            currentBatchNumber,
                            batch.Length,
                            jobId);
                    }
                }
            },
            cancellationToken)
            .ConfigureAwait(false);
    }

    // Nightly reconciliation batch processor

    [AutomaticRetry(Attempts = 0)]
    public async Task RunNightlyReconciliationBatchAsync(
        int batchNumber,
        int[] instrumentIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(instrumentIds);

        await jobStatusService.ExecuteAsync(
            $"tsetmc-nightly-reconciliation-batch-{batchNumber}",
            $"TSETMC Nightly Reconciliation Batch {batchNumber}",
            async () =>
            {
                await priceHistoryCollector
                    .ReconcileHistoryBatchAsync(
                        batchNumber,
                        instrumentIds,
                        cancellationToken)
                    .ConfigureAwait(false);
            },
            cancellationToken)
            .ConfigureAwait(false);
    }
}