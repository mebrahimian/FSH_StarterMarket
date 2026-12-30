using FSH.Modules.MarketIntelligence.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileSystemGlobbing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Services.Tsetmc;
using FSH.Modules.MarketIntelligence.Services.Calculations;
using System.Globalization;


namespace FSH.Modules.MarketIntelligence.Services.Tsetmc;

public sealed class PriceHistoryCollectorService(
    MarketIntelligenceDbContext dbContext,
    TsetmcPriceReader priceReader,
    ILogger<PriceHistoryCollectorService> logger,
    CalculationChangeService calculationChangeService,
    InstrumentTypes instrumentTypes)
{
    //private readonly TsetmcOptions _tsetmcOptions = tsetmcOptions.Value;
    private void ApplyInstrumentInfo(
        TsetmcInstrument currentInstrument,
        InstrumentInfoDto instrumentInfo)
    {
        if (instrumentInfo.Flow is int flow)
        {
            if (currentInstrument.Flow != flow)
            {
                currentInstrument.FlowTitle = null;
            }

            currentInstrument.Flow = flow;

            if (instrumentInfo.FlowTitle?.Trim() is
                { Length: > 0 and <= 128 } flowTitle)
            {
                currentInstrument.FlowTitle = flowTitle;
            }
        }

        if (instrumentInfo.MarketGroupCode?.Trim() is
                { Length: > 0 and <= 16 } marketGroupCode &&
            instrumentInfo.MarketGroupTitle?.Trim() is
                { Length: > 0 and <= 256 } marketGroupTitle)
        {
            currentInstrument.MarketGroupCode = marketGroupCode;
            currentInstrument.MarketGroupTitle = marketGroupTitle;
        }

        if (instrumentInfo.InstrumentDescription?.Trim() is
                { Length: > 0 and <= 512 } description)
        {
            currentInstrument.InstrumentDescription = description;
        }

        if (instrumentInfo.Sector?.SectorCode?.Trim() is
                { Length: > 0 and <= 16 } sectorCode &&
            instrumentInfo.Sector?.SectorName?.Trim() is
                { Length: > 0 and <= 256 } sectorName)
        {
            currentInstrument.SectorCode = sectorCode;
            currentInstrument.SectorName = sectorName;
        }

        if (instrumentInfo.ZTitad is decimal totalShares &&
            totalShares > 0 &&
            totalShares <= long.MaxValue &&
            totalShares == decimal.Truncate(totalShares))
        {
            currentInstrument.TotalShares =
                decimal.ToInt64(totalShares);
        }

        if (instrumentTypes.IsFund(currentInstrument.YVal) &&
            instrumentInfo.EtfIssuedUnit is decimal issuedUnits &&
            issuedUnits > 0 &&
            issuedUnits <= long.MaxValue &&
            issuedUnits == decimal.Truncate(issuedUnits) &&
            instrumentInfo.EtfUnitDeven is int unitDeven &&
            DateOnly.TryParseExact(
                unitDeven.ToString(CultureInfo.InvariantCulture),
                "yyyyMMdd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly unitDate) &&
            (currentInstrument.EtfUnitDate is not DateOnly previousUnitDate ||
             unitDate >= previousUnitDate))
        {
            currentInstrument.EtfIssuedUnits =
                decimal.ToInt64(issuedUnits);

            currentInstrument.EtfUnitDate = unitDate;
        }
    }

    private async Task CollectEtfValuationsAsync(
        IReadOnlyCollection<TsetmcInstrument> universeInstruments,
        DateOnly tradeDate,
        IReadOnlyDictionary<int, InstrumentValuationHistory> existingValuations,
        List<InstrumentValuationHistory> newValuations,
        CancellationToken cancellationToken)
    {
        TsetmcInstrument[] funds = universeInstruments
            .Where(x => instrumentTypes.IsFund(x.YVal))
            .ToArray();

        if (funds.Length == 0)
        {
            return;
        }

        List<(
            TsetmcInstrument Instrument,
            DateOnly Date,
            TimeOnly Time,
            decimal Redemption,
            decimal Subscription)> observations = [];

        int consecutiveFailures = 0;

        foreach (TsetmcInstrument fund in funds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                using var requestTimeout =
                    CancellationTokenSource.CreateLinkedTokenSource(
                        cancellationToken);

                requestTimeout.CancelAfter(
                    TimeSpan.FromSeconds(8));

                EtfNavDto? nav = await priceReader
                    .GetEtfNavAsync(
                        fund.InsCode,
                        requestTimeout.Token)
                    .ConfigureAwait(false);

                consecutiveFailures = 0;

                if (nav is null ||
                    !string.Equals(
                        nav.InsCode,
                        fund.InsCode,
                        StringComparison.Ordinal) ||
                    nav.NavRedemption is not decimal redemption ||
                    redemption <= 0m ||
                    nav.NavSubscription is not decimal subscription ||
                    subscription <= 0m ||
                    nav.DEven is not int deven ||
                    nav.HEven is not int heven)
                {
                    continue;
                }

                if (!DateOnly.TryParseExact(
                        deven.ToString(
                            CultureInfo.InvariantCulture),
                        "yyyyMMdd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out DateOnly navDate) ||
                    !TimeOnly.TryParseExact(
                        heven.ToString(
                            "D6",
                            CultureInfo.InvariantCulture),
                        "HHmmss",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out TimeOnly navTime))
                {
                    continue;
                }

                observations.Add((
                    fund,
                    navDate,
                    navTime,
                    redemption,
                    subscription));
            }
            catch (Exception ex) when (
                ex is HttpRequestException or
                    System.Text.Json.JsonException or
                    TimeoutException ||
                (ex is OperationCanceledException &&
                 !cancellationToken.IsCancellationRequested))
            {
                consecutiveFailures++;

                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning(
                        ex,
                        "TSETMC ETF NAV failed. InstrumentId={InstrumentId}, InsCode={InsCode}",
                        fund.Id,
                        fund.InsCode);
                }

                if (consecutiveFailures >= 5)
                {
                    break;
                }
            }
        }

        // Reuse already loaded daily valuations.

        Dictionary<(int InstrumentId, DateOnly Date),
            InstrumentValuationHistory> history = [];

        foreach (InstrumentValuationHistory row
                 in existingValuations.Values)
        {
            history[(row.InstrumentId, row.ObservedDate)] = row;
        }

        foreach (InstrumentValuationHistory row in newValuations)
        {
            history[(row.InstrumentId, row.ObservedDate)] = row;
        }

        // NAV date and issued-unit date are independent.

        DateOnly[] otherDates = observations
            .Select(x => x.Date)
            .Concat(
                funds
                    .Where(x => x.EtfUnitDate.HasValue &&
                                x.EtfIssuedUnits > 0)
                    .Select(x => x.EtfUnitDate!.Value))
            .Where(x => x != tradeDate)
            .Distinct()
            .ToArray();

        int[] fundIds = funds
            .Select(x => x.Id)
            .ToArray();

        if (otherDates.Length > 0)
        {
            List<InstrumentValuationHistory> otherRows =
                await dbContext.InstrumentValuationHistory
                    .AsTracking()
                    .Where(x =>
                        EF.Constant(fundIds)
                            .Contains(x.InstrumentId) &&
                        EF.Constant(otherDates)
                            .Contains(x.ObservedDate))
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);

            foreach (InstrumentValuationHistory row in otherRows)
            {
                history[(row.InstrumentId, row.ObservedDate)] = row;
            }
        }

        InstrumentValuationHistory GetOrCreate(
            int instrumentId,
            DateOnly observedDate)
        {
            var key = (instrumentId, observedDate);

            if (history.TryGetValue(
                    key,
                    out InstrumentValuationHistory? existing))
            {
                return existing;
            }

            InstrumentValuationHistory created = new(
                instrumentId,
                observedDate,
                null,
                null,
                null,
                null,
                null);

            history.Add(key, created);
            newValuations.Add(created);

            return created;
        }

        // Update latest NAV and its actual daily history.

        foreach (var observation in observations)
        {
            TsetmcInstrument fund = observation.Instrument;

            bool isNewer =
                fund.NavDate is not DateOnly lastDate ||
                observation.Date > lastDate ||
                (observation.Date == lastDate &&
                 (fund.NavTime is not TimeOnly lastTime ||
                  observation.Time > lastTime));

            if (isNewer)
            {
                fund.NavRedemption = observation.Redemption;
                fund.NavSubscription = observation.Subscription;
                fund.NavDate = observation.Date;
                fund.NavTime = observation.Time;
            }

            GetOrCreate(
                    fund.Id,
                    observation.Date)
                .UpdateEtfNav(
                    observation.Redemption,
                    observation.Subscription,
                    observation.Time);
        }

        // Store issued units using their own announcement date.

        foreach (TsetmcInstrument fund in funds)
        {
            if (fund.EtfIssuedUnits is long units &&
                units > 0 &&
                fund.EtfUnitDate is DateOnly unitDate)
            {
                GetOrCreate(fund.Id, unitDate)
                    .UpdateEtfIssuedUnits(units);
            }
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "TSETMC ETF NAV collected. Funds={Funds}, ValidNav={ValidNav}",
                funds.Length,
                observations.Count);
        }
    }

    private async Task SyncTsetmcFlowsAsync(
        CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            DECLARE @SourceFlows TABLE
            (
                Flow INT PRIMARY KEY,
                FlowTitle NVARCHAR(128) NULL
            );

            INSERT INTO @SourceFlows (Flow, FlowTitle)
            SELECT
                i.Flow,
                CASE
                    WHEN COUNT(DISTINCT NULLIF(
                        LTRIM(RTRIM(i.FlowTitle)), N''
                    )) = 1
                    THEN MAX(NULLIF(
                        LTRIM(RTRIM(i.FlowTitle)), N''
                    ))
                    ELSE NULL
                END
            FROM dbo.TsetmcInstruments i
            WHERE i.Flow IS NOT NULL
            GROUP BY i.Flow;

            INSERT INTO marketintelligence.TsetmcFlows
            (
                Flow,
                FlowTitle
            )
            SELECT
                s.Flow,
                s.FlowTitle
            FROM @SourceFlows s
            WHERE NOT EXISTS
            (
                SELECT 1
                FROM marketintelligence.TsetmcFlows f
                    WITH (UPDLOCK, HOLDLOCK)
                WHERE f.Flow = s.Flow
            );

            UPDATE f
            SET f.FlowTitle = s.FlowTitle
            FROM marketintelligence.TsetmcFlows f
            INNER JOIN @SourceFlows s
                ON s.Flow = f.Flow
            WHERE NULLIF(
                LTRIM(RTRIM(f.FlowTitle)), N''
            ) IS NULL
            AND s.FlowTitle IS NOT NULL;
            """,
            cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<(int Inserted, int? LastDEven)> BackfillInstrumentAsync(
        int instrumentId,
        CancellationToken cancellationToken,
        string? insCode = null)
    {
        TsetmcInstrument? instrument =
            await dbContext.TsetmcInstruments
                .AsTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == instrumentId,
                    cancellationToken)
                .ConfigureAwait(false);

        if (instrument is null)
        {
            throw new InvalidOperationException(
                $"TSETMC instrument '{instrumentId}' was not found.");
        }

        string sourceInsCode = insCode ?? instrument.InsCode;

        IReadOnlyCollection<ClosingPriceDailyDto> history =
            await priceReader
                .GetHistoryAsync(
                    sourceInsCode,
                    cancellationToken)
                .ConfigureAwait(false);

        IReadOnlyCollection<ClientTypeHistoryDto> clientTypeHistory =
            await priceReader
                .GetClientTypeHistoryAsync(
                    sourceInsCode,
                    cancellationToken)
                .ConfigureAwait(false);

        IReadOnlyCollection<InstrumentShareChangeDto> shareChanges =
            await priceReader
                .GetShareChangesAsync(
                    sourceInsCode,
                    cancellationToken)
                .ConfigureAwait(false);

        int? lastDEven = history.Count == 0
            ? null
            : history.Max(x => x.DEven);

        Dictionary<DateOnly, ClientTypeHistoryDto> clientTypeByDate =
            clientTypeHistory
                .GroupBy(x => ToDate(x.RecDate))
                .ToDictionary(
                    g => g.Key,
                    g => g
                        .OrderByDescending(x =>
                            ToLong(x.BuyIndividualVolume) +
                            ToLong(x.BuyInstitutionalVolume) +
                            ToLong(x.SellIndividualVolume) +
                            ToLong(x.SellInstitutionalVolume))
                        .ThenByDescending(x =>
                            ToLong(x.BuyIndividualValue) +
                            ToLong(x.BuyInstitutionalValue) +
                            ToLong(x.SellIndividualValue) +
                            ToLong(x.SellInstitutionalValue))
                        .First());

        Dictionary<DateOnly, DailyPrice> existingPrices =
            await dbContext.DailyPrices
                .Where(x => x.InstrumentId == instrumentId)
                .ToDictionaryAsync(
                    x => x.TradeDate,
                    cancellationToken)
                .ConfigureAwait(false);

        int inserted = 0;
        int marketUpdated = 0;
        int clientTypeUpdated = 0;
        int shareChangesInserted = 0;
        int shareChangesUpdated = 0;

        var historyByDate = history
            .Where(x =>
                ToLong(x.QTotTran5J) > 0 &&
                ToLong(x.ZTotTran) > 0)
            .GroupBy(x => ToDate(x.DEven));

        foreach (var group in historyByDate)
        {
            cancellationToken.ThrowIfCancellationRequested();

            DateOnly tradeDate = group.Key;

            ClosingPriceDailyDto source = group
                .OrderByDescending(x => x.QTotTran5J)
                .ThenByDescending(x => x.ZTotTran)
                .First();

            clientTypeByDate.TryGetValue(
                tradeDate,
                out ClientTypeHistoryDto? clientType);

            if (!existingPrices.TryGetValue(
                    tradeDate,
                    out DailyPrice? entity))
            {
                entity = new DailyPrice(
                    instrumentId,
                    tradeDate,
                    ToLong(source.PriceFirst),
                    ToLong(source.PriceMin),
                    ToLong(source.PriceMax),
                    ToLong(source.PClosing),
                    ToLong(source.PDrCotVal),
                    ToLong(source.PriceYesterday),
                    ToLong(source.ZTotTran),
                    ToLong(source.QTotTran5J),
                    ToLong(source.QTotCap));

                dbContext.DailyPrices.Add(entity);

                existingPrices.Add(tradeDate, entity);

                inserted++;
            }
            else
            {
                bool changed = entity.UpdateMarketHistory(
                    ToLong(source.PriceFirst),
                    ToLong(source.PriceMin),
                    ToLong(source.PriceMax),
                    ToLong(source.PClosing),
                    ToLong(source.PDrCotVal),
                    ToLong(source.PriceYesterday),
                    ToLong(source.ZTotTran),
                    ToLong(source.QTotTran5J),
                    ToLong(source.QTotCap));

                if (changed)
                {
                    marketUpdated++;
                }
            }

            // Missing client-type data must not overwrite
            // previously stored information.

            if (clientType is null)
            {
                continue;
            }

            long buyIndividualVolume =
                ToLong(clientType.BuyIndividualVolume);

            long buyIndividualValue =
                ToLong(clientType.BuyIndividualValue);

            long buyIndividualCount =
                ToLong(clientType.BuyIndividualCount);

            long sellIndividualVolume =
                ToLong(clientType.SellIndividualVolume);

            long sellIndividualValue =
                ToLong(clientType.SellIndividualValue);

            long sellIndividualCount =
                ToLong(clientType.SellIndividualCount);

            long buyInstitutionalVolume =
                ToLong(clientType.BuyInstitutionalVolume);

            long buyInstitutionalValue =
                ToLong(clientType.BuyInstitutionalValue);

            long buyInstitutionalCount =
                ToLong(clientType.BuyInstitutionalCount);

            long sellInstitutionalVolume =
                ToLong(clientType.SellInstitutionalVolume);

            long sellInstitutionalValue =
                ToLong(clientType.SellInstitutionalValue);

            long sellInstitutionalCount =
                ToLong(clientType.SellInstitutionalCount);

            bool clientTypeChanged =
                entity.BuyIndividualVolume != buyIndividualVolume ||
                entity.BuyIndividualValue != buyIndividualValue ||
                entity.BuyIndividualCount != buyIndividualCount ||
                entity.SellIndividualVolume != sellIndividualVolume ||
                entity.SellIndividualValue != sellIndividualValue ||
                entity.SellIndividualCount != sellIndividualCount ||
                entity.BuyInstitutionalVolume != buyInstitutionalVolume ||
                entity.BuyInstitutionalValue != buyInstitutionalValue ||
                entity.BuyInstitutionalCount != buyInstitutionalCount ||
                entity.SellInstitutionalVolume != sellInstitutionalVolume ||
                entity.SellInstitutionalValue != sellInstitutionalValue ||
                entity.SellInstitutionalCount != sellInstitutionalCount;

            if (clientTypeChanged)
            {
                entity.UpdateClientType(
                    buyIndividualVolume,
                    buyIndividualValue,
                    buyIndividualCount,
                    sellIndividualVolume,
                    sellIndividualValue,
                    sellIndividualCount,
                    buyInstitutionalVolume,
                    buyInstitutionalValue,
                    buyInstitutionalCount,
                    sellInstitutionalVolume,
                    sellInstitutionalValue,
                    sellInstitutionalCount);

                clientTypeUpdated++;
            }
        }

        Dictionary<DateOnly, InstrumentShareChange> existingShareChanges =
            await dbContext.InstrumentShareChanges
                .Where(x => x.InstrumentId == instrumentId)
                .ToDictionaryAsync(
                    x => x.EffectiveDate,
                    cancellationToken)
                .ConfigureAwait(false);

        var groupedShareChanges = shareChanges
            .Select(x => new
            {
                EffectiveDate = ToDate(x.DEven),
                OldShares = ToLong(x.NumberOfShareOld),
                NewShares = ToLong(x.NumberOfShareNew)
            })
            .GroupBy(x => x.EffectiveDate);

        foreach (var group in groupedShareChanges)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var source = group.First();

            bool hasConflict = group.Any(x =>
                x.OldShares != source.OldShares ||
                x.NewShares != source.NewShares);

            if (hasConflict)
            {
                logger.LogWarning(
                    "TSETMC conflicting share changes skipped. InstrumentId={InstrumentId}, EffectiveDate={EffectiveDate}",
                    instrumentId,
                    source.EffectiveDate);

                continue;
            }

            if (existingShareChanges.TryGetValue(
                    source.EffectiveDate,
                    out InstrumentShareChange? existing))
            {
                if (existing.OldShares == source.OldShares &&
                    existing.NewShares == source.NewShares)
                {
                    continue;
                }

                if (existing.CodalDisclosureId.HasValue)
                {
                    logger.LogWarning(
                        "TSETMC share change differs from Codal-linked record. InstrumentId={InstrumentId}, EffectiveDate={EffectiveDate}",
                        instrumentId,
                        source.EffectiveDate);

                    continue;
                }

                if (existing.UpdateShareHistory(
                        source.OldShares,
                        source.NewShares))
                {
                    shareChangesUpdated++;
                }
            }
            else
            {
                dbContext.InstrumentShareChanges.Add(
                    new InstrumentShareChange(
                        instrumentId,
                        source.EffectiveDate,
                        source.OldShares,
                        source.NewShares));

                shareChangesInserted++;
            }
        }


        bool instrumentInfoReceived = false;

        bool needsInstrumentInfo =
            instrument.TotalShares is null ||
            instrument.Flow is null ||
            instrument.MarketGroupCode is null ||
            instrument.SectorCode is null ||
            (instrumentTypes.IsFund(instrument.YVal) &&
             (instrument.EtfIssuedUnits is null ||
              instrument.EtfUnitDate is null));

        if (needsInstrumentInfo)
        {
            try
            {
                InstrumentInfoDto? instrumentInfo =
                    await priceReader
                        .GetInstrumentInfoAsync(
                            instrument.InsCode,
                            cancellationToken)
                        .ConfigureAwait(false);

                if (instrumentInfo is not null &&
                    string.Equals(
                        instrumentInfo.InsCode,
                        instrument.InsCode,
                        StringComparison.Ordinal))
                {
                    ApplyInstrumentInfo(
                        instrument,
                        instrumentInfo);

                    instrumentInfoReceived = true;
                }
                else if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning(
                        "TSETMC instrument info unavailable or mismatched. InstrumentId={InstrumentId}, InsCode={InsCode}",
                        instrumentId,
                        instrument.InsCode);
                }
            }
            catch (HttpRequestException ex)
            {
                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning(
                        ex,
                        "TSETMC instrument info backfill failed. InstrumentId={InstrumentId}, InsCode={InsCode}",
                        instrumentId,
                        instrument.InsCode);
                }
            }
        }

        if (instrumentInfoReceived ||
            inserted > 0 ||
            marketUpdated > 0 ||
            clientTypeUpdated > 0 ||
            shareChangesInserted > 0 ||
            shareChangesUpdated > 0)
        {
            await dbContext
                .SaveChangesAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        if (instrumentInfoReceived)
        {
            await SyncTsetmcFlowsAsync(cancellationToken);
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "TSETMC history reconciled. InstrumentId={InstrumentId}, Symbol={Symbol}, InsCode={InsCode}, HistoryCount={HistoryCount}, Inserted={Inserted}, MarketUpdated={MarketUpdated}, ClientTypeUpdated={ClientTypeUpdated}, ShareChangesInserted={ShareChangesInserted}, ShareChangesUpdated={ShareChangesUpdated}, LastDEven={LastDEven}",
                instrumentId,
                instrument.Symbol,
                sourceInsCode,
                history.Count,
                inserted,
                marketUpdated,
                clientTypeUpdated,
                shareChangesInserted,
                shareChangesUpdated,
                lastDEven);
        }

        return (inserted, lastDEven);
    }


    private async Task<IReadOnlyCollection<PriceHistoryUniverseRow>>
    GetUniverseAsync(CancellationToken cancellationToken)
    {
        List<PriceHistoryUniverseRow> universe =
            await dbContext.Database
                .SqlQueryRaw<PriceHistoryUniverseRow>(
                    """
                SELECT
                    p.CompanyId,
                    p.Symbol,
                    p.InstrumentId AS TsetmcInstrumentId
                FROM marketintelligence.CompanyProfileView p
                
                """)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        return universe;
    }
        
    public async Task<int> RunIncrementalAsync(CancellationToken cancellationToken, bool includeShareChanges = false)
    {
        MarketOverviewDto? marketOverview =
            await priceReader
                .GetMarketOverviewAsync(cancellationToken)
                .ConfigureAwait(false);

        if (marketOverview is null ||
            marketOverview.MarketActivityDEven <= 0)
        {
            logger.LogWarning(
                "TSETMC MarketOverview returned no valid market date.");

            return 0;
        }

        IReadOnlyCollection<MarketWatchItemDto> marketWatch =
            await priceReader
                .GetMarketWatchAsync(cancellationToken)
                .ConfigureAwait(false);

        DateOnly tradeDate = ToDate(marketOverview.MarketActivityDEven);

        Dictionary<int, DailyPrice> existingDailyPrices =
            await dbContext.DailyPrices
                .Where(x => x.TradeDate == tradeDate)
                .ToDictionaryAsync(
                    x => x.InstrumentId,
                    cancellationToken)
                .ConfigureAwait(false);

        Dictionary<int, InstrumentValuationHistory> existingValuations =
            await dbContext.InstrumentValuationHistory
                .AsTracking()
                .Where(x => x.ObservedDate == tradeDate)
                .ToDictionaryAsync(
                    x => x.InstrumentId,
                    cancellationToken)
                .ConfigureAwait(false);

        IReadOnlyCollection<PriceHistoryUniverseRow> universe =
            await GetUniverseAsync(cancellationToken)
                .ConfigureAwait(false);

        int[] universeInstrumentIds =
            universe
                .Where(x => x.TsetmcInstrumentId.HasValue)
                .Select(x => x.TsetmcInstrumentId!.Value)
                .Distinct()
                .ToArray();

        List<TsetmcInstrument> universeInstruments =
            await dbContext.TsetmcInstruments
                .AsTracking()
                .Where(x =>
                    EF.Constant(universeInstrumentIds)
                        .Contains(x.Id) &&
                    !string.IsNullOrWhiteSpace(x.InsCode))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        Dictionary<int, TsetmcInstrument> instrumentsById =
            universeInstruments.ToDictionary(x => x.Id);

        Dictionary<string, int> instrumentByInsCode =
            universeInstruments
                .GroupBy(
                    x => x.InsCode,
                    StringComparer.Ordinal)
                .ToDictionary(
                    x => x.Key,
                    x => x.First().Id,
                    StringComparer.Ordinal);

        List<MarketWatchItemDto> matchedMarketWatch =
            marketWatch
                .Where(x =>
                    !string.IsNullOrWhiteSpace(x.InsCode) &&
                    instrumentByInsCode.ContainsKey(x.InsCode))
                .ToList();

        HttpRequestException? clientTypeHistoryError = null;

        IReadOnlyCollection<ClientTypeAllItemDto> clientTypeAll;

        try
        {
            clientTypeAll = await priceReader
                .GetClientTypeAllAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            clientTypeHistoryError = ex;

            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(
                    ex,
                    "TSETMC client type all failed. DailyPrice processing will continue.");
            }

            clientTypeAll = [];
        }

        Dictionary<string, ClientTypeAllItemDto> clientTypeByInsCode =
            clientTypeAll
                .Where(x =>
                    !string.IsNullOrWhiteSpace(x.InsCode) &&
                    instrumentByInsCode.ContainsKey(x.InsCode))
                .GroupBy(
                    x => x.InsCode,
                    StringComparer.Ordinal)
                .ToDictionary(
                    x => x.Key,
                    x => x.First(),
                    StringComparer.Ordinal);

        int[] matchedInstrumentIds =
            matchedMarketWatch
                .Select(x => instrumentByInsCode[x.InsCode])
                .Distinct()
                .ToArray();
        HashSet<int> matchedInstrumentIdSet = matchedInstrumentIds.ToHashSet();

        int[] matchedCompanyIds =
            universe
                .Where(x =>
                    x.TsetmcInstrumentId.HasValue &&
                    matchedInstrumentIdSet.Contains(
                        x.TsetmcInstrumentId.Value))
                .Select(x => x.CompanyId)
                .Distinct()
                .ToArray();
        
        List<DailyPrice> newDailyPrices = [];
        List<InstrumentValuationHistory> newValuations = [];

        // فقط وقتی switch روشن باشد استفاده می‌شود.
        Dictionary<int, HashSet<DateOnly>>
            shareChangeDatesByInstrument = [];

        List<InstrumentShareChange> newShareChanges = [];

        if (includeShareChanges)
        {
            var existingShareChangeKeys =
                await dbContext.InstrumentShareChanges
                    .AsNoTracking()
                    .Where(x =>
                        EF.Constant(matchedInstrumentIds)
                            .Contains(x.InstrumentId))
                    .Select(x => new
                    {
                        x.InstrumentId,
                        x.EffectiveDate
                    })
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);

            shareChangeDatesByInstrument =
                existingShareChangeKeys
                    .GroupBy(x => x.InstrumentId)
                    .ToDictionary(
                        g => g.Key,
                        g => g
                            .Select(x => x.EffectiveDate)
                            .ToHashSet());
        }
        HashSet<int> changedPriceInstrumentIds = [];
        foreach (MarketWatchItemDto item in matchedMarketWatch)
        {
            int instrumentId =
                instrumentByInsCode[item.InsCode];

            long volume = ToLong(item.QTotTran5J ?? 0);

            long no = ToLong(item.ZTotTran ?? 0);

            bool hasTrade = volume != 0 || no != 0;
            // -----------------------------
            // SHARE CHANGES
            // فقط وقتی switch روشن باشد
            // -----------------------------
            if (includeShareChanges)
            {
                IReadOnlyCollection<InstrumentShareChangeDto> shareChanges;

                try
                {
                    shareChanges =
                        await priceReader
                            .GetShareChangesAsync(
                                item.InsCode,
                                cancellationToken)
                            .ConfigureAwait(false);
                }
                catch (Exception ex) when (
                    ex is not OperationCanceledException)
                {
                    logger.LogWarning(
                        ex,
                        "TSETMC share changes failed. InstrumentId={InstrumentId}, InsCode={InsCode}. DailyPrice processing will continue.",
                        instrumentId,
                        item.InsCode);

                    shareChanges = [];
                }


                if (!shareChangeDatesByInstrument.TryGetValue(
                        instrumentId,
                        out HashSet<DateOnly>? knownShareChangeDates))
                {
                    knownShareChangeDates = [];

                    shareChangeDatesByInstrument[instrumentId] =
                        knownShareChangeDates;
                }

                var groupedShareChanges =
                    shareChanges
                        .Select(x => new
                        {
                            EffectiveDate = ToDate(x.DEven),
                            OldShares = ToLong(x.NumberOfShareOld),
                            NewShares = ToLong(x.NumberOfShareNew)
                        })
                        .GroupBy(x => x.EffectiveDate);

                foreach (var group in groupedShareChanges)
                {
                    var first = group.First();

                    bool hasConflict =
                        group.Any(x =>
                            x.OldShares != first.OldShares ||
                            x.NewShares != first.NewShares);

                    if (hasConflict)
                    {
                        logger.LogWarning(
                            "TSETMC conflicting share changes skipped. InstrumentId={InstrumentId}, EffectiveDate={EffectiveDate}",
                            instrumentId,
                            first.EffectiveDate);

                        continue;
                    }

                    if (!knownShareChangeDates.Add(
                            first.EffectiveDate))
                    {
                        continue;
                    }

                    newShareChanges.Add(
                        new InstrumentShareChange(
                            instrumentId,
                            first.EffectiveDate,
                            first.OldShares,
                            first.NewShares));
                }
            }

            clientTypeByInsCode.TryGetValue(
                item.InsCode,
                out ClientTypeAllItemDto? clientType);

            if (hasTrade)
            {
                long newLastPrice = ToLong(item.PDrCotVal ?? 0);
                long newClosingPrice = ToLong(item.PClosing ?? 0);
                if (existingDailyPrices.TryGetValue(
                        instrumentId,
                        out DailyPrice? existingDailyPrice))
                {
                    if (existingDailyPrice.LastPrice != newLastPrice ||
                        existingDailyPrice.ClosingPrice != newClosingPrice)
                    {
                        changedPriceInstrumentIds.Add(instrumentId);
                    }
                    existingDailyPrice.UpdateMarketSnapshot(
                        ToLong(item.PriceFirst ?? 0),
                        ToLong(item.PriceMin ?? 0),
                        ToLong(item.PriceMax ?? 0),
                        ToLong(item.PClosing ?? 0),
                        ToLong(item.PDrCotVal ?? 0),
                        ToLong(item.ZTotTran ?? 0),
                        ToLong(item.QTotTran5J ?? 0),
                        ToLong(item.QTotCap ?? 0));

                    if (clientType is not null)
                    {
                        existingDailyPrice.UpdateClientTypeSnapshot(
                            ToLong(clientType.BuyIndividualVolume),
                            ToLong(clientType.BuyIndividualCount),
                            ToLong(clientType.SellIndividualVolume),
                            ToLong(clientType.SellIndividualCount),
                            ToLong(clientType.BuyInstitutionalVolume),
                            ToLong(clientType.BuyInstitutionalCount),
                            ToLong(clientType.SellInstitutionalVolume),
                            ToLong(clientType.SellInstitutionalCount));
                    }
                }
                else
                {
                    changedPriceInstrumentIds.Add(instrumentId);

                    DailyPrice newDailyPrice = new(
                        instrumentId,
                        tradeDate,
                        ToLong(item.PriceFirst ?? 0),
                        ToLong(item.PriceMin ?? 0),
                        ToLong(item.PriceMax ?? 0),
                        ToLong(item.PClosing ?? 0),
                        ToLong(item.PDrCotVal ?? 0),
                        ToLong(item.PriceYesterday ?? 0),
                        ToLong(item.ZTotTran ?? 0),
                        ToLong(item.QTotTran5J ?? 0),
                        ToLong(item.QTotCap ?? 0),

                        null, null, null,
                        null, null, null,
                        null, null, null,
                        null, null, null);

                    if (clientType is not null)
                    {
                        newDailyPrice.UpdateClientTypeSnapshot(
                            ToLong(clientType.BuyIndividualVolume),
                            ToLong(clientType.BuyIndividualCount),
                            ToLong(clientType.SellIndividualVolume),
                            ToLong(clientType.SellIndividualCount),
                            ToLong(clientType.BuyInstitutionalVolume),
                            ToLong(clientType.BuyInstitutionalCount),
                            ToLong(clientType.SellInstitutionalVolume),
                            ToLong(clientType.SellInstitutionalCount));
                    }

                    newDailyPrices.Add(newDailyPrice);
                }
            }
                        
            decimal? pe = ToNullableDecimal(item.PE);

            InstrumentInfoDto? instrumentInfo;

            try
            {
                instrumentInfo = await priceReader
                    .GetInstrumentInfoAsync(
                        item.InsCode,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (HttpRequestException ex)
            {
                clientTypeHistoryError ??= ex;

                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning(
                        ex,
                        "TSETMC instrument info failed. InstrumentId={InstrumentId}, InsCode={InsCode}",
                        instrumentId,
                        item.InsCode);
                }

                continue;
            }

            // Update current instrument capital information.
            // Reuse the existing InstrumentInfo API response.
            if (instrumentInfo is not null &&
                instrumentsById.TryGetValue(
                    instrumentId,
                    out TsetmcInstrument? currentInstrument) &&
                string.Equals(
                    instrumentInfo.InsCode,
                    currentInstrument.InsCode,
                    StringComparison.Ordinal))
            {
                ApplyInstrumentInfo(currentInstrument, instrumentInfo);
            }

            decimal? sectorPe = instrumentInfo?.Eps?.SectorPE;

            decimal? salesPerShare =
                instrumentInfo?.Eps?.SalesPerShare;

            decimal? psr = null;

            if (salesPerShare is > 0 &&
                item.PClosing is > 0)
            {
                psr =
                    item.PClosing.Value /
                    salesPerShare.Value;
            }

            if (existingValuations.TryGetValue(
                    instrumentId,
                    out InstrumentValuationHistory? existingValuation))
            {
                existingValuation.Update(
                    item.Eps,
                    pe,
                    sectorPe,
                    psr,
                    salesPerShare);
            }
            else
            {
                InstrumentValuationHistory newValuation = new(
                    instrumentId,
                    tradeDate,
                    item.Eps,
                    pe,
                    sectorPe,
                    psr,
                    salesPerShare);

                newValuations.Add(newValuation);
            }
        }

        await CollectEtfValuationsAsync(
                universeInstruments,
                tradeDate,
                existingValuations,
                newValuations,
                cancellationToken)
            .ConfigureAwait(false);

        HashSet<int> changedPriceCompanyIds = universe
               .Where(x => x.TsetmcInstrumentId.HasValue &&
                           changedPriceInstrumentIds.Contains(x.TsetmcInstrumentId.Value))
               .Select(x => x.CompanyId)
               .ToHashSet();

        HashSet<int> affectedPortfolioCompanyIds =
            await dbContext.PortfolioValuationSnapshots
                  .AsNoTracking()
                  .Where(snapshot => snapshot.FrozenAt == null && (
                       changedPriceCompanyIds.Contains(snapshot.CompanyId) ||
                       dbContext.InvestmentPortfolioPositions
                                 .Any(position =>
                                     position.ParentCompanyId == snapshot.CompanyId &&
                                     position.DisclosureId == snapshot.CurrentDisclosureId &&
                                     position.ChildCompanyId.HasValue &&
                                     changedPriceCompanyIds.Contains(position.ChildCompanyId.Value) &&
                                     position.EndingQuantity > 0)
                  ))
                  .Select(snapshot => snapshot.CompanyId)
                  .ToHashSetAsync(cancellationToken);

        if (newDailyPrices.Count > 0)
        {
            dbContext.DailyPrices.AddRange(
                newDailyPrices);            
        }

        if (newValuations.Count > 0)
        {
            dbContext.InstrumentValuationHistory.AddRange(
                newValuations);
        }

        if (newShareChanges.Count > 0)
        {
            dbContext.InstrumentShareChanges.AddRange(
                newShareChanges);
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();

        Exception? transactionFailure = null;

        await strategy.ExecuteAsync(async () =>
        {
            if (transactionFailure is not null)
            {
                throw new InvalidOperationException(
                    "Price transaction failed. A fresh job execution is required.",
                    transactionFailure);
            }

            try
            {
                await using var transaction =
                    await dbContext.Database.BeginTransactionAsync(
                        cancellationToken);

                await dbContext.SaveChangesAsync(cancellationToken);


                await SyncTsetmcFlowsAsync(cancellationToken);

                foreach (int companyId in affectedPortfolioCompanyIds)
                {
                    await calculationChangeService.MarkChangedAsync(
                        companyId,
                        "PortfolioValuation",
                        cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                transactionFailure = ex;
                throw;
            }
        });
        if (matchedCompanyIds.Length > 0)
        {
            DateTimeOffset iranNow =
                TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
                    DateTimeOffset.UtcNow,
                    "Iran Standard Time");

            string lastDailyPriceRunAt =
                iranNow.ToString(
                    "yyyyMMdd HH:mm",
                    CultureInfo.InvariantCulture);

            string companyIdsSql = string.Join(",", matchedCompanyIds);

            string sql =
                "UPDATE marketintelligence.MasterInfo " +
                "SET LastDailyPriceRunAt = {0} " +
                $"WHERE CompanyId IN ({companyIdsSql});";

            await dbContext.Database.ExecuteSqlRawAsync(
                sql,
                new object[] { lastDailyPriceRunAt },
                cancellationToken)
                .ConfigureAwait(false);
            
        }
        if (clientTypeHistoryError is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo
                .Capture(clientTypeHistoryError)
                .Throw();
        }
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "TSETMC incremental snapshot loaded. TradeDate={TradeDate}, MarketWatchCount={MarketWatchCount}, MatchedCount={MatchedCount}, ExistingDailyPrices={ExistingDailyPrices}, IncludeShareChanges={IncludeShareChanges}, NewShareChanges={NewShareChanges}, ChangedPriceInstruments={ChangedPriceInstruments}, ChangedPriceCompanies={ChangedPriceCompanies}, AffectedPortfolioCompanies={AffectedPortfolioCompanies}",
                tradeDate,
                marketWatch.Count,
                matchedMarketWatch.Count,
                existingDailyPrices.Count,
                includeShareChanges,
                newShareChanges.Count,                
                changedPriceInstrumentIds.Count, 
                changedPriceCompanyIds.Count,
                affectedPortfolioCompanyIds.Count);
        }

        return matchedMarketWatch.Count;
    }
    public async Task<int[]> GetDailyReconciliationInstrumentIdsAsync(
    CancellationToken cancellationToken)
    {
        DateTimeOffset iranNow =
            TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
                DateTimeOffset.UtcNow,
                "Iran Standard Time");        

        DateOnly tradeDate = DateOnly.FromDateTime(iranNow.DateTime);

        return await dbContext.DailyPrices
            .AsNoTracking()
            .Where(x => x.TradeDate == tradeDate)
            .Select(x => x.InstrumentId)
            .Distinct()
            .OrderBy(x => x)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
    }
    public async Task<int> ReconcileHistoryBatchAsync(
    int batchNumber,
    int[] instrumentIds,
    CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(instrumentIds);

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "TSETMC reconciliation batch started. Batch={Batch}, Total={Total}",
                batchNumber,
                instrumentIds.Length);
        }

        int completed = 0;
        int inserted = 0;
        int retrySucceeded = 0;

        List<int> failedInstrumentIds = [];
        List<int> remainingFailedInstrumentIds = [];

        // First attempt
        foreach (int instrumentId in instrumentIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var result =
                    await BackfillInstrumentAsync(
                            instrumentId,
                            cancellationToken)
                        .ConfigureAwait(false);

                completed++;
                inserted += result.Inserted;
            }
            catch (Exception ex)
                when (!cancellationToken.IsCancellationRequested)
            {
                failedInstrumentIds.Add(instrumentId);

                logger.LogError(
                    ex,
                    "TSETMC reconciliation failed. Batch={Batch}, InstrumentId={InstrumentId}",
                    batchNumber,
                    instrumentId);
            }
            finally
            {
                dbContext.ChangeTracker.Clear();
            }
        }

        // Retry failed instruments only
        if (failedInstrumentIds.Count > 0)
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "TSETMC reconciliation retry started. Batch={Batch}, RetryCount={RetryCount}",
                    batchNumber,
                    failedInstrumentIds.Count);
            }

            foreach (int instrumentId in failedInstrumentIds)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    var result =
                        await BackfillInstrumentAsync(
                                instrumentId,
                                cancellationToken)
                            .ConfigureAwait(false);

                    completed++;
                    retrySucceeded++;
                    inserted += result.Inserted;
                }
                catch (Exception ex)
                    when (!cancellationToken.IsCancellationRequested)
                {
                    remainingFailedInstrumentIds.Add(instrumentId);

                    logger.LogError(
                        ex,
                        "TSETMC reconciliation retry failed. Batch={Batch}, InstrumentId={InstrumentId}",
                        batchNumber,
                        instrumentId);
                }
                finally
                {
                    dbContext.ChangeTracker.Clear();
                }
            }
        }

        int failed = remainingFailedInstrumentIds.Count;

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "TSETMC reconciliation batch completed. Batch={Batch}, Total={Total}, Completed={Completed}, InitialFailed={InitialFailed}, RetrySucceeded={RetrySucceeded}, Failed={Failed}, Inserted={Inserted}",
                batchNumber,
                instrumentIds.Length,
                completed,
                failedInstrumentIds.Count,
                retrySucceeded,
                failed,
                inserted);
        }

        if (failed > 0)
        {
            string failedIds =
                string.Join(", ", remainingFailedInstrumentIds);

            logger.LogWarning(
                "TSETMC reconciliation remaining failures. Batch={Batch}, InstrumentIds={InstrumentIds}",
                batchNumber,
                failedIds);

            throw new InvalidOperationException(
                $"TSETMC reconciliation batch {batchNumber} incomplete. Failed={failed}. InstrumentIds={failedIds}");
        }

        return completed;
    }
    public async Task<int> BackfillMissingInstrumentsAsync(
    CancellationToken cancellationToken)
    {
        List<int> instrumentIds =
            await dbContext.Database
                .SqlQueryRaw<int>(
                    """
                SELECT DISTINCT
                    InstrumentId AS Value
                FROM marketintelligence.CompanyProfileView
                WHERE
                    InstrumentId IS NOT NULL
                    AND TradeDate IS NULL
                    AND YVal IN
                    (
                        300, 303, 305, 309, 313, 315,
                        319, 380, 400, 401, 403, 404
                    )
                """)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        int completed = 0;

        foreach (int instrumentId in instrumentIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await BackfillInstrumentAsync(
                    instrumentId,
                    cancellationToken)
                .ConfigureAwait(false);

            completed++;
        }

        return completed;
    }
    public async Task<(int Processed, int Inserted)> RepairMissingTradeDateAsync(
    DateOnly tradeDate,
    CancellationToken cancellationToken)
    {
        List<int> instrumentIds =
            await dbContext.Database
                .SqlQuery<int>(
                    $"""
                SELECT DISTINCT
                    cp.InstrumentId AS Value
                FROM marketintelligence.CompanyProfileView cp
                WHERE
                    cp.InstrumentId IS NOT NULL
                    AND cp.YVal IN
                    (
                        300, 303, 305, 309, 313, 315,
                        319, 380, 400, 401, 403, 404
                    )
                    AND NOT EXISTS
                    (
                        SELECT 1
                        FROM marketintelligence.DailyPrices dp
                        WHERE dp.InstrumentId = cp.InstrumentId
                          AND dp.TradeDate = {tradeDate}
                    )
                """)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        int processed = 0;
        int inserted = 0;

        foreach (int instrumentId in instrumentIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result =
                await BackfillInstrumentAsync(
                        instrumentId,
                        cancellationToken)
                    .ConfigureAwait(false);

            processed++;
            inserted += result.Inserted;
        }

        return (processed, inserted);
    }
    private static DateOnly ToDate(int dEven)
    {
        int year = dEven / 10000;
        int month = (dEven / 100) % 100;
        int day = dEven % 100;

        return new DateOnly(
            year,
            month,
            day);
    }
    public sealed class PriceHistoryUniverseRow
    {
        public int CompanyId { get; set; }

        public string Symbol { get; set; } = string.Empty;

        public int? TsetmcInstrumentId { get; set; }
    }
    private static long ToLong(decimal value) =>
        decimal.ToInt64(value);
    
    private static decimal? ToNullableDecimal(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return decimal.TryParse(
            value,
            NumberStyles.Any,
            CultureInfo.InvariantCulture,
            out decimal result)
                ? result
                : null;
    }
}


