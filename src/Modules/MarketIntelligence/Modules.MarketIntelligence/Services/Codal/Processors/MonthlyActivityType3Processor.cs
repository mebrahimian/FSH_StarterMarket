using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using FSH.Modules.MarketIntelligence.Services.Codal.Configuration;
using FSH.Modules.MarketIntelligence.Services.Codal.Processors;
using FSH.Modules.MarketIntelligence.Services.Codal;
using Google.Protobuf.WellKnownTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using FSH.Modules.MarketIntelligence.Services.Codal.Lookups;

namespace FSH.Modules.MarketIntelligence.Services.Codal.Processors;

public sealed class MonthlyActivityType3Processor(
    HttpClient httpClient,
    MarketIntelligenceDbContext dbContext,
    PreviousYearSummaryLookup previousYearSummaryLookup,
    ILogger<MonthlyActivityType3Processor> logger,
    CodalRequestGate requestGate)
    : ICodalDisclosureProcessor
{

#pragma warning disable S1075
    private const string CodalBaseUrl = "https://www.codal.ir";
#pragma warning restore S1075

    public bool CanProcess(Disclosure disclosure)
    {
        ArgumentNullException.ThrowIfNull(disclosure);

        CodalDefinitions definitions = CodalDefinitionsProvider.Load();

        return disclosure.Let == 58 &&
               disclosure.Rt is byte rt &&
               rt == 2 &&
               definitions.MonthlyActivities.ContainsKey(rt);
    }

    public async Task ProcessAsync(
    Disclosure disclosure,
    CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(disclosure);

        if (disclosure.Let != 58 ||
            disclosure.Rt is not byte rt)
        {
            return;
        }

        CodalDefinitions definitions = CodalDefinitionsProvider.Load();

        if (!definitions.MonthlyActivities.TryGetValue(
                rt,
                out CodalTableDefinition? definition)
            || definition is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(disclosure.Url))
        {
            disclosure.SalesParseStatus = DisclosureParseStatus.NoData;

            disclosure.SalesParsedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);

            return;
        }

        try
        {
            Uri reportUri = BuildReportUri(disclosure.Url);

            string html = await DownloadHtmlWithRetryAsync(
                reportUri,
                cancellationToken);

            if (ResolveLayout(html, definition) is not { } selectedDefinition)
            {
                logger.LogWarning(
                    "Monthly sales layout not found. Marking as NoData. TracingNo: {TracingNo}, Symbol: {Symbol}",
                    disclosure.TracingNo,
                    disclosure.Symbol);

                disclosure.SalesParseStatus = DisclosureParseStatus.NoData;
                disclosure.SalesParsedAt = DateTime.UtcNow;

                await dbContext.SaveChangesAsync(cancellationToken);

                return;
            }

            // فقط برای دریافت metadata گزارش.
            // Value این سلول در ماه اول ممکن است مربوط به ستون صحیح PeriodAmount نباشد.
            CodalCellResult? metadataCell =
                selectedDefinition.UseColumnSum
                    ? CodalCellReader.SumColumnValues(
                        html,
                        selectedDefinition.MetaTableCode,
                        selectedDefinition.SelectedCells["PeriodAmount"])
                    : CodalCellReader.FindCellValue(
                        html,
                        selectedDefinition.MetaTableCode,
                        selectedDefinition.SelectedCells["PeriodAmount"]);

            if (metadataCell is null ||
                string.IsNullOrWhiteSpace(metadataCell.PeriodEndToDate) ||
                string.IsNullOrWhiteSpace(metadataCell.YearEndToDate))
            {
                disclosure.SalesParseStatus = DisclosureParseStatus.NoData;
                disclosure.SalesParsedAt = DateTime.UtcNow;

                await dbContext.SaveChangesAsync(cancellationToken);

                return;
            }

            string periodEndToDate = metadataCell.PeriodEndToDate;
            string yearEndToDate = metadataCell.YearEndToDate;

            bool isFirstFiscalMonth =
                IsFirstFiscalMonth(
                    periodEndToDate,
                    yearEndToDate);

            int periodColumn =
                selectedDefinition.SelectedCells["PeriodAmount"];

            CodalCellResult? periodCell =
                selectedDefinition.UseColumnSum
                    ? CodalCellReader.SumColumnValues(
                        html,
                        selectedDefinition.MetaTableCode,
                        periodColumn)
                    : CodalCellReader.FindCellValue(
                        html,
                        selectedDefinition.MetaTableCode,
                        periodColumn);

            if (periodCell is null)
            {
                disclosure.SalesParseStatus = DisclosureParseStatus.NoData;
                disclosure.SalesParsedAt = DateTime.UtcNow;

                await dbContext.SaveChangesAsync(cancellationToken);

                return;
            }

            CodalCellResult? yearToDateCell;

            if (isFirstFiscalMonth)
            {
                yearToDateCell = periodCell;
            }
            else
            {
                yearToDateCell =
                    selectedDefinition.UseColumnSum
                        ? CodalCellReader.SumColumnValues(
                            html,
                            selectedDefinition.MetaTableCode,
                            selectedDefinition.SelectedCells["YearToDateAmount"])
                        : CodalCellReader.FindCellValue(
                            html,
                            selectedDefinition.MetaTableCode,
                            selectedDefinition.SelectedCells["YearToDateAmount"]);
            }

            if (yearToDateCell is null)
            {
                disclosure.SalesParseStatus = DisclosureParseStatus.NoData;
                disclosure.SalesParsedAt = DateTime.UtcNow;

                await dbContext.SaveChangesAsync(cancellationToken);

                return;
            }

            if (string.IsNullOrWhiteSpace(disclosure.Symbol))
            {
                throw new InvalidOperationException(
                    $"Disclosure {disclosure.TracingNo} does not have a symbol.");
            }

            if (!decimal.TryParse(
                    periodCell.Value,
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out decimal periodAmount) ||
                !decimal.TryParse(
                    yearToDateCell.Value,
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out decimal yearToDateAmount))
            {
                return;
            }

            decimal? previousYearToDateAmount = null;

            bool hasPreviousYearCellDefinition =
                selectedDefinition.SelectedCells.TryGetValue(
                    "PreviousYearToDateAmount",
                    out int previousYearToDateCellIndex);

            previousYearToDateAmount = await previousYearSummaryLookup
                .FindYearToDateAmountAsync(
                    disclosure.Symbol,
                    periodEndToDate,
                    cancellationToken);

            MonthlyActivitySummary? existingSummary =
                await dbContext.MonthlyActivitySummaries
                    .SingleOrDefaultAsync(
                        x =>
                            x.Symbol == disclosure.Symbol &&
                            x.PeriodEndDate == periodEndToDate,
                        cancellationToken);
            var capital = MonthlyActivityCapitalExtractor.Extract(html);
            if (existingSummary is null)
            {
                var summary =
                    new MonthlyActivitySummary(
                        symbol: disclosure.Symbol,
                        companyId: disclosure.CompanyId,
                        periodEndDate: periodEndToDate,
                        yearEndDate: yearEndToDate,
                        rt: rt,
                        periodAmount: periodAmount,
                        yearToDateAmount: yearToDateAmount,
                        previousYearToDateAmount: previousYearToDateAmount,
                        periodFormula: periodCell.Formula,
                        periodAddress: periodCell.Address,
                        periodRowSequence: periodCell.RowSequence,
                        yearToDateFormula: yearToDateCell.Formula,
                        yearToDateAddress: yearToDateCell.Address,
                        yearToDateRowSequence: yearToDateCell.RowSequence,
                        publishDateTime: disclosure.PublishDateTime,
                        disclosureId: disclosure.Id,
                        tracingNo: disclosure.TracingNo);
                summary.UpdateCapital(
                    capital.RegisteredCapitalMillionRial,
                    capital.UnregisteredCapitalMillionRial);
                await dbContext.MonthlyActivitySummaries
                    .AddAsync(
                        summary,
                        cancellationToken);
            }
            else if (existingSummary.DisclosureId == disclosure.Id ||
                     (disclosure.PublishDateTime.HasValue &&
                      (!existingSummary.PublishDateTime.HasValue ||
                       disclosure.PublishDateTime.Value >
                       existingSummary.PublishDateTime.Value)))
            {
                existingSummary.Update(
                    yearEndDate: yearEndToDate,
                    rt: rt,
                    companyId: disclosure.CompanyId,
                    periodAmount: periodAmount,
                    yearToDateAmount: yearToDateAmount,
                    previousYearToDateAmount: previousYearToDateAmount,
                    periodFormula: periodCell.Formula,
                    periodAddress: periodCell.Address,
                    periodRowSequence: periodCell.RowSequence,

                    yearToDateFormula: yearToDateCell.Formula,
                    yearToDateAddress: yearToDateCell.Address,
                    yearToDateRowSequence: yearToDateCell.RowSequence,

                    publishDateTime: disclosure.PublishDateTime,
                    disclosureId: disclosure.Id,
                    tracingNo: disclosure.TracingNo);
                existingSummary.UpdateCapital(
                    capital.RegisteredCapitalMillionRial,
                    capital.UnregisteredCapitalMillionRial);
            }

            disclosure.SalesParseStatus = DisclosureParseStatus.Success;
            disclosure.SalesParsedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync(
                cancellationToken);
        }
        catch (OperationCanceledException)
    when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
            when (ex.StatusCode is
                System.Net.HttpStatusCode.NotFound or
                System.Net.HttpStatusCode.Gone)
        {
            disclosure.SalesParseStatus = DisclosureParseStatus.NoData;

            disclosure.SalesParsedAt = DateTime.UtcNow;

            logger.LogWarning(
                ex,
                "Codal report was not found. TracingNo: {TracingNo}",
                disclosure.TracingNo);

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            disclosure.SalesParseStatus =
                DisclosureParseStatus.Failed;

            disclosure.SalesParsedAt =
                DateTime.UtcNow;

            logger.LogError(
                ex,
                "Downloading Codal report failed. TracingNo: {TracingNo}",
                disclosure.TracingNo);

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (FormatException ex)
        {
            disclosure.SalesParseStatus =
                DisclosureParseStatus.Failed;

            disclosure.SalesParsedAt =
                DateTime.UtcNow;

            logger.LogError(
                ex,
                "Invalid numeric value in Codal report. TracingNo: {TracingNo}",
                disclosure.TracingNo);

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (System.Text.Json.JsonException ex)
        {
            disclosure.SalesParseStatus =
                DisclosureParseStatus.Failed;

            disclosure.SalesParsedAt =
                DateTime.UtcNow;

            logger.LogError(
                ex,
                "Codal datasource JSON could not be parsed. TracingNo: {TracingNo}",
                disclosure.TracingNo);

            await dbContext.SaveChangesAsync(cancellationToken);
        }

    }

    private static Uri BuildReportUri(string disclosureUrl)
    {
        if (Uri.TryCreate(
                disclosureUrl,
                UriKind.Absolute,
                out Uri? absoluteUri))
        {
            return absoluteUri;
        }

        return new Uri(
            new Uri(CodalBaseUrl),
            disclosureUrl);
    }
    private async Task<string> DownloadHtmlWithRetryAsync(
    Uri reportUri,
    CancellationToken cancellationToken)
    {
        const int maxAttempts = 3;
        Exception? lastException = null;

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                using HttpResponseMessage response =
    await requestGate.ExecuteAsync(
        async ct =>
        {
            using var request =
                new HttpRequestMessage(
                    HttpMethod.Get,
                    reportUri);

            request.Version =
                HttpVersion.Version11;

            request.VersionPolicy =
                HttpVersionPolicy.RequestVersionOrLower;

            HttpResponseMessage result =
                await httpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    ct);

            if (
                result.StatusCode ==
                HttpStatusCode.TooManyRequests)
            {
                result.Dispose();

                throw new HttpRequestException(
                    "Codal rate limit triggered (HTTP 429).",
                    null,
                    HttpStatusCode.TooManyRequests);
            }

            return result;
        },
        cancellationToken);
                if ((int)response.StatusCode == 490)
                {
                    throw new HttpRequestException(
                        "Codal rate limit/security verification triggered (HTTP 490).",
                        null,
                        response.StatusCode);
                }
                response.EnsureSuccessStatusCode();

                return await response.Content.ReadAsStringAsync(
                    cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
                when (ex is HttpRequestException
                      or IOException
                      or OperationCanceledException)
            {
                lastException = ex;

                // فقط وقتی هنوز تلاش دیگری باقی مانده صبر کن
                if (attempt < maxAttempts)
                {
                    await Task.Delay(
                        TimeSpan.FromSeconds(attempt * 5),
                        cancellationToken);
                }
            }
        }

        throw new HttpRequestException(
            $"Downloading Codal report failed after {maxAttempts} attempts. " +
            $"Url: {reportUri}",
            lastException);
    }
    private static bool IsFirstFiscalMonth(
    string periodEndToDate,
    string yearEndToDate)
    {
        string[] periodParts = periodEndToDate.Split('/');
        string[] yearEndParts = yearEndToDate.Split('/');

        int periodYear = int.Parse(
            periodParts[0],
            CultureInfo.InvariantCulture);

        int periodMonth = int.Parse(
            periodParts[1],
            CultureInfo.InvariantCulture);

        int yearEndYear = int.Parse(
            yearEndParts[0],
            CultureInfo.InvariantCulture);

        int yearEndMonth = int.Parse(
            yearEndParts[1],
            CultureInfo.InvariantCulture);

        int firstFiscalYear =
            yearEndMonth == 12
                ? yearEndYear
                : yearEndYear - 1;

        int firstFiscalMonth =
            yearEndMonth == 12
                ? 1
                : yearEndMonth + 1;

        return periodYear == firstFiscalYear &&
               periodMonth == firstFiscalMonth;
    }
    /*
    private static decimal ParseDecimal(string? value,
                                        string? symbol,
                                        string? pubDate,
                                        string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return 0;
        }

        string normalizedValue = value
            .Trim()
            .Replace(",", string.Empty, StringComparison.Ordinal)
            .Replace("٬", string.Empty, StringComparison.Ordinal)
            .Replace("،", string.Empty, StringComparison.Ordinal)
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

        if (!decimal.TryParse(
                normalizedValue,
                NumberStyles.Number |
                NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out decimal result))
        {
            throw new InvalidOperationException(
                $"{fieldName} value '{value}' is invalid " +
                $"for disclosure {symbol}{pubDate}.");
        }

        return result;
    }
    */

    private static CodalTableDefinition? ResolveLayout(string html,
        CodalTableDefinition definition)
    {
        IEnumerable<CodalTableDefinition> candidates =
            new[] { definition }
                .Concat(definition.AlternativeLayouts);

        foreach (CodalTableDefinition candidate in candidates)
        {
            if (!candidate.SelectedCells.TryGetValue(
                    "PeriodAmount",
                    out int columnSequence))
            {
                continue;
            }

            CodalCellResult? periodCell = candidate.UseColumnSum
                  ? CodalCellReader.SumColumnValues(
                       html,
                       candidate.MetaTableCode,
                       columnSequence)
                  : CodalCellReader.FindCellValue(
                       html,
                       candidate.MetaTableCode,
                       columnSequence);

            if (periodCell is not null)
            {
                return candidate;
            }
        }

        return null;
    }
}