using FSH.Framework.Shared.Persistence;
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
        PagedResponse<PerformanceCompanyItemDto>>
{
    public async ValueTask<PagedResponse<PerformanceCompanyItemDto>> Handle(
        GetPerformanceSnapshotsQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        bool isPortfolio = string.Equals(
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

        int page = Math.Max(1, query.PageNumber);

        int size = query.PageSize is < 1 or > 200
            ? 20
            : query.PageSize;

        var scope = await PerformanceAccess.GetScopeAsync(
            isPortfolio,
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
            keys = await dbContext.PortfolioPerformanceSnapshots
                .AsNoTracking()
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
            .ToList();

        Guid[] selectedIds = groups
            .Where(x =>
                !isPortfolio ||
                scope.CanAccessLatest(x.Key))
            .Select(x => SelectSnapshot(
                x,
                scope.CanAccessLatest(x.Key)))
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

        return new PagedResponse<PerformanceCompanyItemDto>
        {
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

    private static SnapshotKey? SelectSnapshot(
        IEnumerable<SnapshotKey> snapshots,
        bool hasLatestAccess)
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

        if (hasLatestAccess)
        {
            return ordered[0];
        }

        string latestMonth =
            ordered[0].PeriodEndDate[..7];

        return ordered.FirstOrDefault(x =>
            !x.PeriodEndDate.StartsWith(
                latestMonth,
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