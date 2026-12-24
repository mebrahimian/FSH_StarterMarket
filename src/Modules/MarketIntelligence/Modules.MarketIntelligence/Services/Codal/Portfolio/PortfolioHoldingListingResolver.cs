using FSH.Modules.MarketIntelligence.Data;
using Microsoft.EntityFrameworkCore;

namespace FSH.Modules.MarketIntelligence.Services.Portfolio;

public static class PortfolioHoldingListingResolver
{
    private const string RightsSuffix = "(حقتقدم)";
    private const string RightsPrefix = "ح.";

    public static async Task<HashSet<int>> GetListedHoldingAssetIdsAsync(
        MarketIntelligenceDbContext dbContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        // 1. Read CompanyProfileView only once.
        var profileCompanyIds = (
            await dbContext.Database
            .SqlQueryRaw<int>(
            """
            SELECT DISTINCT CompanyId AS [Value]
            FROM marketintelligence.CompanyProfileView
            """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false))
            .ToHashSet();

        // 2. Read company master data.
        var companies = await dbContext.CompanyMaster
            .AsNoTracking()
            .Where(x => x.IsListed)
            .Select(x => new
            {
                x.CompanyId,
                x.FSortSymbol,
                x.FSortName
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var companiesById = companies
            .ToDictionary(x => x.CompanyId);

        var profileCompanies = companies
            .Where(x => profileCompanyIds.Contains(x.CompanyId))
            .ToArray();

        var companiesBySymbol = profileCompanies
            .Where(x => !string.IsNullOrEmpty(x.FSortSymbol))
            .ToLookup(
                x => x.FSortSymbol!,
                StringComparer.Ordinal);

        var companiesByName = profileCompanies
            .Where(x => !string.IsNullOrEmpty(x.FSortName))
            .ToLookup(
                x => x.FSortName,
                StringComparer.Ordinal);

        // 3. Read holding assets.
        var assets = await dbContext.PortfolioHoldingAssets
            .AsNoTracking()
            .Select(x => new
            {
                x.Id,
                x.ListedCompanyId,
                x.UnlistedCompanyId,
                x.FSortName
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var result = new HashSet<int>();

        foreach (var asset in assets)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // 4. Direct match.
            if ((asset.ListedCompanyId.HasValue &&
                 profileCompanyIds.Contains(
                     asset.ListedCompanyId.Value)) ||
                (asset.UnlistedCompanyId.HasValue &&
                 profileCompanyIds.Contains(
                     asset.UnlistedCompanyId.Value)))
            {
                result.Add(asset.Id);
                continue;
            }

            // 5. Detect rights by normalized name.

            if (string.IsNullOrEmpty(asset.FSortName))
            {
                continue;
            }

            bool hasRightsSuffix = asset.FSortName.EndsWith(
                RightsSuffix,
                StringComparison.Ordinal);

            bool hasRightsPrefix = asset.FSortName.StartsWith(
                RightsPrefix,
                StringComparison.Ordinal);

            if (!hasRightsSuffix && !hasRightsPrefix)
            {
                continue;
            }

            // 6. Match rights by parent symbol.
            if (asset.ListedCompanyId.HasValue &&
                companiesById.TryGetValue(
                    asset.ListedCompanyId.Value,
                    out var rightsCompany))
            {
                var rightsSymbol = rightsCompany.FSortSymbol;

                if (rightsSymbol is { Length: > 1 } &&
                    rightsSymbol.EndsWith('ح'))
                {
                    string parentSymbol = rightsSymbol[..^1];

                    int matchCount =
                        companiesBySymbol[parentSymbol].Count();

                    if (matchCount == 1)
                    {
                        result.Add(asset.Id);
                        continue;
                    }

                    if (matchCount > 1)
                    {
                        continue;
                    }
                }
            }

            // 7. Fallback: match rights by parent name.
            string parentName = asset.FSortName;

            if (hasRightsSuffix)
            {
                parentName = parentName[..^RightsSuffix.Length];
            }

            if (hasRightsPrefix)
            {
                parentName = parentName[RightsPrefix.Length..];
            }

            if (companiesByName[parentName].Count() == 1)
            {
                result.Add(asset.Id);
            }
        }

        return result;
    }
}