using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using FSH.Modules.MarketIntelligence.Services.Calculations;
using FSH.Modules.MarketIntelligence.Services.Codal.Portfolio;
using FSH.Modules.MarketIntelligence.Services.Codal.Processors;
using FSH.Modules.MarketIntelligence.Services.PortfolioOwnership;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;
using static FSH.Framework.BuildingBlocks.Shared.Globalization.PersianTextNormalizer;


namespace FSH.Modules.MarketIntelligence.Services.Codal.Funds;

public sealed class FundPortfolioProcessor(
    FundPortfolioReader reader,
    MarketIntelligenceDbContext dbContext,
    ILogger<FundPortfolioProcessor> logger,
    IPortfolioChildCompanyResolver childCompanyResolver,
    InvestmentPortfolioProcessor portfolioProcessor,
    PortfolioOwnershipMonthlyRebuildService ownershipRebuildService,
    CalculationChangeService calculationChangeService)
    : ICodalDisclosureProcessor
{
    public bool CanProcess(Disclosure disclosure)
    {
        ArgumentNullException.ThrowIfNull(disclosure);

        if (disclosure.Rt is not null ||
            disclosure.Ct is not null ||
            disclosure.Let is not null ||
            disclosure.HasHtml ||
            disclosure.HasExcel ||
            !disclosure.HasAttachment)
        {
            return false;
        }

        string title = string.Concat(
            disclosure.Title.Where(c =>
                !char.IsWhiteSpace(c) && c != '\u200C'))
            .Replace('ي', 'ی');

        return title.Contains(
                   "صورتوضعیتپرتفوی",
                   StringComparison.Ordinal) ||
               title.Contains(
                   "صورتوضعیتپورتفوی",
                   StringComparison.Ordinal);
    }
    public async Task ProcessAsync(
    Disclosure disclosure,
    CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(disclosure);

        if (!CanProcess(disclosure) ||
            string.IsNullOrWhiteSpace(disclosure.Url) ||
            string.IsNullOrWhiteSpace(disclosure.Symbol))
        {
            return;
        }

        string normalizedSymbol = NormalizeForMatch(disclosure.Symbol);

        int? parentCompanyId =
            await dbContext.CompanyMaster
                .Where(x =>
                    x.IsListed &&
                    x.FSortSymbol == normalizedSymbol)
                .Select(x => (int?)x.CompanyId)
                .FirstOrDefaultAsync(cancellationToken);

        if (parentCompanyId is null)
        {
            return;
        }

        bool isFund = await dbContext.Database
            .SqlQuery<int>($"""
            SELECT CompanyId AS [Value]
            FROM marketintelligence.CompanyProfileView
            WHERE CompanyId = {parentCompanyId.Value}
              AND YVal = N'305'
            """)
            .AnyAsync(cancellationToken);

        if (!isFund)
        {
            return;
        }

        var report = await reader.ReadAsync(
            disclosure.Url,
            cancellationToken);
        var latestExisting = await dbContext.InvestmentPortfolioPositions
            .AsNoTracking()
            .Where(x =>
                x.ParentCompanyId == parentCompanyId.Value &&
                x.PeriodEndDate == report.PeriodEndDate &&
                x.SourceType == PortfolioSourceType.FundPortfolio)
            .OrderByDescending(x => x.PublishDateTime)
            .ThenByDescending(x => x.TracingNo)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestExisting is not null &&
            (latestExisting.PublishDateTime > disclosure.PublishDateTime ||
             (latestExisting.PublishDateTime == disclosure.PublishDateTime &&
              latestExisting.TracingNo > disclosure.TracingNo)))
        {
            return;
        }
        var normalizedPositions = report.Positions
            .Select(position => new
            {
                Position = position,
                Adjustment = report.ValuationAdjustments?
                   .SingleOrDefault(x =>
                       NormalizeForMatch(x.SecurityName) == NormalizeForMatch(position.CompanyName) &&
                       x.Quantity == position.EndingQuantity),
                AssetType = ResolveAssetType(position),
                BeginningCost = ToMillionRial(position.BeginningCost),
                BeginningNetSaleValue = ToMillionRial(position.BeginningNetSaleValue),
                BuyCost = ToMillionRial(position.BuyCost),
                SellAmount = ToMillionRial(position.SellAmount),
                EndingCost = ToMillionRial(position.EndingCost),
                EndingNetSaleValue = ToMillionRial(position.EndingNetSaleValue),
                AssetWeightPercent = ParseAssetWeightPercent(
                    position.AssetWeightRaw,
                    position.AssetWeightFormat)
            })
            .ToList();
        var entities = new List<InvestmentPortfolioPosition>();

        foreach (var item in normalizedPositions)
        {
            var position = item.Position;

            string fSortName = NormalizeForMatch(position.CompanyName);

            int? childCompanyId = null;
            bool isListed = false;

            bool isSpecificFundClass =
                item.AssetType == PortfolioAssetType.FundUnit &&
                (fSortName.Contains("عادی", StringComparison.Ordinal) ||
                 fSortName.Contains("ممتاز", StringComparison.Ordinal));

            if ((item.AssetType is null or PortfolioAssetType.FundUnit) &&
                !isSpecificFundClass)
            {
                var resolution = await childCompanyResolver.ResolveAsync(
                    position.CompanyName,
                    true,
                    cancellationToken);

                childCompanyId = resolution.CompanyId;
                fSortName = resolution.FSortName;
                isListed = childCompanyId.HasValue && resolution.IsListed;
            }

            entities.Add(new InvestmentPortfolioPosition(
                parentCompanyId: parentCompanyId.Value,
                childCompanyId: childCompanyId,
                rawCompanyName: position.CompanyName,
                fSortName: fSortName,
                periodEndDate: report.PeriodEndDate,
                sourceType: PortfolioSourceType.FundPortfolio,
                auditStatus: PortfolioAuditStatus.None,
                isListed: isListed,
                rowSequence: entities.Count + 1,
                capital: null,
                nominalValue: null,
                beginningQuantity: position.BeginningQuantity,
                beginningCost: item.BeginningCost,
                beginningMarketValue: null,
                changeQuantity: position.EndingQuantity - position.BeginningQuantity,
                changeCost: item.EndingCost - item.BeginningCost,
                changeMarketValue: null,
                ownershipPercent: null,
                endingQuantity: position.EndingQuantity,
                endingCost: item.EndingCost,
                endingMarketValue: null,
                endingCostPerShare: position.EndingQuantity != 0
                    ? position.EndingCost / position.EndingQuantity
                    : null,
                endingMarketPrice: position.EndingMarketPrice,
                increaseDecrease: null,
                notes: item.Adjustment?.AdjustmentReason,
                disclosureId: disclosure.Id,
                tracingNo: disclosure.TracingNo,
                publishDateTime: disclosure.PublishDateTime,
                buyQuantity: position.BuyQuantity,
                buyCost: item.BuyCost,
                sellQuantity: position.SellQuantity,
                sellAmount: item.SellAmount,
                assetWeightPercent: item.AssetWeightPercent,
                capitalIncreaseQuantity: position.CapitalIncreaseQuantity,
                beginningNetSaleValue: item.BeginningNetSaleValue,
                endingNetSaleValue: item.EndingNetSaleValue,
                assetType: item.AssetType,
                unadjustedMarketPrice: item.Adjustment?.ClosingPrice,
                valuationAdjustmentPercent: item.Adjustment?.AdjustmentPercent * 100m,
                bondLicenseStatus: position.BondLicenseStatus,
                bondExchange: position.BondExchange,
                bondIssueDate: position.BondIssueDate,
                bondMaturityDate: position.BondMaturityDate,
                bondNominalInterestRate: position.BondNominalInterestRate,
                bondEffectiveInterestRate: position.BondEffectiveInterestRate));
        }
        foreach (var deposit in report.BankDeposits ?? [])
        {
            entities.Add(new InvestmentPortfolioPosition(
                parentCompanyId: parentCompanyId.Value,
                childCompanyId: null,
                rawCompanyName: deposit.BankName,
                fSortName: NormalizeForMatch(deposit.BankName),
                periodEndDate: report.PeriodEndDate,
                sourceType: PortfolioSourceType.FundPortfolio,
                auditStatus: PortfolioAuditStatus.None,
                isListed: false,
                rowSequence: entities.Count + 1,
                capital: null,
                nominalValue: null,
                beginningQuantity: null,
                beginningCost: ToMillionRial(deposit.BeginningAmount),
                beginningMarketValue: null,
                changeQuantity: null,
                changeCost: ToMillionRial(
                    deposit.EndingAmount - deposit.BeginningAmount),
                changeMarketValue: null,
                ownershipPercent: null,
                endingQuantity: null,
                endingCost: ToMillionRial(deposit.EndingAmount),
                endingMarketValue: null,
                endingCostPerShare: null,
                endingMarketPrice: null,
                increaseDecrease: null,
                notes: null,
                disclosureId: disclosure.Id,
                tracingNo: disclosure.TracingNo,
                publishDateTime: disclosure.PublishDateTime,
                buyCost: ToMillionRial(deposit.IncreaseAmount),
                sellAmount: ToMillionRial(deposit.DecreaseAmount),
                assetWeightPercent: ParseAssetWeightPercent(
                    deposit.AssetWeightRaw,
                    deposit.AssetWeightFormat),
                beginningNetSaleValue: ToMillionRial(deposit.BeginningAmount),
                endingNetSaleValue: ToMillionRial(deposit.EndingAmount),
                assetType: PortfolioAssetType.BankDeposit));
        }
        var metadata = new InvestmentPortfolioReportMetadata(
            disclosureId: disclosure.Id,
            tracingNo: disclosure.TracingNo,
            periodEndToDate: report.PeriodEndDate,
            yearEndToDate: null,
            period: "1",
            type: null,
            sheetCode: 0,
            metaTableId: 0,
            metaTableCode: 0,
            titleFa: disclosure.Title,
            titleEn: null,
            sourceType: PortfolioSourceType.FundPortfolio,
            auditStatus: PortfolioAuditStatus.None,
            reportSymbol: disclosure.Symbol,
            reportCompanyName: disclosure.CompanyName,
            registeredCapital: null,
            unauthorizedCapital: null);
        
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Fund portfolio read. Symbol={Symbol}, " +
                "TracingNo={TracingNo}, Positions={Positions}",
                disclosure.Symbol,
                disclosure.TracingNo,
                report.Positions.Count);
        }
        if (entities.Count == 0)
        {
            throw new InvalidDataException(
                $"Fund portfolio is empty. TracingNo={disclosure.TracingNo}");
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction =
                await dbContext.Database.BeginTransactionAsync(
                    cancellationToken);

            await CalculationCompanyLock.AcquireAsync(
                dbContext,
                parentCompanyId.Value,
                "PortfolioHoldingHistory",
                cancellationToken);

            bool hasNewerReport =
                await dbContext.InvestmentPortfolioPositions
                    .AnyAsync(x =>
                        x.ParentCompanyId == parentCompanyId.Value &&
                        x.PeriodEndDate == report.PeriodEndDate &&
                        x.SourceType == PortfolioSourceType.FundPortfolio &&
                        (x.PublishDateTime > disclosure.PublishDateTime ||
                         (x.PublishDateTime == disclosure.PublishDateTime &&
                          x.TracingNo > disclosure.TracingNo)),
                        cancellationToken);

            if (hasNewerReport)
            {
                return false;
            }

            await dbContext.InvestmentPortfolioPositions
                .Where(x =>
                    x.ParentCompanyId == parentCompanyId.Value &&
                    x.PeriodEndDate == report.PeriodEndDate &&
                    x.SourceType == PortfolioSourceType.FundPortfolio)
                .ExecuteDeleteAsync(cancellationToken);

            await dbContext.InvestmentPortfolioReportMetadata
                .Where(x =>
                    x.TracingNo == disclosure.TracingNo &&
                    x.SourceType == PortfolioSourceType.FundPortfolio)
                .ExecuteDeleteAsync(cancellationToken);

            dbContext.InvestmentPortfolioReportMetadata.Add(metadata);

            dbContext.InvestmentPortfolioPositions.AddRange(entities);
            foreach (var entry in dbContext.ChangeTracker.Entries())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified))
                {
                    continue;
                }

                foreach (var property in entry.Properties)
                {
                    int? maxLength = property.Metadata.GetMaxLength();

                    if (maxLength.HasValue &&
                        property.CurrentValue is string value &&
                        value.Length > maxLength.Value)
                    {
                        throw new InvalidDataException(
                            $"TracingNo={disclosure.TracingNo}, " +
                            $"Entity={entry.Metadata.ClrType.Name}, " +
                            $"Property={property.Metadata.Name}, " +
                            $"MaxLength={maxLength.Value}, " +
                            $"ActualLength={value.Length}, " +
                            $"Value='{value}'");
                    }
                }
            }
            await dbContext.SaveChangesAsync(cancellationToken);

            IReadOnlyList<InvestmentPortfolioPosition> previousPortfolio =
                await portfolioProcessor.GetPreviousPortfolioAsync(
                    parentCompanyId.Value,
                    report.PeriodEndDate,
                    PortfolioSourceType.FundPortfolio,
                    cancellationToken);

            bool holdingHistoryUpdated =
                await portfolioProcessor.TryApplyHoldingEntryExitAsync(
                    disclosure.Symbol,
                    previousPortfolio,
                    entities,
                    report.PeriodEndDate,
                    cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);

            if (holdingHistoryUpdated)
            {
                await ownershipRebuildService.RefreshLockedAsync(
                    parentCompanyId.Value,
                    cancellationToken);
            }

            await calculationChangeService.MarkChangedAsync(
                parentCompanyId.Value,
                "PortfolioValuation",
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return true;
        });

        
    }
    private static decimal? ToMillionRial(decimal? value)
    {
        return value / 1_000_000m;
    }
    private static decimal? ParseAssetWeightPercent(
    string? raw,
    string? format)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return 0m;
        }

        string text = raw.Trim();
        bool explicitPercent = text.EndsWith('%');

        if (explicitPercent)
        {
            text = text.TrimEnd('%').Trim();
        }

        if (text.Length == 0 ||
            text.All(c => c is '-' or '–' or '—'
                or '−' or '.' or '…'))
        {
            return 0m;
        }

        decimal value = decimal.Parse(
            text,
            NumberStyles.Float | NumberStyles.AllowThousands,
            CultureInfo.InvariantCulture);

        return !explicitPercent &&
            format?.Contains('%', StringComparison.Ordinal) == true
            ? value * 100m
            : value;
    }
    private static PortfolioAssetType? ResolveAssetType(
    FundPortfolioRow position)
    {
        string name = NormalizeForMatch(position.CompanyName);

        if ((name.StartsWith("گواهیسپرده", StringComparison.Ordinal) &&
            (name.Contains("شمش", StringComparison.Ordinal) ||
            name.Contains("سکه", StringComparison.Ordinal))) ||
            name.StartsWith("مسکاتد", StringComparison.Ordinal))
        {
            return PortfolioAssetType.Commodity;
        }

        if (name.StartsWith("قراردادآتی", StringComparison.Ordinal) ||
            name.StartsWith("اختیارخ", StringComparison.Ordinal) ||
            name.StartsWith("اختیارف", StringComparison.Ordinal) ||
            name.Contains("اوراقاختیارخرید", StringComparison.Ordinal) ||
            name.Contains("اوراقاختیارفروش", StringComparison.Ordinal))
        {
            return PortfolioAssetType.Derivative;
        }

        return position.Section switch
        {
            "Equity" => null,
            "FundUnit" => PortfolioAssetType.FundUnit,
            "Bond" => PortfolioAssetType.Bond,
            _ => PortfolioAssetType.Unknown
        };
    }
}