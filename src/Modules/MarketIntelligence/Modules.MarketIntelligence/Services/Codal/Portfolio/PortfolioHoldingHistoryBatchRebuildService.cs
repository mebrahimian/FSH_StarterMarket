using FSH.Modules.MarketIntelligence.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FSH.Modules.MarketIntelligence.Services.Codal.Portfolio;

public sealed class PortfolioHoldingHistoryBatchRebuildService(
    IServiceScopeFactory scopeFactory,
    ILogger<PortfolioHoldingHistoryBatchRebuildService> logger)
{
    public async Task RunAsync(
        CancellationToken cancellationToken = default)
    {
        int[] companyIds;

        await using (AsyncServiceScope scope =
            scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<MarketIntelligenceDbContext>();

            companyIds = await db.Database.SqlQueryRaw<int>(
                """
                SELECT DISTINCT
                    p.ParentCompanyId AS [Value]
                FROM marketintelligence.InvestmentPortfolioPositions p
                INNER JOIN marketintelligence.CompanyProfileView v
                    ON v.CompanyId = p.ParentCompanyId
                WHERE p.SourceType = 1
                  AND p.PeriodEndDate >= '1399/01/01'
                  AND v.MonthlyReportingType = 2
                ORDER BY [Value]
                """)
                .ToArrayAsync(cancellationToken);
        }

        await RunForCompaniesAsync(
            companyIds,
            cancellationToken);
    }

    public async Task RunForCompaniesAsync(
        int[] companyIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(companyIds);

        if (companyIds.Any(x => x <= 0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(companyIds));
        }

        companyIds = companyIds
            .Distinct()
            .OrderBy(x => x)
            .ToArray();

        int succeeded = 0;
        int failed = 0;
        int processedMonths = 0;

        foreach (int companyId in companyIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using AsyncServiceScope scope =
                scopeFactory.CreateAsyncScope();

            var rebuildService = scope.ServiceProvider
                .GetRequiredService<PortfolioHoldingHistoryRebuildService>();

            try
            {
                int months = await rebuildService.RebuildAsync(
                    companyId,
                    cancellationToken);

                processedMonths += months;
                succeeded++;

                if (logger.IsEnabled(LogLevel.Information))
                    logger.LogInformation(
                        "Holding history rebuilt. CompanyId={CompanyId}, Months={Months}",
                        companyId,
                        months);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

#pragma warning disable CA1031
            catch (Exception ex)
            {
                failed++;

                logger.LogError(
                    ex,
                    "Holding history rebuild failed. CompanyId={CompanyId}",
                    companyId);
            }
#pragma warning restore CA1031
        }

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation(
                "Holding history batch completed. Total={Total}, Succeeded={Succeeded}, Failed={Failed}, ProcessedMonths={ProcessedMonths}",
                companyIds.Length,
                succeeded,
                failed,
                processedMonths);
    }
}