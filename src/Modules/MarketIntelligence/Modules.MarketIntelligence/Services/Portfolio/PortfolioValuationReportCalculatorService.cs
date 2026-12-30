using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using FSH.Modules.MarketIntelligence.Services.MarketData;
using Microsoft.EntityFrameworkCore;

namespace FSH.Modules.MarketIntelligence.Services.Portfolio;

public sealed class PortfolioValuationReportCalculatorService(
    MarketIntelligenceDbContext dbContext,
    DailyPriceMarketPriceProvider priceProvider)
{
    public async Task<PortfolioValuationAggregate> CalculateAsync(
    int companyId,
    string periodEndDate,
    Guid disclosureId,
    DateOnly valuationAsOfDate,
    bool useCurrentCapital,
    CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(periodEndDate);

        if (disclosureId == Guid.Empty)
        {
            throw new ArgumentException(
                "DisclosureId is required.",
                nameof(disclosureId));
        }

        // Monthly company and fund portfolio positions.
        var positions = await dbContext.InvestmentPortfolioPositions
            .AsNoTracking()
            .Where(p =>
                p.ParentCompanyId == companyId &&
                p.PeriodEndDate == periodEndDate &&
                p.DisclosureId == disclosureId &&
                (
                    p.SourceType == PortfolioSourceType.MonthlyActivity ||
                    p.SourceType == PortfolioSourceType.FundPortfolio
                ))
            .ToListAsync(cancellationToken);

        if (positions.Count == 0)
        {
            throw new InvalidOperationException(
                $"No monthly portfolio positions found for {companyId}, {periodEndDate}.");
        }

        // Registered capital.
        decimal? registeredCapital;
        long? currentShareOrUnitCount = null;

        bool useCurrentShareOrUnitCount =
            useCurrentCapital &&
            valuationAsOfDate == DateOnly.FromDateTime(DateTime.Today);

        if (useCurrentShareOrUnitCount)
        {
            bool useIssuedUnitsForValuation = positions.Any(p =>
                p.SourceType == PortfolioSourceType.FundPortfolio);

            currentShareOrUnitCount = await dbContext.Database
                .SqlQuery<long?>($"""
                    SELECT CASE
                        WHEN {useIssuedUnitsForValuation} = 1
                            THEN EtfIssuedUnits
                        ELSE TotalShares
                    END AS [Value]
                    FROM marketintelligence.CompanyProfileView
                    WHERE CompanyId = {companyId}
                    """)
                .FirstOrDefaultAsync(cancellationToken);

            // Current capital for both companies and funds.
            registeredCapital = await dbContext.Database
                .SqlQuery<decimal?>($"""
            SELECT RegisteredCapitalMillionRial AS [Value]
            FROM marketintelligence.CompanyProfileView
            WHERE CompanyId = {companyId}
            """)
                .FirstOrDefaultAsync(cancellationToken);
        }
        else if (positions.Any(p =>
            p.SourceType == PortfolioSourceType.FundPortfolio))
        {
            // Historical fund capital.
            DateTime cutoff = valuationAsOfDate
                .AddDays(1)
                .ToDateTime(TimeOnly.MinValue);

            registeredCapital = await dbContext.Database
                .SqlQuery<decimal?>($"""
            SELECT TOP (1) m.RegisteredCapital AS [Value]
            FROM marketintelligence.InvestmentPortfolioReportMetadata m
            INNER JOIN marketintelligence.Disclosures d
                ON d.Id = m.DisclosureId
            WHERE d.CompanyId = {companyId}
                AND m.SourceType = 2
                AND m.SheetCode = 0
                AND m.MetaTableId = 0
                AND m.MetaTableCode = 0
                AND m.RegisteredCapital > 0
                AND m.PeriodEndToDate IS NOT NULL
                AND d.PublishDateTime < {cutoff}
            ORDER BY
                m.PeriodEndToDate DESC,
                d.PublishDateTime DESC,
                m.TracingNo DESC
            """)
                .FirstOrDefaultAsync(cancellationToken);
        }
        else
        {
            // Historical investment company capital.
            registeredCapital =
                await dbContext.InvestmentPortfolioReportMetadata
                    .AsNoTracking()
                    .Where(m =>
                        m.DisclosureId == disclosureId &&
                        m.SourceType == PortfolioSourceType.MonthlyActivity &&
                        m.RegisteredCapital.HasValue)
                    .Select(m => m.RegisteredCapital)
                    .FirstOrDefaultAsync(cancellationToken);
        }
        // Listed holdings plus the parent investment company.
        int[] companyIds = positions
            .Where(p =>
                p.IsListed &&
                p.ChildCompanyId.HasValue)
            .Select(p => p.ChildCompanyId!.Value)
            .Append(companyId)
            .Distinct()
            .ToArray();

        // Historical prices: never later than valuationAsOfDate.
        var prices = await priceProvider.GetPricesAsOfAsync(
            companyIds,
            valuationAsOfDate,
            cancellationToken);

        return PortfolioValuationAggregator.Calculate(
            companyId,
            positions,
            registeredCapital,
            prices,
            useCurrentShareOrUnitCount,
            currentShareOrUnitCount);
    }
}