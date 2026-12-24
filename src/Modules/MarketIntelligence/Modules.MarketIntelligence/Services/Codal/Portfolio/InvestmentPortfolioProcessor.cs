using static FSH.Framework.BuildingBlocks.Shared.Globalization.PersianTextNormalizer;
using FSH.Framework.Shared.Utilities;
using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using FSH.Modules.MarketIntelligence.Services.Calculations;
using FSH.Modules.MarketIntelligence.Services.Codal.Processors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;
using FSH.Modules.MarketIntelligence.Services.PortfolioOwnership;

namespace FSH.Modules.MarketIntelligence.Services.Codal.Portfolio;

public sealed class InvestmentPortfolioProcessor(
    InvestmentPortfolioReader reader,
    MarketIntelligenceDbContext dbContext,
    ILogger<InvestmentPortfolioProcessor> logger,
    IPortfolioChildCompanyResolver childCompanyResolver,
    CalculationChangeService calculationChangeService,
    PortfolioOwnershipMonthlyRebuildService ownershipRebuildService)
    : ICodalDisclosureProcessor
{
    public bool CanProcess(Disclosure disclosure)
    {
        ArgumentNullException.ThrowIfNull(disclosure);

        return disclosure.Rt == 2 &&
               disclosure.Let is 58 or 6;
    }
    /// <summary>
    ///  متد دو ورژن با پارامترهای نختلف دارد
    /// </summary>
    /// <param name="disclosure"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task ProcessAsync(
    Disclosure disclosure,
    CancellationToken cancellationToken = default)
    {
        await ProcessInternalAsync(
            disclosure,
            updateHoldingPeriods: true,
            cancellationToken);
    }
    public async Task ProcessBackfillAsync(
        Disclosure disclosure,
        CancellationToken cancellationToken = default)
    {
        await ProcessInternalAsync(
            disclosure,
            updateHoldingPeriods: false,
            cancellationToken);
    }
    private async Task ProcessInternalAsync(
    Disclosure disclosure,
    bool updateHoldingPeriods,
    CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(disclosure);

        if (!CanProcess(disclosure) ||
            string.IsNullOrWhiteSpace(disclosure.Url))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(disclosure.Symbol))
        {
            throw new InvalidOperationException(
                $"Disclosure {disclosure.TracingNo} has no symbol.");
        }


        bool hasProcessedCorrection =
            await (
                from correction in dbContext.Disclosures.AsNoTracking()
                join metadata in dbContext.InvestmentPortfolioReportMetadata.AsNoTracking()
                    on correction.Id equals metadata.DisclosureId
                where correction.PreviousVersionTracingNo == disclosure.TracingNo
                      && correction.PublishDateTime > disclosure.PublishDateTime
                select correction.Id
            )
            .AnyAsync(cancellationToken);


        if (hasProcessedCorrection)
        {
            if (!disclosure.PreviousVersionTracingNo.HasValue)
            {
                var supersededSheets =
                    await reader.ReadAsync(disclosure.Url, cancellationToken);

                long[] previousVersionNumbers = supersededSheets
                    .Select(x => x.Metadata.PreviousVersionTracingNo)
                    .Where(x => x.HasValue)
                    .Select(x => x!.Value)
                    .Distinct()
                    .ToArray();

                if (previousVersionNumbers.Length > 1)
                {
                    throw new InvalidOperationException(
                        $"Conflicting previous versions. TracingNo={disclosure.TracingNo}");
                }

                if (previousVersionNumbers.Length == 1)
                {
                    long resolvedPreviousTracingNo = previousVersionNumbers[0];

                    Disclosure? previousDisclosure =
                        await dbContext.Disclosures.AsNoTracking()
                            .FirstOrDefaultAsync(
                                x => x.TracingNo == resolvedPreviousTracingNo,
                                cancellationToken);

                    if (previousDisclosure is null ||
                        previousDisclosure.Let != disclosure.Let ||
                        NormalizeForMatch(previousDisclosure.Symbol) !=
                            NormalizeForMatch(disclosure.Symbol) ||
                        !previousDisclosure.PublishDateTime.HasValue ||
                        !disclosure.PublishDateTime.HasValue ||
                        previousDisclosure.PublishDateTime.Value >=
                            disclosure.PublishDateTime.Value)
                    {
                        throw new InvalidOperationException(
                            $"Invalid previous disclosure. " +
                            $"TracingNo={disclosure.TracingNo}, " +
                            $"PreviousTracingNo={resolvedPreviousTracingNo}");
                    }

                    disclosure.AssignPreviousVersion(resolvedPreviousTracingNo);

                    await dbContext.SaveChangesAsync(cancellationToken);
                    if (logger.IsEnabled(LogLevel.Information))
                        logger.LogInformation(
                        "Superseded disclosure previous version saved. " +
                        "TracingNo={TracingNo}, PreviousTracingNo={PreviousTracingNo}",
                        disclosure.TracingNo,
                        resolvedPreviousTracingNo);
                }
            }
            if (logger.IsEnabled(LogLevel.Information))
                logger.LogInformation(
                "Skipping superseded portfolio disclosure. TracingNo={TracingNo}",
                disclosure.TracingNo);

            return;
        }



        string parentFSortSymbol = NormalizeForMatch(disclosure.Symbol);

        int? parentCompanyId =
            await dbContext.CompanyMaster
                .Where(x =>
                    x.IsListed &&
                    x.FSortSymbol == parentFSortSymbol)
                .Select(x => (int?)x.CompanyId)
                .FirstOrDefaultAsync(cancellationToken);

        if (parentCompanyId is null)
        {
            return;
        }

        IReadOnlyList<InvestmentPortfolioSheetData> sheets =
            await reader.ReadAsync(
                disclosure.Url,
                cancellationToken);
        bool hasPortfolioSheet = sheets.Any(x => x.Metadata.MetaTableCode is 1470 or 1471);

        if (!hasPortfolioSheet)
        {
            return;
        }
        string? periodEndDate =
            sheets
                .Select(x => x.PeriodEndDate)
                .FirstOrDefault(x =>
                    !string.IsNullOrWhiteSpace(x));

        if (string.IsNullOrWhiteSpace(periodEndDate))
        {
            return;
        }
        PortfolioSourceType sourceType = disclosure.Let == 6
        ? PortfolioSourceType.FinancialStatement
        : PortfolioSourceType.MonthlyActivity;

        string? reportSymbol =
            sheets
                .Select(x => x.Metadata.ReportSymbol)
                .FirstOrDefault(x =>
                    !string.IsNullOrWhiteSpace(x));

        if (!string.IsNullOrWhiteSpace(reportSymbol) &&
            !string.Equals(NormalizeForMatch(reportSymbol),
                           NormalizeForMatch(disclosure.Symbol),
                           StringComparison.Ordinal))
        {
            if (!updateHoldingPeriods)
            {
                bool hasStoredPortfolio =
                    await dbContext.InvestmentPortfolioPositions
                        .AnyAsync(
                            x => x.DisclosureId == disclosure.Id,
                            cancellationToken)
                    ||
                    await dbContext.InvestmentPortfolioReportMetadata
                        .AnyAsync(
                            x => x.DisclosureId == disclosure.Id,
                            cancellationToken);

                if (hasStoredPortfolio)
                {
                    throw new InvalidOperationException(
                        $"Backfill portfolio symbol mismatch. " +
                        $"Existing data preserved. " +
                        $"TracingNo={disclosure.TracingNo}, " +
                        $"DisclosureSymbol={disclosure.Symbol}, " +
                        $"ReportSymbol={reportSymbol}");
                }

                return;
            }
            int deletedPositions =
                await dbContext.InvestmentPortfolioPositions
                    .Where(x => x.DisclosureId == disclosure.Id)
                    .ExecuteDeleteAsync(cancellationToken);

            int deletedMetadata =
                await dbContext.InvestmentPortfolioReportMetadata
                    .Where(x => x.DisclosureId == disclosure.Id)
                    .ExecuteDeleteAsync(cancellationToken);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Portfolio report belongs to a different report symbol." +
                    "TracingNo: {TracingNo}, DisclosureSymbol: {DisclosureSymbol}, " +
                    "ReportSymbol: {ReportSymbol}, DeletedPositions: {DeletedPositions}, " +
                    "DeletedMetadata: {DeletedMetadata}",
                    disclosure.TracingNo,
                    disclosure.Symbol,
                    reportSymbol,
                    deletedPositions,
                    deletedMetadata);
            }

            return;
        }

        PortfolioAuditStatus auditStatus = PortfolioAuditStatus.None;

        if (disclosure.Title?.Contains("حسابرسی نشده", StringComparison.Ordinal) == true)
        {
            auditStatus = PortfolioAuditStatus.Unaudited;
        }
        else if (disclosure.Title?.Contains("حسابرسی شده", StringComparison.Ordinal) == true)
        {
            auditStatus = PortfolioAuditStatus.Audited;
        }
        else if (sheets.Any(x => x.Metadata.MetaTableId is 1507 or 1508))
        {
            auditStatus = PortfolioAuditStatus.Unaudited;
        }
        else if (sheets.Any(x => x.Metadata.MetaTableId is 1529 or 1530))
        {
            auditStatus = PortfolioAuditStatus.Audited;
        }
        //
        // تست صورت مالی جدید پروسس نشده در کدال
        //
        if (sourceType == PortfolioSourceType.FinancialStatement && auditStatus == PortfolioAuditStatus.None)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(
                    "Portfolio audit status could not be resolved. " +
                    "TracingNo: {TracingNo}, Symbol: {Symbol}",
                    disclosure.TracingNo,
                    disclosure.Symbol);
            }

            return;
        }

        ///////////////////////////////////////////
        List<InvestmentPortfolioReportMetadata> existingMetadata = 
            await dbContext.InvestmentPortfolioReportMetadata
                           .Where(x => x.TracingNo == disclosure.TracingNo)
                           .ToListAsync(cancellationToken);

        foreach (CodalDatasourceMetadata metadata in
                 sheets.Select(sheet => sheet.Metadata))
        {
            InvestmentPortfolioReportMetadata? existingReportMetadata =
                existingMetadata.FirstOrDefault(x =>
                       x.SheetCode == metadata.SheetCode &&
                       x.MetaTableId == metadata.MetaTableId &&
                       x.MetaTableCode == metadata.MetaTableCode);

            if (existingReportMetadata is not null)
            {
                existingReportMetadata.UpdateReportHeader(
                    metadata.ReportSymbol,
                    metadata.ReportCompanyName,
                    metadata.RegisteredCapital,
                    metadata.UnauthorizedCapital);

                continue;
            }

            dbContext.InvestmentPortfolioReportMetadata.Add(
                new InvestmentPortfolioReportMetadata(
                disclosure.Id,
                disclosure.TracingNo,
                metadata.PeriodEndToDate,
                metadata.YearEndToDate,
                metadata.Period,
                metadata.Type,
                metadata.SheetCode,
                metadata.MetaTableId,
                metadata.MetaTableCode,
                metadata.TitleFa,
                metadata.TitleEn,
                sourceType,
                auditStatus,
                metadata.ReportSymbol,
                metadata.ReportCompanyName,
                metadata.RegisteredCapital,
                metadata.UnauthorizedCapital));
        }
        //////////////////////////////////////////
       
        var entities = new List<InvestmentPortfolioPosition>();

        foreach (InvestmentPortfolioSheetData sheet in sheets)
        {
            IReadOnlyList<InvestmentPortfolioPositionData> positions =
                sheet.IsListed
                    ? MapListedRows(sheet.Rows)
                    : MapUnlistedRows(sheet.Rows);


            foreach (InvestmentPortfolioPositionData position in positions)
            {
                try
                {
                    PortfolioChildCompanyResolution resolution =
                        await childCompanyResolver
                            .ResolveAsync(
                                position.CompanyName,
                                position.IsListed,
                                cancellationToken)
                            .ConfigureAwait(false);

                    entities.Add(
                        new InvestmentPortfolioPosition(
                            parentCompanyId: parentCompanyId.Value,
                            childCompanyId: resolution.CompanyId,
                            rawCompanyName: position.CompanyName,
                            fSortName: resolution.FSortName,
                            periodEndDate: periodEndDate,
                            sourceType: sourceType,
                            auditStatus: auditStatus,
                            isListed: resolution.IsListed,
                            rowSequence: position.RowSequence,
                            capital: ParseDecimal(position.Capital),
                            nominalValue: ParseDecimal(position.NominalValue),
                            beginningQuantity: ParseDecimal(position.BeginningQuantity),
                            beginningCost: ParseDecimal(position.BeginningCost),
                            beginningMarketValue: ParseDecimal(position.BeginningMarketValue),
                            changeQuantity: ParseDecimal(position.ChangeQuantity),
                            changeCost: ParseDecimal(position.ChangeCost),
                            changeMarketValue: ParseDecimal(position.ChangeMarketValue),
                            ownershipPercent: ParseDecimal(position.OwnershipPercent),
                            endingQuantity: ParseDecimal(position.EndingQuantity),
                            endingCost: ParseDecimal(position.EndingCost),
                            endingMarketValue: ParseDecimal(position.EndingMarketValue),
                            endingCostPerShare: ParseDecimal(position.EndingCostPerShare),
                            endingMarketPrice: ParseDecimal(position.EndingMarketPrice),
                            increaseDecrease: ParseDecimal(position.IncreaseDecrease),
                            notes: position.Notes,
                            disclosureId: disclosure.Id,
                            tracingNo: disclosure.TracingNo,
                            publishDateTime: disclosure.PublishDateTime));
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        $"ResolveAsync failed. " +
                        $"CompanyName='{position.CompanyName}', " +
                        $"IsListed={position.IsListed}",
                        ex);
                }
            }
        }

        List<InvestmentPortfolioPosition> existing = 
            await dbContext.InvestmentPortfolioPositions
               .Where(x => x.ParentCompanyId == parentCompanyId.Value &&
                   (x.DisclosureId == disclosure.Id ||
                   (x.PeriodEndDate == periodEndDate &&
                    x.SourceType == sourceType &&
                    x.AuditStatus == auditStatus)))
               .ToListAsync(cancellationToken);

        DateTime? latestExistingPublishDateTime = existing.Count > 0
                     ? existing.Max(x => x.PublishDateTime)
                     : null;
         
        if (latestExistingPublishDateTime.HasValue &&
            (!disclosure.PublishDateTime.HasValue ||
             disclosure.PublishDateTime.Value < latestExistingPublishDateTime.Value))
        {
            return;
        }

        long[] previousVersionTracingNos = sheets
            .Select(x => x.Metadata.PreviousVersionTracingNo)
            .Where(x => x.HasValue)
            .Select(x => x!.Value)
            .Distinct()
            .ToArray();

        if (previousVersionTracingNos.Length > 1)
        {
            throw new InvalidOperationException(
                $"Conflicting previous versions. TracingNo={disclosure.TracingNo}");
        }

        if (previousVersionTracingNos.Length == 1)
        {
            long previousTracingNo = previousVersionTracingNos[0];

            if (disclosure.PreviousVersionTracingNo.HasValue &&
                disclosure.PreviousVersionTracingNo.Value != previousTracingNo)
            {
                throw new InvalidOperationException(
                    $"Previous version mismatch. TracingNo={disclosure.TracingNo}");
            }

            disclosure.AssignPreviousVersion(previousTracingNo);
        }
        if (!updateHoldingPeriods &&
            entities.Count == 0 &&
            existing.Count > 0)
        {
            throw new InvalidOperationException(
                $"Backfill returned no portfolio positions. " +
                $"Existing positions preserved. " +
                $"TracingNo={disclosure.TracingNo}, " +
                $"Period={periodEndDate}");
        }
        dbContext.InvestmentPortfolioPositions.RemoveRange(existing);

        await dbContext.InvestmentPortfolioPositions
            .AddRangeAsync(
                entities,
                cancellationToken);        
        if (disclosure.PreviousVersionTracingNo is long supersededTracingNo)
        {
            // Validate the previous disclosure before modifying data.
            Disclosure? previousDisclosure = await dbContext.Disclosures
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.TracingNo == supersededTracingNo,
                    cancellationToken);

            if (previousDisclosure is null ||
                previousDisclosure.Let != disclosure.Let ||
                NormalizeForMatch(previousDisclosure.Symbol) != parentFSortSymbol ||
                !previousDisclosure.PublishDateTime.HasValue ||
                !disclosure.PublishDateTime.HasValue ||
                previousDisclosure.PublishDateTime.Value >=
                    disclosure.PublishDateTime.Value)
            {
                throw new System.IO.InvalidDataException(
                    $"Invalid portfolio correction relationship. " +
                    $"TracingNo={disclosure.TracingNo}, " +
                    $"PreviousTracingNo={supersededTracingNo}");
            }

            if (entities.Count == 0)
            {
                throw new System.IO.InvalidDataException(
                    $"Correction has no portfolio positions. " +
                    $"TracingNo={disclosure.TracingNo}");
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

                // 1. Save the correction first.
                await dbContext.SaveChangesAsync(cancellationToken);

                // 2. Verify that the correction positions are persisted.
                int savedPositions = await dbContext.InvestmentPortfolioPositions
                    .AsNoTracking()
                    .CountAsync(
                        x => x.DisclosureId == disclosure.Id,
                        cancellationToken);

                if (savedPositions != entities.Count)
                {
                    throw new InvalidOperationException(
                        $"Correction positions were not fully saved. " +
                        $"TracingNo={disclosure.TracingNo}, " +
                        $"Expected={entities.Count}, Actual={savedPositions}");
                }

                // 3. Delete the superseded positions by TracingNo.

                var obsoleteTracingNos = new List<long>();

                var visitedTracingNos = new HashSet<long>
                {
                    disclosure.TracingNo
                };

                long? tracingNoToCheck = supersededTracingNo;
                DateTime? newerPublishDateTime = disclosure.PublishDateTime;

                while (tracingNoToCheck is long tracingNo)
                {
                    if (!visitedTracingNos.Add(tracingNo))
                    {
                        throw new InvalidOperationException(
                            $"Circular correction chain. TracingNo={tracingNo}");
                    }

                    Disclosure? previousVersion = await dbContext.Disclosures
                        .AsNoTracking()
                        .FirstOrDefaultAsync(
                            x => x.TracingNo == tracingNo,
                            cancellationToken);

                    if (previousVersion is null ||
                        previousVersion.Let != disclosure.Let ||
                        NormalizeForMatch(previousVersion.Symbol) != parentFSortSymbol ||
                        !previousVersion.PublishDateTime.HasValue ||
                        !newerPublishDateTime.HasValue ||
                        previousVersion.PublishDateTime.Value >= newerPublishDateTime.Value)
                    {
                        throw new InvalidOperationException(
                            $"Invalid correction chain. TracingNo={tracingNo}");
                    }

                    obsoleteTracingNos.Add(tracingNo);

                    newerPublishDateTime = previousVersion.PublishDateTime;
                    tracingNoToCheck = previousVersion.PreviousVersionTracingNo;
                }

                int deletedPositions = await dbContext.InvestmentPortfolioPositions
                    .Where(x =>
                        x.ParentCompanyId == parentCompanyId.Value &&
                        x.SourceType == sourceType &&
                        obsoleteTracingNos.Contains(x.TracingNo))
                    .ExecuteDeleteAsync(cancellationToken);

                // 4. Recalculate the current period after deletion.
                if (updateHoldingPeriods &&
                   (sourceType == PortfolioSourceType.MonthlyActivity ||
                   sourceType == PortfolioSourceType.FundPortfolio))
                {
                    IReadOnlyList<InvestmentPortfolioPosition> previousPortfolio =
                        await GetPreviousPortfolioAsync(
                            parentCompanyId.Value,
                            periodEndDate,
                            sourceType,
                            cancellationToken);

                    bool holdingHistoryUpdated =
                       await TryApplyHoldingEntryExitAsync(
                           disclosure.Symbol,
                           previousPortfolio,
                           entities,
                           periodEndDate,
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
                }

                // 5. Both operations succeed or both roll back.
                await transaction.CommitAsync(cancellationToken);
                if (logger.IsEnabled(LogLevel.Information))
                    logger.LogInformation(
                    "Portfolio correction committed. " +
                    "TracingNo={TracingNo}, PreviousTracingNo={PreviousTracingNo}, " +
                    "SavedPositions={SavedPositions}, DeletedPositions={DeletedPositions}",
                    disclosure.TracingNo,
                    supersededTracingNo,
                    savedPositions,
                    deletedPositions);
            });
        }
        else if (updateHoldingPeriods &&
                 sourceType == PortfolioSourceType.MonthlyActivity)
        {
            // Existing normal incremental behavior: unchanged.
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

                IReadOnlyList<InvestmentPortfolioPosition> previousPortfolio =
                    await GetPreviousPortfolioAsync(
                        parentCompanyId.Value,
                        periodEndDate,
                        sourceType,
                        cancellationToken);

                await TryApplyHoldingEntryExitAsync(
                    disclosure.Symbol,
                    previousPortfolio,
                    entities,
                    periodEndDate,
                    cancellationToken);

                await dbContext.SaveChangesAsync(cancellationToken);
                
                await calculationChangeService.MarkChangedAsync(
                    parentCompanyId.Value,
                    "PortfolioValuation",
                    cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            });
        }
        else
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }


        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Investment portfolio saved. " +
                "ParentCompanyId: {ParentCompanyId}, " +
                "Symbol: {Symbol}, " +
                "Period: {Period}, " +
                "TracingNo: {TracingNo}, " +
                "Positions: {PositionCount}",
                parentCompanyId.Value,
                disclosure.Symbol,
                periodEndDate,
                disclosure.TracingNo,
                entities.Count);
        }
    }

    internal static IReadOnlyList<InvestmentPortfolioPositionData> MapListedRows(
        IReadOnlyList<CodalTableRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var result =
            new List<InvestmentPortfolioPositionData>();

        foreach (CodalTableRow row in rows)
        {
            if (!IsDataRow(row))
            {
                continue;
            }

            string? beginningQuantity =
                GetValue(row, 4);

            string? changeQuantity =
                GetValue(row, 7);

            var position = new InvestmentPortfolioPositionData(
                    RowSequence: row.RowSequence,
                    IsListed: true,
                    CompanyName: GetValue(row, 1)!,
                    Capital: GetValue(row, 2),
                    NominalValue: GetValue(row, 3),
                    BeginningQuantity: beginningQuantity,
                    BeginningCost: GetValue(row, 5),
                    BeginningMarketValue: GetValue(row, 6),
                    ChangeQuantity: changeQuantity,
                    ChangeCost: GetValue(row, 8),
                    ChangeMarketValue: GetValue(row, 9),
                    OwnershipPercent: GetValue(row, 10),
                    EndingQuantity: AddNumericValues(beginningQuantity, changeQuantity),
                    EndingCost: GetValue(row, 11),
                    EndingMarketValue: GetValue(row, 12),
                    EndingCostPerShare: GetValue(row, 13),
                    EndingMarketPrice: GetValue(row, 14),
                    IncreaseDecrease: GetValue(row, 15),
                    Notes: null);

            if (IsZeroPosition(position))
            {
                continue;
            }

            result.Add(position);
        }

        return result;
    }

    internal static IReadOnlyList<InvestmentPortfolioPositionData> MapUnlistedRows(
        IReadOnlyList<CodalTableRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var result =
            new List<InvestmentPortfolioPositionData>();

        foreach (CodalTableRow row in rows)
        {
            if (!IsDataRow(row))
            {
                continue;
            }

            string? beginningQuantity =
                GetValue(row, 4);

            string? changeQuantity =
                GetValue(row, 6);

            var position = new InvestmentPortfolioPositionData(
                    RowSequence: row.RowSequence,
                    IsListed: false,
                    CompanyName: GetValue(row, 1)!,
                    Capital: GetValue(row, 2),
                    NominalValue: GetValue(row, 3),
                    BeginningQuantity: beginningQuantity,
                    BeginningCost: GetValue(row, 5),
                    BeginningMarketValue: null,
                    ChangeQuantity: changeQuantity,
                    ChangeCost: GetValue(row, 7),
                    ChangeMarketValue: null,
                    OwnershipPercent: GetValue(row, 8),
                    EndingQuantity: AddNumericValues(beginningQuantity, changeQuantity),
                    EndingCost: GetValue(row, 9),
                    EndingMarketValue: null,
                    EndingCostPerShare: GetValue(row, 10),
                    EndingMarketPrice: null,
                    IncreaseDecrease: null,
                    Notes: GetValue(row, 11));

            if (IsZeroPosition(position))
            {
                continue;
            }

            result.Add(position);
        }

        return result;
    }

    private static bool IsDataRow(
        CodalTableRow row)
    {
        string? companyName = GetValue(row, 1);

        if (string.IsNullOrWhiteSpace(companyName))
        {
            return false;
        }

        string trimmedName = companyName.Trim();

        if (string.Equals(trimmedName, "جمع", StringComparison.Ordinal) ||
                          trimmedName.StartsWith("جمع ", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (KeyValuePair<int, string?> value in row.Values)
        {
            if (value.Key <= 1 || string.IsNullOrWhiteSpace(value.Value))
            {
                continue;
            }

            string normalized = NormalizeNumeric(value.Value);

            if (decimal.TryParse(
                    normalized,
                    NumberStyles.Number |
                    NumberStyles.AllowLeadingSign |
                    NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out _))
            {
                return true;
            }
        }

        return false;
    }

    private static string? GetValue(
        CodalTableRow row,
        int columnSequence)
    {
        return row.Values.TryGetValue(
            columnSequence,
            out string? value)
                ? value
                : null;
    }

    private static string? AddNumericValues(
        string? first,
        string? second)
    {
        if (string.IsNullOrWhiteSpace(first) &&
            string.IsNullOrWhiteSpace(second))
        {
            return null;
        }

        decimal result =
            ParseDecimal(first) +
            ParseDecimal(second);

        return result.ToString(
            CultureInfo.InvariantCulture);
    }

    private static decimal ParseDecimal(
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return 0m;
        }

        string normalized =
            NormalizeNumeric(value);

        if (!decimal.TryParse(
                normalized,
                NumberStyles.Number |
                NumberStyles.AllowLeadingSign |
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out decimal result))
        {
            throw new FormatException(
                $"Invalid portfolio numeric value '{value}'.");
        }

        return result;
    }

    

    private static string NormalizeNumeric(
        string value)
    {
        return value
            .Trim()
            .Replace("٬", string.Empty, StringComparison.Ordinal)
            .Replace(",", string.Empty, StringComparison.Ordinal)
            .Replace("٫", ".", StringComparison.Ordinal)
            .Replace("−", "-", StringComparison.Ordinal)
            .Replace('۰', '0')
            .Replace('۱', '1')
            .Replace('۲', '2')
            .Replace('۳', '3')
            .Replace('۴', '4')
            .Replace('۵', '5')
            .Replace('۶', '6')
            .Replace('۷', '7')
            .Replace('۸', '8')
            .Replace('۹', '9')
            .Replace('٠', '0')
            .Replace('١', '1')
            .Replace('٢', '2')
            .Replace('٣', '3')
            .Replace('٤', '4')
            .Replace('٥', '5')
            .Replace('٦', '6')
            .Replace('٧', '7')
            .Replace('٨', '8')
            .Replace('٩', '9');
    }
    private static bool IsZeroPosition(InvestmentPortfolioPositionData position)
    {
        return
            ParseDecimal(position.BeginningQuantity) == 0m &&
            ParseDecimal(position.BeginningCost) == 0m &&
            ParseDecimal(position.BeginningMarketValue) == 0m &&
            ParseDecimal(position.ChangeQuantity) == 0m &&
            ParseDecimal(position.ChangeCost) == 0m &&
            ParseDecimal(position.ChangeMarketValue) == 0m &&
            ParseDecimal(position.OwnershipPercent) == 0m &&
            ParseDecimal(position.EndingQuantity) == 0m &&
            ParseDecimal(position.EndingCost) == 0m &&
            ParseDecimal(position.EndingMarketValue) == 0m &&
            ParseDecimal(position.EndingCostPerShare) == 0m &&
            ParseDecimal(position.EndingMarketPrice) == 0m &&
            ParseDecimal(position.IncreaseDecrease) == 0m;
    }
    internal async Task<IReadOnlyList<InvestmentPortfolioPosition>>
    GetPreviousPortfolioAsync(
        int parentCompanyId,
        string currentPeriodEndDate,
        PortfolioSourceType sourceType,
        CancellationToken cancellationToken)
    {
        List<string> periods =
            await dbContext.InvestmentPortfolioPositions
                .AsNoTracking()
                .Where(x =>
                    x.ParentCompanyId == parentCompanyId &&
                    x.SourceType == sourceType)
                .Select(x => x.PeriodEndDate)
                .Distinct()
                .ToListAsync(cancellationToken);

        string? previousPeriodEndDate =
            periods
                .Where(x =>
                    string.CompareOrdinal(
                        x,
                        currentPeriodEndDate) < 0)
                .OrderByDescending(
                    x => x,
                    StringComparer.Ordinal)
                .FirstOrDefault();

        if (previousPeriodEndDate is null)
        {
            return [];
        }

        return await dbContext.InvestmentPortfolioPositions
            .AsNoTracking()
            .Where(x =>
                x.ParentCompanyId == parentCompanyId &&
                x.SourceType == sourceType &&
                x.PeriodEndDate == previousPeriodEndDate)
            .ToListAsync(cancellationToken);
    }
    internal async Task<bool> TryApplyHoldingEntryExitAsync(
    string parentSymbol,
    IReadOnlyList<InvestmentPortfolioPosition> previousPortfolio,
    IReadOnlyList<InvestmentPortfolioPosition> currentPortfolio,
    string currentPeriodEndDate,
    CancellationToken cancellationToken)
    {
        var unresolvedPosition = previousPortfolio
            .Concat(currentPortfolio)
            .FirstOrDefault(x =>
               x.SourceType != PortfolioSourceType.FundPortfolio &&
               x.AssetType == null &&
               !x.ChildCompanyId.HasValue &&
               x.EndingQuantity.HasValue &&
               x.EndingQuantity.Value != 0m &&
               !PortfolioChildCompanyResolver.IsExcludedPortfolioName(x.RawCompanyName));

        if (unresolvedPosition is not null)
        {
            if (logger.IsEnabled(LogLevel.Warning))
                logger.LogWarning(
                    "Holding history deferred. " +
                    "Symbol={Symbol}, CompanyName={CompanyName}, " +
                    "Period={Period}, Reason=MissingChildCompanyId",
                    parentSymbol,
                    unresolvedPosition.RawCompanyName,
                    unresolvedPosition.PeriodEndDate);

            return false;
        }

        await ApplyHoldingEntryExitAsync(
            parentSymbol,
            previousPortfolio,
            currentPortfolio,
            currentPeriodEndDate,
            cancellationToken);

        return true;
    }

    internal async Task ApplyHoldingEntryExitAsync(
    string parentSymbol,
    IReadOnlyList<InvestmentPortfolioPosition> previousPortfolio,
    IReadOnlyList<InvestmentPortfolioPosition> currentPortfolio,
    string currentPeriodEndDate,
    CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parentSymbol);
        ArgumentException.ThrowIfNullOrWhiteSpace(currentPeriodEndDate);

        string normalizedParentSymbol = NormalizeForMatch(parentSymbol);

        int[] childCompanyIds = previousPortfolio
            .Concat(currentPortfolio)
            .Where(x =>
                   x.AssetType == null &&
                   x.ChildCompanyId.HasValue)
            .Select(x => x.ChildCompanyId!.Value)
            .Distinct()
            .ToArray();

        List<PortfolioHoldingAsset> holdingAssets =
            await dbContext.PortfolioHoldingAssets
                .AsNoTracking()
                .Where(x =>
                    (x.ListedCompanyId.HasValue &&
                     childCompanyIds.Contains(x.ListedCompanyId.Value)) ||
                    (x.UnlistedCompanyId.HasValue &&
                     childCompanyIds.Contains(x.UnlistedCompanyId.Value)))
                .ToListAsync(cancellationToken);

        Dictionary<int, int> listedAssetLookup = [];
        Dictionary<int, int> unlistedAssetLookup = [];

        foreach (PortfolioHoldingAsset asset in holdingAssets)
        {
            if (asset.ListedCompanyId.HasValue)
            {
                listedAssetLookup.Add(
                    asset.ListedCompanyId.Value,
                    asset.Id);
            }

            if (asset.UnlistedCompanyId.HasValue)
            {
                unlistedAssetLookup.Add(
                    asset.UnlistedCompanyId.Value,
                    asset.Id);
            }
        }

        int GetHoldingAssetId(InvestmentPortfolioPosition position)
        {
            if (!position.ChildCompanyId.HasValue)
            {
                throw new InvalidOperationException(
                    $"ChildCompanyId is missing. " +
                    $"ParentSymbol={normalizedParentSymbol}, " +
                    $"RawCompanyName={position.RawCompanyName}, " +
                    $"PeriodEndDate={position.PeriodEndDate}");
            }

            int childCompanyId = position.ChildCompanyId.Value;

            bool hasListedAsset =
                listedAssetLookup.TryGetValue(
                    childCompanyId,
                    out int listedAssetId);

            bool hasUnlistedAsset =
                unlistedAssetLookup.TryGetValue(
                    childCompanyId,
                    out int unlistedAssetId);

            if (hasListedAsset &&
                hasUnlistedAsset &&
                listedAssetId != unlistedAssetId)
            {
                throw new InvalidOperationException(
                    $"Ambiguous HoldingAsset identity. " +
                    $"ChildCompanyId={childCompanyId}, " +
                    $"ListedAssetId={listedAssetId}, " +
                    $"UnlistedAssetId={unlistedAssetId}, " +
                    $"RawCompanyName={position.RawCompanyName}, " +
                    $"PeriodEndDate={position.PeriodEndDate}");
            }

            if (hasListedAsset)
            {
                return listedAssetId;
            }

            if (hasUnlistedAsset)
            {
                return unlistedAssetId;
            }

            throw new InvalidOperationException(
                $"HoldingAsset not found. " +
                $"ParentSymbol={normalizedParentSymbol}, " +
                $"ChildCompanyId={childCompanyId}, " +
                $"RawCompanyName={position.RawCompanyName}, " +
                $"IsListed={position.IsListed}, " +
                $"PeriodEndDate={position.PeriodEndDate}");
        }


        Dictionary<int, decimal> BuildBalances(
            IReadOnlyList<InvestmentPortfolioPosition> portfolio)
        {
            List<(int HoldingAssetId, decimal Quantity)> rows = [];

            foreach (InvestmentPortfolioPosition position in portfolio)
            {
                if (position.AssetType.HasValue)
                {
                    continue;
                }
                if (PortfolioChildCompanyResolver.IsExcludedPortfolioName(
                        position.RawCompanyName))
                {
                    continue;
                }

                if (position.SourceType == PortfolioSourceType.FundPortfolio &&
                    !position.ChildCompanyId.HasValue)
                {
                    if (position.EndingQuantity != 0m &&
                        logger.IsEnabled(LogLevel.Warning))
                    {
                        logger.LogWarning(
                            "Unresolved fund position skipped in holding history. " +
                            "ParentSymbol={ParentSymbol}, " +
                            "RawCompanyName={RawCompanyName}, " +
                            "PeriodEndDate={PeriodEndDate}",
                            normalizedParentSymbol,
                            position.RawCompanyName,
                            position.PeriodEndDate);
                    }

                    continue;
                }
                if (!position.EndingQuantity.HasValue)
                {
                    throw new InvalidOperationException(
                        $"EndingQuantity is null. " +
                        $"ParentSymbol={normalizedParentSymbol}, " +
                        $"ChildCompanyId={position.ChildCompanyId}, " +
                        $"PeriodEndDate={position.PeriodEndDate}");
                }

                if (position.EndingQuantity.Value == 0m)
                {
                    continue;
                }

                if (!position.ChildCompanyId.HasValue)
                {
                    throw new InvalidOperationException(
                        $"ChildCompanyId is missing. " +
                        $"ParentSymbol={normalizedParentSymbol}, " +
                        $"RawCompanyName={position.RawCompanyName}, " +
                        $"PeriodEndDate={position.PeriodEndDate}");
                }
                int holdingAssetId = GetHoldingAssetId(position);
                rows.Add((
                    holdingAssetId,
                    position.EndingQuantity.Value));
            }

            return rows
                .GroupBy(x => x.HoldingAssetId)
                .ToDictionary(
                    g => g.Key,
                    g => Math.Max(0m, g.Sum(x => x.Quantity)));
        }
        Dictionary<int, decimal> previousBalances =
            BuildBalances(previousPortfolio);

        Dictionary<int, decimal> currentBalances =
            BuildBalances(currentPortfolio);

        List<InvestmentPortfolioHoldingPeriod> existingChanges =
            await dbContext.InvestmentPortfolioHoldingPeriods
                .Where(x =>
                    x.ParentSymbol == normalizedParentSymbol &&
                    x.ChangeDate == currentPeriodEndDate)
                .ToListAsync(cancellationToken);

        Dictionary<int, InvestmentPortfolioHoldingPeriod> existingLookup =
            existingChanges.ToDictionary(x => x.HoldingAssetId);

        int[] holdingAssetIds = previousBalances.Keys
            .Union(currentBalances.Keys)
            .Union(existingLookup.Keys)
            .OrderBy(x => x)
            .ToArray();

        foreach (int holdingAssetId in holdingAssetIds)
        {
            decimal previousQuantity =
                previousBalances.GetValueOrDefault(holdingAssetId);

            decimal currentQuantity =
                currentBalances.GetValueOrDefault(holdingAssetId);

            existingLookup.TryGetValue(
                holdingAssetId,
                out InvestmentPortfolioHoldingPeriod? existingChange);

            if (previousQuantity == currentQuantity)
            {
                // An amendment may have eliminated an earlier change.
                if (existingChange is not null)
                {
                    dbContext.InvestmentPortfolioHoldingPeriods
                        .Remove(existingChange);
                }

                continue;
            }

            if (existingChange is not null)
            {
                // Correct the event for the same reporting date.
                existingChange.CorrectQuantity(currentQuantity);
                continue;
            }

            dbContext.InvestmentPortfolioHoldingPeriods.Add(
                new InvestmentPortfolioHoldingPeriod(
                    normalizedParentSymbol,
                    holdingAssetId,
                    currentPeriodEndDate,
                    currentQuantity));
        }
    }
}

internal sealed record InvestmentPortfolioPositionData(
    int RowSequence,
    bool IsListed,
    string CompanyName,
    string? Capital,
    string? NominalValue,
    string? BeginningQuantity,
    string? BeginningCost,
    string? BeginningMarketValue,
    string? ChangeQuantity,
    string? ChangeCost,
    string? ChangeMarketValue,
    string? OwnershipPercent,
    string? EndingQuantity,
    string? EndingCost,
    string? EndingMarketValue,
    string? EndingCostPerShare,
    string? EndingMarketPrice,
    string? IncreaseDecrease,
    string? Notes);

