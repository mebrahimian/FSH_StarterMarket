using static FSH.Framework.BuildingBlocks.Shared.Globalization.PersianTextNormalizer;
using FSH.Framework.Shared.Utilities;
using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Net;

namespace FSH.Modules.MarketIntelligence.Services.Codal.Portfolio;

public sealed class PortfolioChildCompanyResolver(
    MarketIntelligenceDbContext dbContext,
    PortfolioHoldingAssetIdentityResolver holdingAssetIdentityResolver) : IPortfolioChildCompanyResolver
{
    private Dictionary<string, List<CodalCompanyImport>>? _codalByName;
    private static readonly HashSet<string> ExcludedPortfolioNames =
        new(StringComparer.Ordinal)
        {
            "سایرسهامپذیرفتهشدهدربورسوفرابورس",
            "سایرشرکتهایخارجازبورس",
            "سایرشرکتهایپذیرفتهشدهدربورس",
            "مشارکتهایمدنیخارجازبورس",
            "مشارکتهایمدنی)خارجازبورس(",
            "مشارکتهایمدنی)پذیرفتهشدهدربورس(",
            "اوراقمشارکتپذیرفتهشدهدربورس",
            "اوراقمشارکت(پذیرفتهشدهدربورس)",
            "اوراقمشارکت)پذیرفتهشدهدربورس(",
            "(حقتقدم)",
            "بازارخارجازبورس(otc)",
            "(otc)بازارخارجازبورس",
            "دراوراقبهاداربادرآمدثابتکاریزما",
            "سایرسهامدرجشدهدربازارهایپایهفرابورس"
        };

    private static string CleanPortfolioName(string? rawCompanyName)
    {
        if (string.IsNullOrWhiteSpace(rawCompanyName))
        {
            return string.Empty;
        }

        string decoded = WebUtility.HtmlDecode(rawCompanyName);

        return new string(
            decoded
                .Where(c => char.GetUnicodeCategory(c) !=
                    UnicodeCategory.Format)
                .ToArray())
            .Trim();
    }

    private static bool IsExcludedNormalizedName(string fSortName)
    {
        return string.IsNullOrWhiteSpace(fSortName) ||
            fSortName.Count(char.IsLetter) < 2 ||
            fSortName is "حقتقدم" or ")حقتقدم(" or "(تقدم)" ||
            ExcludedPortfolioNames.Contains(fSortName);
    }

    public static bool IsExcludedPortfolioName(string? rawCompanyName)
    {
        string fSortName = NormalizeForMatch(
            CleanPortfolioName(rawCompanyName));

        return IsExcludedNormalizedName(fSortName);
    }
    private async Task<int?> EnsureRightsMasterInfoAsync(
    int parentCompanyId,
    string rightsFSortSymbol,
    CancellationToken cancellationToken)
    {
        int[] existingIds =
            await dbContext.CompanyMaster
                .Where(x =>
                    x.IsListed &&
                    x.FSortSymbol == rightsFSortSymbol)
                .Select(x => x.CompanyId)
                .Distinct()
                .Take(2)
                .ToArrayAsync(cancellationToken)
                .ConfigureAwait(false);

        if (existingIds.Length == 1)
        {
            return existingIds[0];
        }

        if (existingIds.Length > 1)
        {
            return null;
        }

        DbConnection connection =
            dbContext.Database.GetDbConnection();

        bool shouldClose =
            connection.State != ConnectionState.Open;

        if (shouldClose)
        {
            await connection
                .OpenAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        try
        {
            await using DbCommand command =
                connection.CreateCommand();

            command.CommandText =
    """
    INSERT INTO marketintelligence.MasterInfo
    (
        Symbol,
        CompanyName,
        NormalizedName,
        NormalizedSymbol
    )
    OUTPUT INSERTED.CompanyId
    SELECT
        parent.Symbol + N'ح',
        parent.CompanyName + N' (حق تقدم)',
        dbo.NormalizeForMatch(
            parent.CompanyName + N' (حق تقدم)'),
        dbo.NormalizeForMatch(
            parent.Symbol + N'ح')
    FROM marketintelligence.MasterInfo AS parent
    WHERE parent.CompanyId = @ParentCompanyId;
    """;

            DbParameter parentParameter =
                command.CreateParameter();

            parentParameter.ParameterName =
                "@ParentCompanyId";

            parentParameter.Value =
                parentCompanyId;

            command.Parameters.Add(parentParameter);

            object? result =
                await command
                    .ExecuteScalarAsync(cancellationToken)
                    .ConfigureAwait(false);

            return result is int companyId
                ? companyId
                : null;
        }
        finally
        {
            if (shouldClose)
            {
                await connection
                    .CloseAsync()
                    .ConfigureAwait(false);
            }
        }
    }
    public async Task<PortfolioChildCompanyResolution> ResolveAsync(
    string rawCompanyName,
    bool reportedIsListed,
    CancellationToken cancellationToken)
    {
        string fSortName = NormalizeForMatch(rawCompanyName);

        if (IsExcludedPortfolioName(rawCompanyName))
        {
            return new PortfolioChildCompanyResolution(
                CompanyId: null,
                HoldingAssetId: null,
                IsListed: reportedIsListed,
                IsExcluded: true,
                FSortName: fSortName);
        }

        var aliases = await dbContext.PortfolioCompanyAliases
            .Where(x =>
                x.IsActive &&
                x.FSortName == fSortName)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        int[] companyIds = aliases
            .Select(x => x.CompanyId)
            .Distinct()
            .ToArray();
        var masterMatches = await dbContext.CompanyMaster
                .Where(x => x.FSortName == fSortName)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        // Resolve explicit stock symbols in trailing parentheses.
        if (reportedIsListed &&
            masterMatches.Count == 0 &&
            aliases.Count == 0 &&
            fSortName.EndsWith(')'))
        {
            int openIndex = fSortName.LastIndexOf('(');

            if (openIndex >= 0 &&
                openIndex < fSortName.Length - 2)
            {
                string embeddedSymbol = NormalizeForMatch(
                    fSortName[(openIndex + 1)..^1]);

                var symbolMatches = await dbContext.CompanyMaster
                    .Where(x =>
                        x.IsListed &&
                        x.FSortSymbol == embeddedSymbol)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);

                if (symbolMatches
                    .Select(x => x.CompanyId)
                    .Distinct()
                    .Count() == 1)
                {
                    masterMatches = symbolMatches;
                }
            }
        }
        var masterCompanyIds = masterMatches
            .Select(x => x.CompanyId)
            .Distinct()
            .ToArray();

        if (masterCompanyIds.Length == 1 &&
            !masterMatches[0].IsListed &&
            companyIds.Length == 1 &&
            aliases.All(x =>
                 x.IsListed &&
                 x.HoldingAssetId.HasValue))
        {
            int[] aliasAssetIds = aliases
                .Select(x => x.HoldingAssetId!.Value)
                .Distinct()
                .ToArray();

            if (aliasAssetIds.Length == 1)
            {
                var aliasAsset = await dbContext.PortfolioHoldingAssets
                    .FirstOrDefaultAsync(
                        x =>
                            x.Id == aliasAssetIds[0] &&
                            x.ListedCompanyId == companyIds[0],
                        cancellationToken)
                    .ConfigureAwait(false);

                if (aliasAsset is not null)
                {
                    var aliasIdentity =
                        await holdingAssetIdentityResolver
                            .ResolveAsync(
                                aliasAsset,
                                cancellationToken)
                            .ConfigureAwait(false);

                    if (aliasIdentity.IsListed &&
                        aliasIdentity.CompanyId == companyIds[0])
                    {
                        return new PortfolioChildCompanyResolution(
                            CompanyId: aliasIdentity.CompanyId,
                            HoldingAssetId: aliasAsset.Id,
                            IsListed: aliasIdentity.IsListed,
                            IsExcluded: false,
                            FSortName: fSortName);
                    }
                }
            }
        }
        if (masterCompanyIds.Length == 1)
        {
            var master = masterMatches[0];

            PortfolioHoldingAsset asset =
                await ResolveHoldingAssetAsync(
                    master.CompanyId,
                    master.IsListed,
                    master.CompanyName,
                    master.FSortName,
                    master.Symbol,
                    cancellationToken)
                .ConfigureAwait(false);

            if (aliases.Count == 0)
            {
                var newAlias = new PortfolioCompanyAlias(
                    companyId: master.CompanyId,
                    symbol: master.Symbol,
                    fSortSymbol: master.FSortSymbol,
                    aliasName: rawCompanyName,
                    fSortName: fSortName,
                    isListed: master.IsListed,
                    holdingAssetId: asset.Id);

                dbContext.PortfolioCompanyAliases.Add(newAlias);

                await dbContext.SaveChangesAsync(cancellationToken)
                    .ConfigureAwait(false);
            }

            var identity = await holdingAssetIdentityResolver
                .ResolveAsync(asset, cancellationToken)
                .ConfigureAwait(false);

            return new PortfolioChildCompanyResolution(
                CompanyId: identity.CompanyId,
                HoldingAssetId: asset.Id,
                IsListed: identity.IsListed,
                IsExcluded: false,
                FSortName: fSortName);
        }
        // Resolve both listed and unlisted company identities.
        if (masterCompanyIds.Length == 2)
        {
            var listedMatches = masterMatches
                .Where(x => x.IsListed)
                .ToList();

            var unlistedMatches = masterMatches
                .Where(x => !x.IsListed)
                .ToList();

            if (listedMatches.Count == 1 &&
                unlistedMatches.Count == 1)
            {
                var listed = listedMatches[0];
                var unlisted = unlistedMatches[0];

                // Both company identities belong to the same holding asset.
                if (aliases.Any(x =>
                    x.CompanyId != listed.CompanyId &&
                    x.CompanyId != unlisted.CompanyId))
                {
                    throw new InvalidOperationException(
                        $"Conflicting aliases for {fSortName}.");
                }

                int[] assignedAssetIds = aliases
                    .Where(x => x.HoldingAssetId.HasValue)
                    .Select(x => x.HoldingAssetId!.Value)
                    .Distinct()
                    .ToArray();

                if (assignedAssetIds.Length > 1)
                {
                    throw new InvalidOperationException(
                        $"Multiple alias assets for {fSortName}.");
                }

                if (assignedAssetIds.Length == 1)
                {
                    bool validAsset = await dbContext.PortfolioHoldingAssets
                        .AnyAsync(
                            x => x.Id == assignedAssetIds[0] &&
                                (x.ListedCompanyId == listed.CompanyId ||
                                 x.UnlistedCompanyId == unlisted.CompanyId),
                            cancellationToken)
                        .ConfigureAwait(false);

                    if (!validAsset)
                    {
                        throw new InvalidOperationException(
                            $"Invalid alias asset for {fSortName}.");
                    }
                }

                var master = reportedIsListed
                    ? listed
                    : unlisted;

                PortfolioHoldingAsset asset =
                    await ResolveHoldingAssetAsync(
                        master.CompanyId,
                        master.IsListed,
                        master.CompanyName,
                        master.FSortName,
                        master.Symbol,
                        cancellationToken)
                    .ConfigureAwait(false);

                bool aliasesChanged = false;

                if (aliases.Count == 0)
                {
                    var newAlias = new PortfolioCompanyAlias(
                        companyId: master.CompanyId,
                        symbol: master.Symbol,
                        fSortSymbol: master.FSortSymbol,
                        aliasName: rawCompanyName,
                        fSortName: fSortName,
                        isListed: master.IsListed,
                        holdingAssetId: asset.Id);

                    dbContext.PortfolioCompanyAliases.Add(newAlias);

                    aliasesChanged = true;
                }
                else
                {
                    foreach (var existingAlias in aliases)
                    {
                        if (!existingAlias.HoldingAssetId.HasValue)
                        {
                            existingAlias.AssignHoldingAsset(asset.Id);

                            aliasesChanged = true;
                        }
                    }
                }

                if (aliasesChanged)
                {
                    await dbContext.SaveChangesAsync(cancellationToken)
                        .ConfigureAwait(false);
                }

                var identity = await holdingAssetIdentityResolver
                    .ResolveAsync(asset, cancellationToken)
                    .ConfigureAwait(false);

                return new PortfolioChildCompanyResolution(
                    CompanyId: identity.CompanyId,
                    HoldingAssetId: asset.Id,
                    IsListed: identity.IsListed,
                    IsExcluded: false,
                    FSortName: fSortName);
            }
        }
        // Multiple company identities may belong to the same holding asset.
        if (companyIds.Length > 1 &&
            aliases.All(x => x.HoldingAssetId.HasValue))
        {
            int[] holdingAssetIds = aliases
                .Select(x => x.HoldingAssetId!.Value)
                .Distinct()
                .ToArray();

            if (holdingAssetIds.Length == 1)
            {
                PortfolioHoldingAsset? asset =
                    await dbContext.PortfolioHoldingAssets
                        .FirstOrDefaultAsync(
                            x => x.Id == holdingAssetIds[0],
                            cancellationToken)
                        .ConfigureAwait(false);

                if (asset is not null &&
                    aliases.All(x => x.IsListed
                        ? asset.ListedCompanyId == x.CompanyId
                        : asset.UnlistedCompanyId == x.CompanyId) &&
                    masterCompanyIds.All(id =>
                        id == asset.ListedCompanyId ||
                        id == asset.UnlistedCompanyId))
                {
                    PortfolioHoldingAssetIdentity identity =
                        await holdingAssetIdentityResolver
                            .ResolveAsync(
                                asset,
                                cancellationToken)
                            .ConfigureAwait(false);

                    return new PortfolioChildCompanyResolution(
                        CompanyId: identity.CompanyId,
                        HoldingAssetId: asset.Id,
                        IsListed: identity.IsListed,
                        IsExcluded: false,
                        FSortName: fSortName);
                }
            }
        }
        if (companyIds.Length == 1)
        {
            var alias = aliases[0];

            if (alias.HoldingAssetId.HasValue)
            {
                PortfolioHoldingAsset? asset =
                    await dbContext.PortfolioHoldingAssets
                        .FirstOrDefaultAsync(
                            x => x.Id == alias.HoldingAssetId.Value,
                            cancellationToken)
                        .ConfigureAwait(false);

                if (asset is not null)
                {                   

                    PortfolioHoldingAssetIdentity identity =
                        await holdingAssetIdentityResolver
                        .ResolveAsync(
                            asset,
                            cancellationToken)
                        .ConfigureAwait(false);

                    return new PortfolioChildCompanyResolution(
                        CompanyId: identity.CompanyId,
                        HoldingAssetId: asset.Id,
                        IsListed: identity.IsListed,
                        IsExcluded: false,
                        FSortName: fSortName);
                }
            }

            int aliasCompanyId = companyIds[0];

            var masterById = await dbContext.CompanyMaster
                .FirstOrDefaultAsync(
                    x => x.CompanyId == aliasCompanyId,
                    cancellationToken)
                .ConfigureAwait(false);

            if (masterById is not null)
            {
                PortfolioHoldingAsset asset =
                    await ResolveHoldingAssetAsync(
                        masterById.CompanyId,
                        masterById.IsListed,
                        masterById.CompanyName,
                        masterById.FSortName,
                        masterById.Symbol,
                        cancellationToken)
                    .ConfigureAwait(false);

                alias.AssignHoldingAsset(asset.Id);

                await dbContext.SaveChangesAsync(cancellationToken)
                    .ConfigureAwait(false);

                var identity = await holdingAssetIdentityResolver
                    .ResolveAsync(asset, cancellationToken)
                    .ConfigureAwait(false);

                return new PortfolioChildCompanyResolution(
                    CompanyId: identity.CompanyId,
                    HoldingAssetId: asset.Id,
                    IsListed: identity.IsListed,
                    IsExcluded: false,
                    FSortName: fSortName);
            }

            // Alias تاریخی است ولی CompanyId آن دیگر canonical نیست.
            // اینجا return نمی‌کنیم؛ می‌افتد روی CompanyMaster-by-name و بعد Codal.
        }
        
        const string rightsSuffix = "(حقتقدم)";

        if (fSortName.EndsWith(
                rightsSuffix,
                StringComparison.Ordinal))
        {
            string parentFSortName =
                fSortName[..^rightsSuffix.Length];

            var parentMatches =
                await dbContext.CompanyMaster
                    .Where(x =>
                        x.IsListed &&
                        x.FSortName == parentFSortName)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);

            int[] parentCompanyIds =
                parentMatches
                    .Select(x => x.CompanyId)
                    .Distinct()
                    .ToArray();

            if (parentCompanyIds.Length == 1)
            {
                var parent = parentMatches[0];

                string rightsFSortSymbol = NormalizeForMatch(parent.Symbol + "ح");

                var rightsMatches =
                    await dbContext.CompanyMaster
                        .Where(x =>
                            x.IsListed &&
                            x.FSortSymbol == rightsFSortSymbol)
                        .ToListAsync(cancellationToken)
                        .ConfigureAwait(false);

                int[] rightsCompanyIds =
                    rightsMatches
                        .Select(x => x.CompanyId)
                        .Distinct()
                        .ToArray();

                if (rightsCompanyIds.Length == 1)
                {
                    var rights = rightsMatches[0];

                    PortfolioHoldingAsset asset =
                        await ResolveHoldingAssetAsync(
                            rights.CompanyId,
                            true,
                            rights.CompanyName,
                            rights.FSortName,
                            rights.Symbol,
                            cancellationToken)
                        .ConfigureAwait(false);

                    return new PortfolioChildCompanyResolution(
                        CompanyId: rights.CompanyId,
                        HoldingAssetId: asset.Id,
                        IsListed: true,
                        IsExcluded: false,
                        FSortName: fSortName);
                }
                else if (rightsCompanyIds.Length == 0)
                {
                    int? rightsCompanyId =
                        await EnsureRightsMasterInfoAsync(
                            parent.CompanyId,
                            rightsFSortSymbol,
                            cancellationToken)
                        .ConfigureAwait(false);

                    if (rightsCompanyId.HasValue)
                    {
                        var rights = await dbContext.CompanyMaster
                            .FirstAsync(
                                x => x.CompanyId == rightsCompanyId.Value,
                                cancellationToken)
                            .ConfigureAwait(false);

                        PortfolioHoldingAsset asset =
                            await ResolveHoldingAssetAsync(
                                rights.CompanyId,
                                true,
                                rights.CompanyName,
                                rights.FSortName,
                                rights.Symbol,
                                cancellationToken)
                            .ConfigureAwait(false);
                        if (aliases.Count == 0)
                        {
                            var newAlias = new PortfolioCompanyAlias(
                                companyId: rights.CompanyId,
                                symbol: rights.Symbol,
                                fSortSymbol: rights.FSortSymbol,
                                aliasName: rawCompanyName,
                                fSortName: fSortName,
                                isListed: true,
                                holdingAssetId: asset.Id);

                            dbContext.PortfolioCompanyAliases.Add(newAlias);

                            await dbContext
                                .SaveChangesAsync(cancellationToken)
                                .ConfigureAwait(false);
                        }

                        return new PortfolioChildCompanyResolution(
                            CompanyId: rights.CompanyId,
                            HoldingAssetId: asset.Id,
                            IsListed: true,
                            IsExcluded: false,
                            FSortName: fSortName);
                    }
                }
            }
        }
        
        IReadOnlyList<CodalCompanyImport> codalMatches =
            await FindCodalMatchesAsync(
                fSortName,
                cancellationToken)
            .ConfigureAwait(false);

        if (codalMatches.Count == 1)
        {
            return new PortfolioChildCompanyResolution(
                CompanyId: null,
                HoldingAssetId: null,
                IsListed: reportedIsListed,
                IsExcluded: false,
                FSortName: fSortName);
        }
        return new PortfolioChildCompanyResolution(
            CompanyId: null,
            HoldingAssetId: null,
            IsListed: reportedIsListed,
            IsExcluded: false,
            FSortName: fSortName);
    
    }
    private async Task<PortfolioHoldingAsset> ResolveHoldingAssetAsync(
    int companyId,
    bool isListed,
    string companyName,
    string fSortName,
    string? symbol,
    CancellationToken cancellationToken)
    {
        // CompanyMaster is the canonical identity source.
        var masterMatches = await dbContext.CompanyMaster
            .AsNoTracking()
            .Where(x => x.FSortName == fSortName)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var listedCompanies = masterMatches
            .Where(x => x.IsListed)
            .GroupBy(x => x.CompanyId)
            .Select(x => x.First())
            .ToList();

        var unlistedCompanies = masterMatches
            .Where(x => !x.IsListed)
            .GroupBy(x => x.CompanyId)
            .Select(x => x.First())
            .ToList();

        // Never guess ambiguous company identities.
        if (listedCompanies.Count > 1 ||
            unlistedCompanies.Count > 1)
        {
            throw new InvalidOperationException(
                $"Ambiguous holding asset identity: {fSortName}");
        }

        var listedCompany = listedCompanies.SingleOrDefault();
        var unlistedCompany = unlistedCompanies.SingleOrDefault();

        int? listedCompanyId = listedCompany?.CompanyId;
        int? unlistedCompanyId = unlistedCompany?.CompanyId;

        // Validate the requested canonical identity.
        if ((isListed && listedCompanyId != companyId) ||
            (!isListed && unlistedCompanyId != companyId))
        {
            throw new InvalidOperationException(
                $"Invalid canonical company identity: {companyId}");
        }

        // Search both identities before creating an asset.
        var matchingAssets = await dbContext.PortfolioHoldingAssets
            .Where(x =>
                (listedCompanyId.HasValue &&
                 x.ListedCompanyId == listedCompanyId) ||
                (unlistedCompanyId.HasValue &&
                 x.UnlistedCompanyId == unlistedCompanyId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (matchingAssets.Count > 1)
        {
            throw new InvalidOperationException(
                $"Multiple holding assets found for {fSortName}.");
        }

        PortfolioHoldingAsset? asset =
            matchingAssets.SingleOrDefault();

        if (asset is not null)
        {
            // Never overwrite an existing conflicting identity.
            if (listedCompanyId.HasValue &&
                asset.ListedCompanyId.HasValue &&
                asset.ListedCompanyId != listedCompanyId)
            {
                throw new InvalidOperationException(
                    $"Conflicting listed identity for asset {asset.Id}.");
            }

            if (unlistedCompanyId.HasValue &&
                asset.UnlistedCompanyId.HasValue &&
                asset.UnlistedCompanyId != unlistedCompanyId)
            {
                throw new InvalidOperationException(
                    $"Conflicting unlisted identity for asset {asset.Id}.");
            }

            bool changed = false;

            if (listedCompanyId.HasValue &&
                !asset.ListedCompanyId.HasValue)
            {
                string? listedSymbol = listedCompany?.Symbol;

                if (string.IsNullOrWhiteSpace(listedSymbol))
                {
                    throw new InvalidOperationException(
                        $"Missing listed symbol for {fSortName}.");
                }

                asset.LinkListedCompany(
                    listedCompanyId.Value,
                    listedSymbol);

                changed = true;
            }

            if (unlistedCompanyId.HasValue &&
                !asset.UnlistedCompanyId.HasValue)
            {
                asset.LinkUnlistedCompany(
                    unlistedCompanyId.Value);

                changed = true;
            }

            if (changed)
            {
                await dbContext.SaveChangesAsync(cancellationToken)
                    .ConfigureAwait(false);
            }

            return asset;
        }

        // Create only one asset for both company identities.
        if (listedCompanyId.HasValue)
        {
            asset = new PortfolioHoldingAsset(
                listedCompany?.CompanyName ?? companyName,
                fSortName,
                listedCompanyId.Value,
                true,
                listedCompany?.Symbol ?? symbol);

            if (unlistedCompanyId.HasValue)
            {
                asset.LinkUnlistedCompany(
                    unlistedCompanyId.Value);
            }
        }
        else
        {
            asset = new PortfolioHoldingAsset(
                unlistedCompany?.CompanyName ?? companyName,
                fSortName,
                companyId,
                false,
                null);
        }

        dbContext.PortfolioHoldingAssets.Add(asset);

        await dbContext.SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        return asset;
    }
    private async Task<IReadOnlyList<CodalCompanyImport>> FindCodalMatchesAsync(
    string fSortName,
    CancellationToken cancellationToken)
    {
        if (_codalByName is null)
        {
            List<CodalCompanyImport> companies =
                await dbContext.CodalCompanyImports
                    .AsNoTracking()
                    .Where(x => x.CompanyName != null)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);

            _codalByName = companies
                .GroupBy(x => NormalizeForMatch(x.CompanyName!))
                .ToDictionary(
                    x => x.Key,
                    x => x.ToList(),
                    StringComparer.Ordinal);
        }

        return _codalByName.TryGetValue(
            fSortName,
            out List<CodalCompanyImport>? matches)
            ? matches
            : [];
    }
    /*
    private async Task<int?> EnsureMasterInfoAsync(CodalCompanyImport codal, CancellationToken cancellationToken)
    {
        string fSortSymbol = NormalizeForMatch(codal.Symbol);

        int[] existingIds =
            await dbContext.CompanyMaster
                .Where(x =>
                    x.IsListed &&
                    x.FSortSymbol == fSortSymbol)
                .Select(x => x.CompanyId)
                .Distinct()
                .Take(2)
                .ToArrayAsync(cancellationToken)
                .ConfigureAwait(false);

        if (existingIds.Length == 1)
        {
            return existingIds[0];
        }

        if (existingIds.Length > 1)
        {
            return null;
        }

        if (!int.TryParse(
                codal.IndustryId,
                out int grpId))
        {
            return null;
        }

        DbConnection connection =
            dbContext.Database.GetDbConnection();

        bool shouldClose =
            connection.State != ConnectionState.Open;

        if (shouldClose)
        {
            await connection
                .OpenAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        try
        {
            await using DbCommand command =
                connection.CreateCommand();

            command.CommandText =
                """
                INSERT INTO marketintelligence.MasterInfo
                (
                    Symbol,
                    CompanyName,
                    Grp,
                    GrpId,
                    Nav,
                    ShareCount,
                    Zarar,
                    Status,
                    NormalizedName,
                    NormalizedSymbol,
                    EPS1
                )
                OUTPUT INSERTED.CompanyId
                VALUES
                (
                    @Symbol,
                    @CompanyName,
                    N'',
                    @GrpId,
                    0,
                    0,
                    0,
                    1,
                    dbo.NormalizeForMatch(@CompanyName),
                    dbo.NormalizeForMatch(@Symbol),
                    0
                );
                """;
            DbParameter symbolParameter =
                command.CreateParameter();

            symbolParameter.ParameterName = "@Symbol";
            symbolParameter.Value = codal.Symbol;
            command.Parameters.Add(symbolParameter);

            DbParameter nameParameter =
                command.CreateParameter();

            nameParameter.ParameterName = "@CompanyName";
            nameParameter.Value =
                codal.CompanyName ?? codal.Symbol;

            command.Parameters.Add(nameParameter);

            DbParameter grpIdParameter =
                command.CreateParameter();

            grpIdParameter.ParameterName = "@GrpId";
            grpIdParameter.Value = grpId;
            command.Parameters.Add(grpIdParameter);
                        
            object? result =
                await command
                    .ExecuteScalarAsync(cancellationToken)
                    .ConfigureAwait(false);

            return result is int companyId
                 ? companyId
                 : null;
        }
        finally
        {
            if (shouldClose)
            {
                await connection
                    .CloseAsync()
                    .ConfigureAwait(false);
            }
        }
    }
    */
}