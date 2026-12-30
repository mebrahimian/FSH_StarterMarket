namespace FSH.Modules.MarketIntelligence.Services.Codal.Interfaces;

public interface ICodalCollectorService
{
    Task CollectSymbolBackfillAsync(string symbol, string fromDate, string toDate, CancellationToken cancellationToken = default);
    Task CollectInsightSymbolBackfillAsync(string symbol, string fromDate, string toDate, CancellationToken cancellationToken = default);
    Task CollectHistoricalRebuildAsync(string fromDate, string toDate, bool resumeFromCheckpoint = true, CancellationToken cancellationToken = default);
    Task<bool> ParsePendingDisclosuresAsync(CancellationToken cancellationToken = default);
    Task CollectIncrementalAsync(CancellationToken cancellationToken = default);
    Task CollectBackfillChunkAsync(int startPage, int endPage, CancellationToken cancellationToken = default);
    Task CollectCapitalIncreaseBackfillChunkAsync(int startPage, int endPage, CancellationToken cancellationToken = default);
    Task CollectDisclosuresOnlyAsync(string fromDate, string toDate,
        CancellationToken cancellationToken = default);
    Task BackfillMonthlyCapitalAsync(
        DateTime fromDate,
        DateTime toDate,
        CancellationToken cancellationToken = default);
    Task ReprocessDisclosuresAsync(
    long[] tracingNos,
    CancellationToken cancellationToken = default);

}