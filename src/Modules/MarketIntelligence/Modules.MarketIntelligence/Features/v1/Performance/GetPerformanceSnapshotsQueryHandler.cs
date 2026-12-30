using System.Globalization;
using FSH.Modules.MarketIntelligence.Contracts.Dtos;
using FSH.Modules.MarketIntelligence.Contracts.v1.Performance;
using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Services.Subscriptions;
using Mediator;
using Microsoft.EntityFrameworkCore;
using static FSH.Framework.BuildingBlocks.Shared.Globalization.PersianTextNormalizer;
using FSH.Modules.MarketIntelligence.Domain;

namespace FSH.Modules.MarketIntelligence.Features.v1.Performance;

public sealed class GetPerformanceSnapshotsQueryHandler(
    MarketIntelligenceDbContext dbContext,
    IMediator mediator,
    LatestDataAccessService latestDataAccessService)
    : IQueryHandler<
        GetPerformanceSnapshotsQuery,
        PerformanceSnapshotsResponse>
{
    public async ValueTask<PerformanceSnapshotsResponse> Handle(
        GetPerformanceSnapshotsQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        bool isFund = string.Equals(
            query.Mode,
            "fund",
            StringComparison.OrdinalIgnoreCase);

        bool isPortfolio = isFund || string.Equals(
            query.Mode,
            "portfolio",
            StringComparison.OrdinalIgnoreCase);

        bool isSales = string.Equals(
            query.Mode,
            "sales",
            StringComparison.OrdinalIgnoreCase);

        if (!isPortfolio && !isSales)
        {
            throw new ArgumentException(
                "Invalid performance mode.",
                nameof(query));
        }

        string? periodMonth =
            string.IsNullOrWhiteSpace(query.PeriodMonth)
                ? null
                : query.PeriodMonth.Trim();

        int page = Math.Max(1, query.PageNumber);

        int size = query.PageSize is < 1 or > 200
            ? 20
            : query.PageSize;

        var scope = await PerformanceAccess.GetScopeAsync(
            isPortfolio,
            isFund,
            dbContext,
            mediator,
            latestDataAccessService,
            cancellationToken);

        var companies = await dbContext.CompanyMaster
            .AsNoTracking()
            .Select(x => new
            {
                x.CompanyId,
                x.Symbol,
                x.CompanyName
            })
            .ToDictionaryAsync(
                x => x.CompanyId,
                cancellationToken);
        var industries = await dbContext
    .Set<CompanyIndustry>()
    .AsNoTracking()
    .Select(x => new
    {
        x.CompanyId,
        x.IndustryId,
        x.IndustryGroupId
    })
    .ToDictionaryAsync(
        x => x.CompanyId,
        cancellationToken);
        string? industryId =
    string.IsNullOrWhiteSpace(query.IndustryId)
        ? null
        : query.IndustryId.Trim();

        bool MatchesIndustry(int companyId)
        {
            if (industryId is null)
            {
                return true;
            }

            return industries.TryGetValue(
                       companyId,
                       out var industry)
                   &&
                   string.Equals(
                       industry.IndustryId?.Trim(),
                       industryId,
                       StringComparison.Ordinal);
        }
        string? industryGroupId =
            string.IsNullOrWhiteSpace(query.IndustryGroupId)
                ? null
                : query.IndustryGroupId.Trim();

        bool MatchesIndustryGroup(int companyId)
        {
            if (industryGroupId is null)
            {
                return true;
            }

            return industries.TryGetValue(
                       companyId,
                       out var industry)
                   &&
                   string.Equals(
                       industry.IndustryGroupId?.Trim(),
                       industryGroupId,
                       StringComparison.Ordinal);
        }
        string? search = string.IsNullOrWhiteSpace(query.Search)
            ? null
            : NormalizeForMatch(query.Search);

        bool MatchesSearch(int companyId)
        {
            if (search is null)
            {
                return true;
            }

            if (!companies.TryGetValue(companyId, out var company))
            {
                return false;
            }

            return
                (company.Symbol is string symbol &&
                 NormalizeForMatch(symbol).Contains(
                     search,
                     StringComparison.OrdinalIgnoreCase))
                ||
                (company.CompanyName is string companyName &&
                 NormalizeForMatch(companyName).Contains(
                     search,
                     StringComparison.OrdinalIgnoreCase));
        }

        List<SnapshotKey> keys;

        if (isPortfolio)
        {
            var fundCompanyIds =
                PerformanceAccess.FundCompanyIds(dbContext);

            keys = await dbContext.PortfolioPerformanceSnapshots
                .AsNoTracking()
                .Where(x =>
                    fundCompanyIds.Contains(x.CompanyId) == isFund)
                .Select(x => new SnapshotKey(
                    x.Id,
                    x.CompanyId,
                    x.PeriodEndDate))
                .ToListAsync(cancellationToken);
        }
        else
        {
            keys = await dbContext.SalesPerformanceSnapshots
                .AsNoTracking()
                .Select(x => new SnapshotKey(
                    x.Id,
                    x.CompanyId,
                    x.PeriodEndDate))
                .ToListAsync(cancellationToken);
        }

        var groups = keys
            .Where(x =>
                x.PeriodEndDate.Length >= 7 &&
                string.CompareOrdinal(
                    x.PeriodEndDate,
                    "1399/01/01") >= 0)
            .GroupBy(x => x.CompanyId)
            .Where(x => MatchesSearch(x.Key))
            .Where(x => MatchesIndustry(x.Key))
            .Where(x => MatchesIndustryGroup(x.Key))
            .Where(x =>
                periodMonth is null ||
                x.Any(snapshot =>
                    snapshot.PeriodEndDate.StartsWith(
                        periodMonth + "/",
                        StringComparison.Ordinal)))
            .ToList();

        Guid[] selectedIds = groups
            .Where(x =>
                !isPortfolio ||
                scope.CanAccessLatest(x.Key))
            .Select(x => SelectSnapshot(
                x,
                scope.CanAccessLatest(x.Key),
                periodMonth))
            .OfType<SnapshotKey>()
            .Select(x => x.Id)
            .ToArray();

        List<PerformanceSnapshotDto> snapshots = [];

        if (selectedIds.Length > 0)
        {
            if (isPortfolio)
            {
                var rows = await dbContext
                    .PortfolioPerformanceSnapshots
                    .AsNoTracking()
                    .Where(x => selectedIds.Contains(x.Id))
                    .ToListAsync(cancellationToken);

                snapshots = rows
                    .Select(PerformanceSnapshotMapper.Map)
                    .ToList();
            }
            else
            {
                var rows = await dbContext
                    .SalesPerformanceSnapshots
                    .AsNoTracking()
                    .Where(x => selectedIds.Contains(x.Id))
                    .ToListAsync(cancellationToken);

                snapshots = rows
                    .Select(PerformanceSnapshotMapper.Map)
                    .ToList();
            }
        }

        var snapshotByCompany = snapshots
            .ToDictionary(x => x.CompanyId);

        var items = groups
            .Select(group =>
            {
                int companyId = group.Key;

                bool hasLatestAccess =
                    scope.CanAccessLatest(companyId);

                bool isLocked =
                    isPortfolio && !hasLatestAccess;

                companies.TryGetValue(
                    companyId,
                    out var company);

                snapshotByCompany.TryGetValue(
                    companyId,
                    out var snapshot);

                industries.TryGetValue(
                    companyId,
                    out var industry);

                return new PerformanceCompanyItemDto
                {
                    CompanyId = companyId,
                    Symbol = company?.Symbol,
                    CompanyName = company?.CompanyName,

                    IndustryId = industry?.IndustryId?.Trim(),
                    IndustryGroupId = industry?.IndustryGroupId?.Trim(),

                    IsLocked = isLocked,
                    HasLatestAccess = hasLatestAccess,
                    Snapshot = isLocked ? null : snapshot
                };
            })
            .ToList();

        if (periodMonth is not null)
        {
            items = items
                .Where(x =>
                    x.IsLocked ||
                    x.Snapshot is not null)
                .ToList();
        }

        PerformanceAggregateDto? aggregate = periodMonth is null
            ? null
            : await BuildAggregateAsync(
                isPortfolio,
                periodMonth,
                items,
                keys,
                cancellationToken);

        bool ascending = string.Equals(
            query.SortDir,
            "asc",
            StringComparison.OrdinalIgnoreCase);

        string sortBy = query.SortBy?
            .Trim()
            .ToUpperInvariant() ?? "MONTHLYYOY";

        IOrderedEnumerable<PerformanceCompanyItemDto> ordered =
            sortBy switch
            {
                "SYMBOL" => ascending
                    ? items.OrderBy(x => x.Symbol)
                    : items.OrderByDescending(x => x.Symbol),

                "COMPANYNAME" => ascending
                    ? items.OrderBy(x => x.CompanyName)
                    : items.OrderByDescending(x => x.CompanyName),

                "CURRENTVALUE" => SortMetric(
                    items,
                    x => x.Snapshot?.CurrentValue,
                    ascending),

                "THREEMONTH" => SortMetric(
                    items,
                    x => x.Snapshot?.ThreeMonthGrowthPercent,
                    ascending),

                "SIXMONTH" => SortMetric(
                    items,
                    x => x.Snapshot?.SixMonthGrowthPercent,
                    ascending),

                "YTD" => SortMetric(
                    items,
                    x => x.Snapshot?.YearToDateGrowthPercent,
                    ascending),

                _ => SortMetric(
                    items,
                    x => x.Snapshot?.MonthlyYoYGrowthPercent,
                    ascending)
            };

        int totalPages = (int)Math.Ceiling(
            items.Count / (double)size);

        return new PerformanceSnapshotsResponse
        {
            Aggregate = aggregate,
            Items = page > totalPages
                ? []
                : ordered
                    .ThenBy(x => x.CompanyId)
                    .Skip((page - 1) * size)
                    .Take(size)
                    .ToList(),

            TotalCount = items.Count,
            TotalPages = totalPages,
            PageNumber = page,
            PageSize = size
        };
    }

    private async Task<PerformanceAggregateDto> BuildAggregateAsync(
        bool isPortfolio,
        string periodMonth,
        List<PerformanceCompanyItemDto> items,
        IReadOnlyList<SnapshotKey> keys,
        CancellationToken cancellationToken)
    {
        var snapshots = items
            .Where(x => !x.IsLocked && x.Snapshot is not null)
            .Select(x => x.Snapshot!)
            .ToList();

        var currentValues = snapshots
            .Where(x => x.CurrentValue.HasValue)
            .Select(x => x.CurrentValue!.Value)
            .ToList();

        var monthlyYoY = CalculateAggregateMetric(
            snapshots.Select(x => (
                x.CurrentValue,
                x.PreviousYearValue)));

        PerformanceAggregateMetricDto threeMonth;
        PerformanceAggregateMetricDto sixMonth;

        if (!isPortfolio)
        {
            // Sales: compare cumulative amounts
            // against equivalent prior-year periods.

            threeMonth = CalculateAggregateMetric(
                snapshots.Select(x => (
                    x.RollingThreeMonthAmount,
                    x.PreviousYearRollingThreeMonthAmount)));

            sixMonth = CalculateAggregateMetric(
                snapshots.Select(x => (
                    x.RollingSixMonthAmount,
                    x.PreviousYearRollingSixMonthAmount)));
        }
        else
        {
            // Portfolio: compare point-in-time values.
            // Never sum portfolio values across months.

            string threeMonthPeriod =
                GetEarlierMonth(periodMonth, 3);

            string sixMonthPeriod =
                GetEarlierMonth(periodMonth, 6);

            var companyIds = snapshots
                .Select(x => x.CompanyId)
                .ToHashSet();

            Guid[] earlierIds = keys
                .Where(x =>
                    companyIds.Contains(x.CompanyId) &&
                    (x.PeriodEndDate.StartsWith(
                        threeMonthPeriod + "/",
                        StringComparison.Ordinal) ||
                     x.PeriodEndDate.StartsWith(
                        sixMonthPeriod + "/",
                        StringComparison.Ordinal)))
                .GroupBy(x => (
                    x.CompanyId,
                    Month: x.PeriodEndDate[..7]))
                .Select(group => group
                    .OrderByDescending(
                        x => x.PeriodEndDate,
                        StringComparer.Ordinal)
                    .ThenBy(x => x.Id)
                    .First()
                    .Id)
                .ToArray();

            var earlierRows = await dbContext
                .PortfolioPerformanceSnapshots
                .AsNoTracking()
                .Where(x => earlierIds.Contains(x.Id))
                .Select(x => new
                {
                    x.CompanyId,
                    x.PeriodEndDate,
                    x.CurrentPortfolioValue
                })
                .ToListAsync(cancellationToken);

            var earlierValues = earlierRows
                .ToDictionary(
                    x => (
                        x.CompanyId,
                        Month: x.PeriodEndDate[..7]),
                    x => x.CurrentPortfolioValue);

            threeMonth = CalculateAggregateMetric(
                snapshots.Select(x => (
                    x.CurrentValue,
                    earlierValues.GetValueOrDefault((
                        x.CompanyId,
                        threeMonthPeriod)))));

            sixMonth = CalculateAggregateMetric(
                snapshots.Select(x => (
                    x.CurrentValue,
                    earlierValues.GetValueOrDefault((
                        x.CompanyId,
                        sixMonthPeriod)))));
        }

        return new PerformanceAggregateDto
        {
            PeriodMonth = periodMonth,

            ResultCompanyCount = items.Count,

            ValueCompanyCount = currentValues.Count,

            CurrentValue = currentValues.Count > 0
                ? currentValues.Sum()
                : null,

            MonthlyYoY = monthlyYoY,

            ThreeMonth = threeMonth,

            SixMonth = sixMonth
        };
    }

    private static PerformanceAggregateMetricDto
        CalculateAggregateMetric(
            IEnumerable<(
                decimal? Current,
                decimal? Previous)> values)
    {
        var comparable = values
            .Where(x =>
                x.Current.HasValue &&
                x.Previous.HasValue)
            .ToList();

        if (comparable.Count == 0)
        {
            return new PerformanceAggregateMetricDto(
                null,
                null,
                null,
                0);
        }

        decimal current = comparable.Sum(
            x => x.Current.GetValueOrDefault());

        decimal previous = comparable.Sum(
            x => x.Previous.GetValueOrDefault());

        decimal? growth = previous > 0
            ? Math.Round(
                (current - previous) / previous * 100m,
                2)
            : null;

        return new PerformanceAggregateMetricDto(
            current,
            previous,
            growth,
            comparable.Count);
    }

    private static string GetEarlierMonth(
        string periodMonth,
        int months)
    {
        int year = int.Parse(
            periodMonth.AsSpan(0, 4),
            CultureInfo.InvariantCulture);

        int month = int.Parse(
            periodMonth.AsSpan(5, 2),
            CultureInfo.InvariantCulture);

        int index = year * 12 + month - 1 - months;

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{index / 12:0000}/{index % 12 + 1:00}");
    }

    private static SnapshotKey? SelectSnapshot(
        IEnumerable<SnapshotKey> snapshots,
        bool hasLatestAccess,
        string? periodMonth)
    {
        var ordered = snapshots
            .OrderByDescending(
                x => x.PeriodEndDate,
                StringComparer.Ordinal)
            .ToList();

        if (ordered.Count == 0)
        {
            return null;
        }

        IEnumerable<SnapshotKey> eligible = ordered;

        if (!hasLatestAccess)
        {
            string latestMonth =
                ordered[0].PeriodEndDate[..7];

            eligible = eligible.Where(x =>
                !x.PeriodEndDate.StartsWith(
                    latestMonth,
                    StringComparison.Ordinal));
        }

        return periodMonth is null
            ? eligible.FirstOrDefault()
            : eligible.FirstOrDefault(x =>
                x.PeriodEndDate.StartsWith(
                    periodMonth + "/",
                    StringComparison.Ordinal));
    }

    private static IOrderedEnumerable<PerformanceCompanyItemDto>
        SortMetric(
            IEnumerable<PerformanceCompanyItemDto> items,
            Func<PerformanceCompanyItemDto, decimal?> selector,
            bool ascending)
    {
        var ordered = items.OrderBy(x => selector(x) == null);

        return ascending
            ? ordered.ThenBy(selector)
            : ordered.ThenByDescending(selector);
    }

    private sealed record SnapshotKey(
        Guid Id,
        int CompanyId,
        string PeriodEndDate);
}