using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Services.Insights;
using Microsoft.EntityFrameworkCore;

namespace FSH.Modules.MarketIntelligence.Services.Calculations;

public sealed class PortfolioPerformanceCalculationHandler(
    MarketIntelligenceDbContext dbContext,
    PortfolioPerformanceSnapshotService snapshotService)
    : ICalculationTaskHandler
{
    public string TaskType => "PortfolioPerformance";

    public async Task ExecuteAsync(
        int companyId,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);

        var strategy =
            dbContext.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();

            await using var transaction =
                await dbContext.Database.BeginTransactionAsync(
                    cancellationToken);

            await CalculationCompanyLock.AcquireAsync(
                dbContext,
                companyId,
                "PortfolioValuation",
                cancellationToken);

            await snapshotService.RefreshCompanyAsync(
                companyId,
                cancellationToken: cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        });
    }
}