using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain;
using Microsoft.EntityFrameworkCore;

namespace FSH.Modules.MarketIntelligence.Services.Codal.Portfolio;

public sealed class PortfolioHoldingAssetIdentityResolver(
    MarketIntelligenceDbContext dbContext)
{
    public async Task<PortfolioHoldingAssetIdentity> ResolveAsync(
        PortfolioHoldingAsset asset,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (asset.ListedCompanyId is int listedCompanyId)
        {
            bool isListed = await dbContext.CompanyMaster
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.CompanyId == listedCompanyId &&
                        x.IsListed,
                    cancellationToken)
                .ConfigureAwait(false);

            if (isListed)
            {
                return new PortfolioHoldingAssetIdentity(
                    listedCompanyId,
                    true);
            }
        }

        if (asset.UnlistedCompanyId is int unlistedCompanyId)
        {
            bool isUnlisted = await dbContext.CompanyMaster
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.CompanyId == unlistedCompanyId &&
                        !x.IsListed,
                    cancellationToken)
                .ConfigureAwait(false);

            if (isUnlisted)
            {
                return new PortfolioHoldingAssetIdentity(
                    unlistedCompanyId,
                    false);
            }
        }

        throw new InvalidOperationException(
            $"HoldingAsset {asset.Id} has no valid company identity.");
    }
}

public sealed record PortfolioHoldingAssetIdentity(
    int CompanyId,
    bool IsListed);