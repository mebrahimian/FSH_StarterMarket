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
using System.Text.RegularExpressions;
using static FSH.Framework.BuildingBlocks.Shared.Globalization.PersianTextNormalizer;


namespace FSH.Modules.MarketIntelligence.Services.Codal.Funds;

public sealed class FundPortfolioProcessor(
    FundPortfolioReader reader,
    MarketIntelligenceDbContext dbContext,
    ILogger<FundPortfolioProcessor> logger,
    IPortfolioChildCompanyResolver childCompanyResolver,
    InvestmentPortfolioProcessor portfolioProcessor,
    PortfolioHoldingHistoryRebuildService holdingHistoryRebuildService,
    PortfolioOwnershipMonthlyRebuildService ownershipRebuildService,
    CalculationChangeService calculationChangeService,
    InstrumentTypes instrumentTypes)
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
    private static string? GetFundGroupKey(
    string? fSortName,
    string? yVal)
    {
        if (string.IsNullOrWhiteSpace(fSortName))
        {
            return null;
        }

        var match = Regex.Match(
            fSortName,
            @"^(?<group>.+?)[0-9۰-۹٠-٩]+-ب(?:خشی)?$",
            RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(2));

        if (match.Success)
        {
            return match.Groups["group"].Value;
        }

        // Commodity multi-NAV funds.
        if (yVal == "380")
        {
            string groupKey = Regex.Replace(
                fSortName,
                @"[0-9۰-۹٠-٩]+$",
                string.Empty,
                RegexOptions.CultureInvariant,
                TimeSpan.FromSeconds(2));

            return string.IsNullOrWhiteSpace(groupKey)
                ? null
                : groupKey;
        }

        return null;
    }
    private sealed record FundGroupMember(
    int CompanyId,
    string Symbol,
    string FSortSymbol);

    private async Task<List<FundGroupMember>> GetFundGroupMembersAsync(
            int issuerCompanyId,
            CancellationToken cancellationToken)
    {
        string? issuerName = await dbContext.CompanyMaster
            .AsNoTracking()
            .Where(x => x.CompanyId == issuerCompanyId)
            .Select(x => x.FSortName)
            .SingleOrDefaultAsync(cancellationToken);
        string? issuerYVal = await dbContext.Database
            .SqlQuery<string>($"""
                SELECT YVal AS [Value]               
                FROM marketintelligence.CompanyProfileView
                WHERE CompanyId = {issuerCompanyId}
                """)
            .FirstOrDefaultAsync(cancellationToken);

        string? groupKey = GetFundGroupKey(
            issuerName,
            issuerYVal);

        var members = new List<FundGroupMember>();

        if (groupKey is null)
        {
            return members;
        }

        var candidates = await dbContext.CompanyMaster
            .AsNoTracking()
            .Where(x =>
                x.IsListed &&
                EF.Functions.Like(
                    x.FSortName, groupKey + "%"))
            .Select(x => new
            {
                x.CompanyId,
                x.Symbol,
                x.FSortSymbol,
                x.FSortName
            })
            .ToListAsync(cancellationToken);

        foreach (var candidate in candidates)
        {
            if (!string.Equals(
                    GetFundGroupKey(candidate.FSortName, issuerYVal),
                    groupKey,
                    StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(candidate.Symbol) ||
                string.IsNullOrWhiteSpace(candidate.FSortSymbol))
            {
                continue;
            }

            string? yVal = await dbContext.Database
                .SqlQuery<string>($"""
                SELECT YVal AS [Value]
                FROM marketintelligence.CompanyProfileView
                WHERE CompanyId = {candidate.CompanyId}
                """)
                .FirstOrDefaultAsync(cancellationToken);

            if (!instrumentTypes.IsFund(yVal) ||
                (issuerYVal == "380" && yVal != issuerYVal))
            {
                continue;
            }

            members.Add(new FundGroupMember(
                candidate.CompanyId,
                candidate.Symbol,
                candidate.FSortSymbol));
        }

        return members;
    }
    private static FundGroupMember? ResolveAttachmentOwner(
        string? description,
        string? fileName,
        IReadOnlyList<FundGroupMember> members)
    {
        // Priority 1: Attachment description.
        if (!string.IsNullOrWhiteSpace(description))
        {
            string text = Regex.Replace(
                description.Trim(),
                @"\s+[0-9۰-۹٠-٩]{4}/[0-9۰-۹٠-٩]{1,2}/[0-9۰-۹٠-٩]{1,2}\s+[0-9۰-۹٠-٩]{1,2}:[0-9۰-۹٠-٩]{1,2}\s*$",
                string.Empty,
                RegexOptions.CultureInvariant,
                TimeSpan.FromSeconds(2));

            var descriptionMatches = Regex.Matches(
                text,
                @"\(\s*(?:نماد\s+)?(?<symbol>[^()]+)\s*\)|(?:نماد\s+|-\s*)(?<symbol>[^()]+)\s*$",
                RegexOptions.CultureInvariant,
                TimeSpan.FromSeconds(2));

            var symbols = descriptionMatches
                .Cast<Match>()
                .Select(match => NormalizeForMatch(
                    match.Groups["symbol"].Value))
                .ToHashSet(StringComparer.Ordinal);

            var owners = members
                .Where(x => symbols.Contains(x.FSortSymbol))
                .ToArray();

            if (owners.Length == 1)
            {
                return owners[0];
            }

            if (owners.Length > 1)
            {
                return null;
            }
        }

        // Priority 2: Excel filename.
        if (!string.IsNullOrWhiteSpace(fileName))
        {
            string name = Path
                .GetFileNameWithoutExtension(fileName)
                .Replace('ي', 'ی')
                .Replace('ك', 'ک')
                .Trim();

            var matches = members.Where(member =>
            {
                string symbolPattern = string.Join(
                    @"[\s\u200C\u200F]*",
                    member.FSortSymbol.Select(c =>
                        Regex.Escape(c.ToString())));

                return Regex.IsMatch(
                    name,
                    @"(?<![\p{L}\p{M}\p{N}])" +
                    symbolPattern + "$",
                    RegexOptions.CultureInvariant,
                    TimeSpan.FromSeconds(2));
            }).ToArray();

            if (matches.Length == 1)
            {
                return matches[0];
            }
        }

        return null;
    }
    private static string NormalizeRevisionTitle(string title)
    {
        return string.Concat(
                title.Where(c =>
                    !char.IsWhiteSpace(c) &&
                    c != '\u200C' &&
                    c != '\u200F' &&
                    c != '(' &&
                    c != ')'))
            .Replace('ي', 'ی')
            .Replace('ك', 'ک')
            .Replace("اصلاحیه", string.Empty,
                StringComparison.Ordinal);
    }

    private async Task<long?> FindPreviousFundVersionAsync(
        Disclosure disclosure,
        int companyId,
        CancellationToken cancellationToken)
    {
        if (!disclosure.Title.Contains(
                "اصلاحیه", StringComparison.Ordinal) ||
            !disclosure.PublishDateTime.HasValue)
        {
            return null;
        }

        var candidates = await dbContext.Disclosures
            .AsNoTracking()
            .Where(x =>
                x.TracingNo != disclosure.TracingNo &&
                x.PublishDateTime < disclosure.PublishDateTime &&
                (
                    x.CompanyId == companyId ||
                    (x.CompanyId == null &&
                     x.Symbol == disclosure.Symbol)
                ) &&
                x.Rt == null &&
                x.Ct == null &&
                x.Let == null &&
                x.HasAttachment &&
                !x.HasHtml &&
                !x.HasExcel)
            .ToListAsync(cancellationToken);

        string normalizedTitle =
            NormalizeRevisionTitle(disclosure.Title);

        string normalizedSymbol =
            NormalizeForMatch(disclosure.Symbol);

        var matches = candidates
            .Where(x =>
                CanProcess(x) &&
                NormalizeForMatch(x.Symbol) == normalizedSymbol &&
                NormalizeRevisionTitle(x.Title) == normalizedTitle)
            .ToArray();

        return matches.Length == 1
            ? matches[0].TracingNo
            : null;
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

        int? parentCompanyId = disclosure.CompanyId;

        if (parentCompanyId is null)
        {
            parentCompanyId =
                await dbContext.CompanyMaster
                    .Where(x =>
                        x.IsListed &&
                        x.FSortSymbol == normalizedSymbol)
                    .Select(x => (int?)x.CompanyId)
                    .FirstOrDefaultAsync(cancellationToken);
        }

        if (parentCompanyId is null)
        {
            return;
        }

        string? yVal = await dbContext.Database
            .SqlQuery<string>($"""
                SELECT YVal AS [Value]
                FROM marketintelligence.CompanyProfileView
                WHERE CompanyId = {parentCompanyId.Value}
                """)
            .FirstOrDefaultAsync(cancellationToken);

        bool isFund = instrumentTypes.IsFund(yVal);

        if (!isFund)
        {
            return;
        }
        var attachments = await reader.ReadAttachmentsAsync(
    disclosure.Url,
    cancellationToken);

        if (attachments.Count == 0)
        {
            throw new InvalidDataException(
                "No Excel portfolio attachment found.");
        }

        if (attachments.Count > 1)
        {
            var groupMembers = await GetFundGroupMembersAsync(
                parentCompanyId.Value,
                cancellationToken);

            var resolvedOwners = new HashSet<int>();
            var resolvedReports =
                new List<(FundGroupMember Owner, FundPortfolioReport Report)>();

            foreach (var attachment in attachments)
            {
                var attachmentReport =
                    await reader.ReadAttachmentAsync(
                        attachment,
                        cancellationToken);

                var owner = ResolveAttachmentOwner(
                    attachmentReport.Description,
                    attachmentReport.FileName,
                    groupMembers);

                if (owner is null)
                {
                    throw new InvalidDataException(
                        $"Fund owner could not be resolved. " +
                        $"FileName={attachmentReport.FileName}");
                }

                if (!resolvedOwners.Add(owner.CompanyId))
                {
                    throw new InvalidDataException(
                        $"Duplicate fund owner. " +
                        $"CompanyId={owner.CompanyId}");
                }
                resolvedReports.Add((
                    owner,
                    attachmentReport.Report));

                Console.WriteLine(
                    $"Fund: Owner resolved. " +
                    $"CompanyId={owner.CompanyId}, " +
                    $"Symbol={owner.Symbol}, " +
                    $"Positions={attachmentReport.Report.Positions.Count}");
            }

            foreach (var item in resolvedReports
                .OrderBy(x => x.Owner.CompanyId))
            {
                await ProcessReportAsync(
                    disclosure,
                    parentCompanyId.Value,
                    item.Owner.CompanyId,
                    item.Report,
                    isMultiAttachment: true,
                    cancellationToken: cancellationToken);
            }

            return;
        }

        var singleAttachmentReport =
            await reader.ReadAttachmentAsync(
                attachments[0],
                cancellationToken);

        var report = singleAttachmentReport.Report;

        await ProcessReportAsync(
            disclosure,
            parentCompanyId.Value,
            parentCompanyId,
            report,
            isMultiAttachment: false,
            cancellationToken);
    }

    private async Task ProcessReportAsync(
        Disclosure disclosure,
        int issuerCompanyId,
        int? parentCompanyId,
        FundPortfolioReport report,
        bool isMultiAttachment,
        CancellationToken cancellationToken)
    {
        if (!parentCompanyId.HasValue)
        {
            throw new ArgumentNullException(nameof(parentCompanyId));
        }

        long? previousTracingNo = null;

        if (disclosure.Title.Contains(
                "اصلاحیه", StringComparison.Ordinal))
        {
            previousTracingNo =
                await FindPreviousFundVersionAsync(
                    disclosure,
                    issuerCompanyId,
                    cancellationToken);

            Console.WriteLine(
                $"Fund revision: " +
                $"TracingNo={disclosure.TracingNo}, " +
                $"Existing={disclosure.PreviousVersionTracingNo}, " +
                $"Detected={previousTracingNo}");
        }
                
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
        var income = report.Income;
        bool canSaveIncome =
            income is
            {
                Status: "Success" or "TotalMismatch",
                Rows.Count: > 0} &&
            income.Rows.All(x =>
                x.RowSequence > 0 && (x.IncomeBasis is null or 1 or 2) &&
                !string.IsNullOrWhiteSpace(x.RawDescription) &&
                x.RawDescription.Length <= 512 &&
                (x.NoteReference is null || x.NoteReference.Length <= 100) &&
                Math.Abs(decimal.Round(x.IncomeAmountRial / 1_000_000m, 6, MidpointRounding.AwayFromZero)) < 10_000_000_000_000_000_000_000m &&
                Math.Abs(decimal.Round(x.IncomeWeightPercent ?? 0m, 10, MidpointRounding.AwayFromZero)) < 100_000_000m &&
                Math.Abs(decimal.Round(x.TotalAssetsWeightPercent ?? 0m, 10, MidpointRounding.AwayFromZero)) < 100_000_000m) &&
            income.Rows
            .Select(x => new { x.IncomeBasis, x.RowSequence })
            .Distinct()
            .Count() == income.Rows.Count;
        var ownerIdentity = await dbContext.CompanyMaster
            .AsNoTracking()
            .Where(x =>
                x.CompanyId == parentCompanyId.Value &&
                x.IsListed)
            .Select(x => new
               {
                  x.Symbol,
                x.CompanyName
               })
            .SingleOrDefaultAsync(cancellationToken);

        if (ownerIdentity is null ||
            string.IsNullOrWhiteSpace(ownerIdentity.Symbol))
        {
            throw new InvalidOperationException(
                $"Parent company symbol not found. " +
                $"CompanyId={parentCompanyId.Value}");
        }

        string ownerSymbol = ownerIdentity.Symbol;
        string ownerCompanyName = ownerIdentity.CompanyName;
        if (!canSaveIncome && logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning(
                "Fund income not saved. Symbol={Symbol}, TracingNo={TracingNo}, Period={Period}, " +
                "Status={Status}, Detail={Detail}, Sheets={Sheets}",
                disclosure.Symbol, disclosure.TracingNo, report.PeriodEndDate,
                income switch
                {
                    null => "MissingResult",
                    { Status: "Success" or "TotalMismatch" }
                    when !canSaveIncome => "InvalidStorageRows",
                    _ => income.Status
                },
                income?.Detail, income is null ? string.Empty : string.Join(" | ", income.AvailableSheets));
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
            metaTableId: isMultiAttachment ? parentCompanyId.Value : 0,
            metaTableCode: isMultiAttachment ? issuerCompanyId : 0,
            titleFa: disclosure.Title,
            titleEn: null,
            sourceType: PortfolioSourceType.FundPortfolio,
            auditStatus: PortfolioAuditStatus.None,
            reportSymbol: isMultiAttachment
               ? ownerSymbol
               : disclosure.Symbol,
            reportCompanyName: isMultiAttachment
               ? ownerCompanyName
               : disclosure.CompanyName,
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
            if (!disclosure.PreviousVersionTracingNo.HasValue &&
                 previousTracingNo.HasValue)
            {
                disclosure.AssignPreviousVersion(
                    previousTracingNo.Value);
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
                    x.SourceType == PortfolioSourceType.FundPortfolio &&
                    (
                      (x.MetaTableId == parentCompanyId.Value &&
                       x.MetaTableCode == issuerCompanyId) ||
                       (parentCompanyId.Value == issuerCompanyId &&
                        x.MetaTableId == 0 &&
                        x.MetaTableCode == 0)
                      )
                    )
                .ExecuteDeleteAsync(cancellationToken);

            dbContext.InvestmentPortfolioReportMetadata.Add(metadata);

            dbContext.InvestmentPortfolioPositions.AddRange(entities);

            int incomeRowsSaved = 0;

            if (canSaveIncome && income is not null)
            {
                var periodIncome = dbContext.FundMonthlyIncomes
                    .Where(x =>
                        x.CompanyId == parentCompanyId.Value &&
                        x.PeriodEndDate == report.PeriodEndDate);

                DateTime? publishDateTime = disclosure.PublishDateTime;

                foreach (var group in income.Rows.GroupBy(x => x.IncomeBasis))
                {
                    int? basis = group.Key;

                    var existingIncome = periodIncome
                        .Where(x => x.IncomeBasis == basis);

                    bool hasNewerIncome = await existingIncome.AnyAsync(x =>
                        (x.PublishDateTime.HasValue && publishDateTime == null) ||
                        x.PublishDateTime > publishDateTime ||
                        (x.PublishDateTime == publishDateTime &&
                         x.TracingNo > disclosure.TracingNo),
                        cancellationToken);

                    if (hasNewerIncome)
                    {
                        if (logger.IsEnabled(LogLevel.Information))
                        {
                            logger.LogInformation(
                                "Fund income skipped: newer income exists. " +
                                "Symbol={Symbol}, TracingNo={TracingNo}, " +
                                "Period={Period}, IncomeBasis={IncomeBasis}",
                                disclosure.Symbol,
                                disclosure.TracingNo,
                                report.PeriodEndDate,
                                basis);
                        }

                        continue;
                    }

                    var incomeEntities = group.Select(row =>
                        new FundMonthlyIncome(
                            parentCompanyId.Value,
                            disclosure.Id,
                            disclosure.TracingNo,
                            report.PeriodEndDate,
                            disclosure.PublishDateTime,
                            row.RowSequence,
                            row.RawDescription,
                            row.NoteReference,
                            row.IncomeAmountRial / 1_000_000m,
                            row.IncomeWeightPercent,
                            row.TotalAssetsWeightPercent,
                            row.IncomeBasis)).ToList();

                    await existingIncome.ExecuteDeleteAsync(cancellationToken);

                    dbContext.FundMonthlyIncomes.AddRange(incomeEntities);

                    incomeRowsSaved += incomeEntities.Count;
                }

                // Remove legacy unclassified rows of the same disclosure
                // only after successful replacement with classified rows.
                if (income.Rows.All(x => x.IncomeBasis.HasValue) &&
                    incomeRowsSaved == income.Rows.Count)
                {
                    await periodIncome
                        .Where(x =>
                            x.IncomeBasis == null &&
                            x.TracingNo == disclosure.TracingNo)
                        .ExecuteDeleteAsync(cancellationToken);
                }
            }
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

            string? holdingParentSymbol = await dbContext.CompanyMaster
    .AsNoTracking()
    .Where(x =>
        x.CompanyId == parentCompanyId.Value &&
        x.IsListed)
    .Select(x => x.Symbol)
    .SingleOrDefaultAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(holdingParentSymbol))
            {
                throw new InvalidOperationException(
                    $"Parent company symbol not found. " +
                    $"CompanyId={parentCompanyId.Value}");
            }

            holdingParentSymbol = NormalizeForMatch(holdingParentSymbol);

            bool hasHoldingHistory =
                await dbContext.InvestmentPortfolioHoldingPeriods
                    .AnyAsync(x =>
                        x.ParentSymbol == holdingParentSymbol,
                        cancellationToken);

            bool needsHoldingHistoryRebuild =
                !hasHoldingHistory &&
                await dbContext.InvestmentPortfolioPositions
                    .AnyAsync(x =>
                        x.ParentCompanyId == parentCompanyId.Value &&
                        x.SourceType == PortfolioSourceType.FundPortfolio &&
                        x.AssetType == null &&
                        x.ChildCompanyId.HasValue &&
                        x.EndingQuantity.HasValue &&
                        x.EndingQuantity.Value != 0m,
                        cancellationToken);

            bool holdingHistoryUpdated;

            if (needsHoldingHistoryRebuild)
            {
                int processedMonths =
                    await holdingHistoryRebuildService.RebuildLockedAsync(
                        parentCompanyId.Value,
                        cancellationToken);

                holdingHistoryUpdated = processedMonths > 0;

                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation(
                        "Fund holding history automatically rebuilt. " +
                        "CompanyId={CompanyId}, ProcessedMonths={ProcessedMonths}",
                        parentCompanyId.Value,
                        processedMonths);
                }
            }
            else
            {
                IReadOnlyList<InvestmentPortfolioPosition> previousPortfolio =
                    await portfolioProcessor.GetPreviousPortfolioAsync(
                        parentCompanyId.Value,
                        report.PeriodEndDate,
                        PortfolioSourceType.FundPortfolio,
                        cancellationToken);

                holdingHistoryUpdated =
                    await portfolioProcessor.TryApplyHoldingEntryExitAsync(
                        holdingParentSymbol,
                        previousPortfolio,
                        entities,
                        report.PeriodEndDate,
                        cancellationToken);
            }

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
            //////
            if (!canSaveIncome || income?.Status == "TotalMismatch")
            {
                string issueStatus = income switch
                {
                    null => "MissingResult",
                    { Status: "Success" or "TotalMismatch" }
                    when !canSaveIncome => "InvalidStorageRows",
                    _ => income.Status
                };

                string? detail = income?.Detail;

                string sheetNames = income is null
                    ? string.Empty
                    : string.Join(" | ", income.AvailableSheets);

                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"""
        UPDATE marketintelligence.FundIncomeExtractionIssues
            WITH (UPDLOCK, HOLDLOCK)
        SET
            CompanyId = {parentCompanyId.Value},
            PeriodEndDate = {report.PeriodEndDate},
            Status = {issueStatus},
            Detail = {detail},
            SheetNames = {sheetNames},
            LastAttemptAtUtc = SYSUTCDATETIME()
        WHERE TracingNo = {disclosure.TracingNo}
           AND CompanyId = {parentCompanyId.Value};

        IF @@ROWCOUNT = 0
        BEGIN
            INSERT INTO marketintelligence.FundIncomeExtractionIssues
            (
                TracingNo,
                CompanyId,
                PeriodEndDate,
                Status,
                Detail,
                SheetNames,
                LastAttemptAtUtc
            )
            VALUES
            (
                {disclosure.TracingNo},
                {parentCompanyId.Value},
                {report.PeriodEndDate},
                {issueStatus},
                {detail},
                {sheetNames},
                SYSUTCDATETIME()
            );
        END;
        """,
                    cancellationToken);
            }
            else
            {
                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"""
        DELETE FROM marketintelligence.FundIncomeExtractionIssues
        WHERE TracingNo = {disclosure.TracingNo}
           AND CompanyId = {parentCompanyId.Value};
        """,
                    cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            if (incomeRowsSaved > 0 && logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Fund income saved. Symbol={Symbol}, TracingNo={TracingNo}, Period={Period}, Rows={Rows}",
                    disclosure.Symbol, disclosure.TracingNo, report.PeriodEndDate, incomeRowsSaved);
            }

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
            name.StartsWith("مسکاتد", StringComparison.Ordinal) ||
            name.StartsWith("شمشطلا", StringComparison.Ordinal))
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