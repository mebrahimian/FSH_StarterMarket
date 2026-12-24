using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using FSH.Modules.MarketIntelligence.Services.Calculations;
using FSH.Modules.MarketIntelligence.Services.Codal.Processors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static FSH.Framework.BuildingBlocks.Shared.Globalization.PersianTextNormalizer;

namespace FSH.Modules.MarketIntelligence.Services.Codal.Funds;

public sealed class FundCapitalProcessor(
    CodalReportHtmlDownloader downloader,
    MarketIntelligenceDbContext dbContext,
    ILogger<FundCapitalProcessor> logger,
    InstrumentTypes instrumentTypes) : ICodalDisclosureProcessor
{
    public bool CanProcess(Disclosure disclosure)
    {
        ArgumentNullException.ThrowIfNull(disclosure);               
        return disclosure.Rt is 1 or 2 &&
               disclosure.Ct == 5 && disclosure.Let == 6 &&
               disclosure.HasHtml &&
               Compact(disclosure.Title).Contains("صورتهایمالی", StringComparison.Ordinal);
    }

    public async Task ProcessAsync(
        Disclosure disclosure,
        CancellationToken cancellationToken = default)
    {
        if (!CanProcess(disclosure) ||
            string.IsNullOrWhiteSpace(disclosure.Symbol) ||
            string.IsNullOrWhiteSpace(disclosure.Url))
        {
            return;
        }

        string symbol = NormalizeForMatch(disclosure.Symbol);
        int? companyId = await dbContext.CompanyMaster
            .Where(x => x.IsListed && x.FSortSymbol == symbol)
            .Select(x => (int?)x.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);

        if (companyId is null)
        {
            return;
        }

        string? yVal = await dbContext.Database
            .SqlQuery<string>($"""
                SELECT YVal AS [Value]
                FROM marketintelligence.CompanyProfileView
                WHERE CompanyId = {companyId.Value}
                """)
            .FirstOrDefaultAsync(cancellationToken);

        bool isFund = instrumentTypes.IsFund(yVal);
        if (!isFund)
        {
            return;
        }

        string html = await downloader.DownloadAsync(disclosure.Url, cancellationToken);
        var (capital, unauthorizedCapital) = MonthlyActivityCapitalExtractor.Extract(html);
        string? periodEnd = NormalizeDate(ReadSpan(html, "ctl00_lblPeriodEndToDate"));
        string? yearEnd = NormalizeDate(ReadSpan(html, "ctl00_lblYearEndToDate"));
        string? reportSymbol = ReadSpan(html, "ctl00_txbSymbol") ??
                               ReadSpan(html, "ctl00_lblDisplaySymbol");

        if (capital is null || capital <= 0 || periodEnd is null)
        {
            throw new InvalidDataException(
                $"Fund capital or period end is invalid. TracingNo={disclosure.TracingNo}");
        }

        if (!string.IsNullOrWhiteSpace(reportSymbol) &&
            !string.Equals(NormalizeForMatch(reportSymbol), symbol, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Fund capital report symbol mismatch. TracingNo={disclosure.TracingNo}");
        }

        if (disclosure.CompanyId is not null && disclosure.CompanyId != companyId)
        {
            throw new InvalidDataException(
                $"Fund capital CompanyId mismatch. TracingNo={disclosure.TracingNo}");
        }

        string title = Compact(disclosure.Title);
        PortfolioAuditStatus auditStatus = PortfolioAuditStatus.None;

        if (title.Contains("حسابرسینشده", StringComparison.Ordinal))
        {
            auditStatus = PortfolioAuditStatus.Unaudited;
        }
        else if (title.Contains("حسابرسیشده", StringComparison.Ordinal))
        {
            auditStatus = PortfolioAuditStatus.Audited;
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        InvestmentPortfolioReportMetadata? attemptedMetadata = null;
        await strategy.ExecuteAsync(async () =>
        {
            // Re-read the row after a transient database failure.
            if (attemptedMetadata is not null)
            {
                dbContext.Entry(attemptedMetadata).State = EntityState.Detached;
                attemptedMetadata = null;
            }
            await using var transaction = await dbContext.Database
                .BeginTransactionAsync(cancellationToken);

            await CalculationCompanyLock.AcquireAsync(
                dbContext, companyId.Value, "FundCapital", cancellationToken);

            var existing = await dbContext.InvestmentPortfolioReportMetadata
                .SingleOrDefaultAsync(x =>
                    x.TracingNo == disclosure.TracingNo &&
                    x.SourceType == PortfolioSourceType.FinancialStatement &&
                    x.SheetCode == 0 && x.MetaTableId == 0 && x.MetaTableCode == 0,
                    cancellationToken);

            if (existing is not null)
            {
                attemptedMetadata = existing;
                if (existing.DisclosureId != disclosure.Id || existing.PeriodEndToDate != periodEnd)
                {
                    throw new InvalidDataException(
                        $"Existing fund capital metadata mismatch. TracingNo={disclosure.TracingNo}");
                }

                existing.UpdateReportHeader(disclosure.Symbol, disclosure.CompanyName,
                    capital, unauthorizedCapital);
            }
            else
            {
                attemptedMetadata = new InvestmentPortfolioReportMetadata(
                        disclosureId: disclosure.Id,
                        tracingNo: disclosure.TracingNo,
                        periodEndToDate: periodEnd,
                        yearEndToDate: yearEnd,
                        period: null,
                        type: null,
                        sheetCode: 0,
                        metaTableId: 0,
                        metaTableCode: 0,
                        titleFa: disclosure.Title,
                        titleEn: null,
                        sourceType: PortfolioSourceType.FinancialStatement,
                        auditStatus: auditStatus,
                        reportSymbol: disclosure.Symbol,
                        reportCompanyName: disclosure.CompanyName,
                        registeredCapital: capital,
                        unauthorizedCapital: unauthorizedCapital);
                dbContext.InvestmentPortfolioReportMetadata.Add(attemptedMetadata);
            }

            await dbContext.SaveChangesAsync(acceptAllChangesOnSuccess: false,
                cancellationToken: cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
        dbContext.ChangeTracker.AcceptAllChanges();

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Fund capital saved. Symbol={Symbol}, TracingNo={TracingNo}, Period={Period}, Capital={Capital}",
                disclosure.Symbol, disclosure.TracingNo, periodEnd, capital);
        }
    }

    private static string Compact(string? value) => string.Concat((value ?? string.Empty).Where(c =>
        !char.IsWhiteSpace(c) && char.GetUnicodeCategory(c) != UnicodeCategory.Format))
        .Replace('ي', 'ی');

    private static string? ReadSpan(string html, string id)
    {
        var match = Regex.Match(html,
            $"""<span\b[^>]*\bid\s*=\s*["']{Regex.Escape(id)}["'][^>]*>(?<value>.*?)</span\s*>""",
            RegexOptions.IgnoreCase | RegexOptions.Singleline, TimeSpan.FromSeconds(2));

        if (!match.Success)
        {
            return null;
        }

        string value = WebUtility.HtmlDecode(Regex.Replace(match.Groups["value"].Value,
            "<[^>]+>", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(2))).Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string? NormalizeDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        value = Compact(value);
        for (int i = 0; i < 10; i++)
        {
            value = value.Replace((char)('۰' + i), (char)('0' + i))
                         .Replace((char)('٠' + i), (char)('0' + i));
        }

        if (!Regex.IsMatch(value, @"\A[0-9]{4}/[0-9]{2}/[0-9]{2}\z",
            RegexOptions.None, TimeSpan.FromSeconds(2)))
        {
            return null;
        }

        int year = int.Parse(value.AsSpan(0, 4), CultureInfo.InvariantCulture);
        int month = int.Parse(value.AsSpan(5, 2), CultureInfo.InvariantCulture);
        int day = int.Parse(value.AsSpan(8, 2), CultureInfo.InvariantCulture);
        if (year < 1300 || year > 1600 || month < 1 || month > 12 || day < 1 ||
            day > new PersianCalendar().GetDaysInMonth(year, month))
        {
            return null;
        }
        return value;
    }
}
