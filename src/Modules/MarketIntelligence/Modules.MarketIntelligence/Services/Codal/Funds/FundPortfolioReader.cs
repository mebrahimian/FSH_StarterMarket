using ExcelDataReader;
using Microsoft.Extensions.Configuration;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;

namespace FSH.Modules.MarketIntelligence.Services.Codal.Funds;

public sealed partial class FundPortfolioReader(
    HttpClient httpClient,
    IConfiguration configuration,
    CodalRequestGate requestGate)
{
    internal sealed record FundPortfolioAttachment(
    Uri DownloadUri,
    string Description);
    internal sealed record FundPortfolioAttachmentReport(
    string Description,
    string? FileName,
    FundPortfolioReport Report);

    internal async Task<FundPortfolioReport> ReadAsync(
        string disclosureUrl,
        CancellationToken cancellationToken = default)
    {
        var totalWatch = Stopwatch.StartNew();

        var attachments = await ReadAttachmentsAsync(
            disclosureUrl,
            cancellationToken);

        if (attachments.Count != 1)
        {
            foreach (var attachment in attachments)
{
    await ReadAttachmentAsync(
        attachment,
        cancellationToken);
}
            throw new InvalidDataException(
                $"Expected one portfolio attachment. Found {attachments.Count}.");
        }

        var report = await ReadAttachmentAsync(
            attachments[0],
            cancellationToken);

        Console.WriteLine(
            $"Fund: Total elapsed {totalWatch.Elapsed.TotalSeconds:F2}s");

        return report.Report;
    }

    internal async Task<IReadOnlyList<FundPortfolioAttachment>>
        ReadAttachmentsAsync(
            string disclosureUrl,
            CancellationToken cancellationToken = default)
    {
        string baseUrl = configuration["Codal:BaseUrl"]
            ?? throw new InvalidOperationException(
                "Codal:BaseUrl is not configured.");

        var attachmentUri = new Uri(
            new Uri(baseUrl), disclosureUrl);

        string html = await requestGate.ExecuteAsync(
            ct => httpClient.GetStringAsync(attachmentUri, ct),
            cancellationToken);

        var attachments =
            new Dictionary<string, FundPortfolioAttachment>(
                StringComparer.Ordinal);

        foreach (string row in Regex.Matches(
            html,
            @"<tr\b[^>]*>[\s\S]*?</tr>",
            RegexOptions.IgnoreCase |
            RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(5))
            .Select(match => match.Value))
        {
            string decodedRow = WebUtility.HtmlDecode(row);

            // Only Excel attachments.
            if (!decodedRow.Contains(
                    "/xls.gif",
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Match link = Regex.Match(
                decodedRow,
                @"[""'](?<url>[^""'<>\s]*DownloadFile\.aspx\?[^""'<>\s]+)[""']",
                RegexOptions.IgnoreCase |
                RegexOptions.CultureInvariant,
                TimeSpan.FromSeconds(5));

            if (!link.Success)
            {
                continue;
            }

            string url = link.Groups["url"].Value;

            var downloadUri = new Uri(attachmentUri, url);

            string description = WebUtility.HtmlDecode(
                Regex.Replace(
                    row,
                    @"<[^>]+>",
                    " ",
                    RegexOptions.CultureInvariant,
                    TimeSpan.FromSeconds(5))).Trim();

            attachments.TryAdd(
                downloadUri.AbsoluteUri,
                new FundPortfolioAttachment(
                    downloadUri,
                    description));
        }

        Console.WriteLine(
            $"Fund: Attachment links found: {attachments.Count}");

        foreach (var attachment in attachments.Values)
        {
            Console.WriteLine(
                $"Fund: Attachment description={attachment.Description}");
        }

        return attachments.Values.ToList();
    }

    internal async Task<FundPortfolioAttachmentReport>
    ReadAttachmentAsync(
        FundPortfolioAttachment attachment,
        CancellationToken cancellationToken = default)
    {
        Console.WriteLine(
            $"Fund: Download URL: {attachment.DownloadUri}");

        var downloadWatch = Stopwatch.StartNew();

        var downloaded = await requestGate.ExecuteAsync(
            async ct =>
            {
                Console.WriteLine(
                    $"Fund: Download gate entered after {downloadWatch.Elapsed.TotalSeconds:F2}s");

                var httpWatch = Stopwatch.StartNew();

                using var response = await httpClient.GetAsync(
                    attachment.DownloadUri, ct);

                response.EnsureSuccessStatusCode();

                var disposition =
                    response.Content.Headers.ContentDisposition;

                string? fileName = disposition?.FileNameStar;

                if (string.IsNullOrWhiteSpace(fileName))
                {
                    fileName = disposition?.FileName?.Trim('"');

                    if (!string.IsNullOrWhiteSpace(fileName) &&
                        fileName.All(c => c <= '\u00FF'))
                    {
                        try
                        {
                            fileName = new UTF8Encoding(false, true)
                                .GetString(
                                    Encoding.Latin1.GetBytes(fileName));
                        }
                        catch (DecoderFallbackException)
                        {
                            // Preserve the original filename.
                            Debug.WriteLine(
                                "Fund: Filename UTF8 recovery failed.");
                        }
                    }
                }

                byte[] content =
                    await response.Content.ReadAsByteArrayAsync(ct);

                Console.WriteLine(
                    $"Fund: FileName={fileName}");

                Console.WriteLine(
                    $"Fund: Excel HTTP completed after {httpWatch.Elapsed.TotalSeconds:F2}s");

                return (Content: content, FileName: fileName);
            },
            cancellationToken);

        using var stream = new MemoryStream(downloaded.Content);

        var report = ReadExcel(stream);

        Console.WriteLine(
            $"Fund: Positions read: {report.Positions.Count}");

        return new FundPortfolioAttachmentReport(
            attachment.Description,
            downloaded.FileName,
            report);
    }

    internal static FundPortfolioReport ReadExcel(
        Stream stream)
    {
        Encoding.RegisterProvider(
            CodePagesEncodingProvider.Instance);

        using var reader = ExcelReaderFactory.CreateReader(stream);

        var allPositions = new List<FundPortfolioRow>();
        var allBankDeposits = new List<FundBankDepositRow>();
        var allValuationAdjustments = new List<FundValuationAdjustmentRow>();
        var availableSheets = new List<string>();
        var incomeResults = new List<FundIncomeReadResult>();
        string? reportPeriodEndDate = null;
        string? coverPeriodEndDate = null;
        decimal? reportedTotalQuantity = null;
        int tableCount = 0;
        do
        {
            if (string.Equals(
                    reader.VisibleState,
                    "hidden",
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    reader.VisibleState,
                    "veryHidden",
                    StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine(
                    $"Fund: Hidden sheet skipped. Sheet={reader.Name}");
                continue;
            }

            int[]? columns = null;
            int? capitalColumn = null;
            int[]? bondColumns = null;
            string section = "Equity";
            string[]? previousHeaders = null;
            int? previousDepositNameColumn = null;
            int? previousAdjustmentNameColumn = null;
            string sheetName = Normalize(reader.Name).Trim("0123456789۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩".ToCharArray());
            availableSheets.Add(reader.Name);

            if (IsIncomeDetailSheet(reader.Name))
            {
                continue;
            }

            if (IsIncomeSummarySheet(sheetName))
            {
                incomeResults.Add(ReadIncomeSummarySheet(reader));
                continue;
            }
            // Income reports are not portfolio holdings.
            if (sheetName.StartsWith(
                "درآمدسرمایهگذاریدرسهام",
                StringComparison.Ordinal))
            {
                continue;
            }
            bool expectCoverPeriodDates = false;
            bool isFundUnitSheet =
                sheetName.Contains("صندوق", StringComparison.Ordinal) &&
                !sheetName.Contains("درآمد", StringComparison.Ordinal) &&
                !sheetName.Contains("سود", StringComparison.Ordinal);
            bool isEquitySection = isFundUnitSheet ||
                sheetName is
                    "سهام" or
                    "پرتفویسهام" or
                    "سهاموحقتقدم" or
                    "سهاموحقتقدمسهام" or
                    "اوراقمشارکت";
            var incomePeriodHeaders = new List<string>();
            bool portfolioContext = false;
            var positions = new List<FundPortfolioRow>();
            bool sheetPeriodValidated = false;
            bool awaitingPageContinuation = false;

            while (reader.Read())
            {
                if (columns is null && positions.Count == 0)
                {
                    string rowText = string.Concat(
                        Enumerable.Range(0, reader.FieldCount)
                            .Select(i => NormalizeIncomeText(
                                IncomeCellText(reader, i) ?? string.Empty)));

                    if (rowText.Contains(
                            "صورتوضعیتپرتفوی", StringComparison.Ordinal) ||
                        rowText.Contains(
                            "صورتوضعیتپورتفوی", StringComparison.Ordinal))
                    {
                        portfolioContext = true;
                        incomePeriodHeaders.Clear();
                    }
                    else if (rowText.Contains(
                                 "صورتوضعیتدرامد", StringComparison.Ordinal) ||
                             rowText.Contains(
                                 "درامدحاصلازسرمایهگذاریها", StringComparison.Ordinal))
                    {
                        if (portfolioContext)
                        {
                            incomePeriodHeaders.Clear();
                        }

                        portfolioContext = false;
                    }

                    if (!portfolioContext &&
                        DetectIncomeBasis(rowText).HasValue)
                    {
                        incomePeriodHeaders.Add(rowText);
                    }

                    if (IsIncomeSummaryRow(reader))
                    {
                        Console.WriteLine(
                            $"Fund: Income summary detected by headers. Sheet={reader.Name}");

                        incomeResults.Add(
                            ReadIncomeSummarySheet(
                                reader,
                                currentRowAlreadyRead: true,
                                precedingPeriodHeaders: incomePeriodHeaders));

                        break;
                    }
                }

                if (columns is null)
                {
                    var cells = Enumerable
                        .Range(0, reader.FieldCount)
                        .Select(i => new
                        {
                            Index = i,
                            Text = Normalize(
                                Convert.ToString(
                                    reader.GetValue(i),
                                    CultureInfo.InvariantCulture)
                                ?? string.Empty)
                        })
                        .Where(x => x.Text.Length > 0)
                        .ToList();

                    string headerText = string.Concat(
                        cells.Select(x => x.Text));
                    if (((sheetName is "جلد" or "روکش" or "صفحهنخست" or "سربرگ" or "کاور") ||
                        string.Equals(reader.Name.Trim(), "Sheet1",
                        StringComparison.OrdinalIgnoreCase)) &&
                        headerText.Length > 0)
                    {
                        if (expectCoverPeriodDates)
                        {
                            Match coverDateMatch = Regex.Match(
                                headerText,
                                @"^\d{4}/\d{2}/\d{2}(?<date>\d{4}/\d{2}/\d{2})$",
                                RegexOptions.CultureInvariant,
                                TimeSpan.FromSeconds(2));

                            if (coverDateMatch.Success)
                            {
                                coverPeriodEndDate =
                                    coverDateMatch.Groups["date"].Value;

                                Console.WriteLine(
                                    $"Fund: Cover period detected: {coverPeriodEndDate}");
                            }

                            expectCoverPeriodDates = false;
                        }

                        if (headerText.Contains("دورهقبل", StringComparison.Ordinal) &&
                            headerText.Contains("دورهجد", StringComparison.Ordinal))
                        {
                            expectCoverPeriodDates = true;
                        }
                    }

                    bool isPortfolioPeriodSheet =
                        (sheetName is
                            "کاور" or
                            "جلد" or
                            "روکش" or
                            "رویه" or
                            "صفحهنخست" or
                            "صفحهاول" or
                            "سربرگ" or
                            "سهام" or
                            "سپرده" or
                            "سپردهها" or
                            "سپردهبانکی" or
                            "سپردههایبانکی") ||
                            string.Equals(reader.Name.Trim(), "Sheet1",
                            StringComparison.OrdinalIgnoreCase);

                    Match dateMatch = Regex.Match(
                        headerText,
                        @"منتهیبه(?<date>\d{4}/\d{2}/\d{2})",
                        RegexOptions.CultureInvariant,
                        TimeSpan.FromSeconds(2));

                    // Fallback: detect period from equity table header.
                    if (!dateMatch.Success &&
                        sheetName == "سهام" &&
                        !sheetPeriodValidated)
                    {
                        dateMatch = Regex.Match(
                            headerText,
                            @"^\d{4}/\d{2}/\d{2}تغییراتطیدوره(?<date>\d{4}/\d{2}/\d{2})",
                            RegexOptions.CultureInvariant,
                            TimeSpan.FromSeconds(2));
                    }

                    if (dateMatch.Success && (!isPortfolioPeriodSheet || !sheetPeriodValidated))
                    {
                        string detectedDate =
                            dateMatch.Groups["date"].Value;

                        if (isPortfolioPeriodSheet)
                        {
                            if (reportPeriodEndDate is not null &&
                                reportPeriodEndDate != detectedDate)
                            {
                                throw new InvalidDataException(
                                    $"Portfolio period mismatch. " +
                                    $"Sheet={reader.Name}, " +
                                    $"Row={reader.Depth + 1}, " +
                                    $"ExpectedPeriod={reportPeriodEndDate}, " +
                                    $"DetectedPeriod={detectedDate}");
                            }

                            reportPeriodEndDate = detectedDate;
                            sheetPeriodValidated = true;
                        }
                        else if (sheetName == "تعدیلقیمت" &&
                            detectedDate !=
                                (reportPeriodEndDate ?? coverPeriodEndDate))
                        {
                            Console.WriteLine(
                                $"Fund: Skipping unverified valuation adjustments. " +
                                $"Sheet={reader.Name}, Period={detectedDate}");

                            break;
                        }
                    }

                    var headers = new string[reader.FieldCount];

                    Array.Fill(headers, string.Empty);

                    foreach (var cell in cells)
                    {
                        headers[cell.Index] = cell.Text;
                    }
                    if (!headerText.Contains("درآمد", StringComparison.Ordinal) &&
                        (headerText.Contains("سرمایهگذاریدرسهام", StringComparison.Ordinal) ||
                        headerText.Contains("پرتفویسهام", StringComparison.Ordinal) ||
                        headerText.Contains("سرمایهگذاریدرواحدهایصندوق", StringComparison.Ordinal)))
                    {
                        isEquitySection = true;
                    }
                    if (headerText.Contains(
                        "سرمایهگذاریدراوراقبهاداربادرآمدثابت",
                        StringComparison.Ordinal))
                    {
                        isEquitySection = true;
                    }
                    var depositHeaders = new string[reader.FieldCount];
                    Array.Fill(depositHeaders, string.Empty);

                    foreach (var cell in cells)
                    {
                        depositHeaders[cell.Index] = cell.Text;
                    }
                    int depositNameColumn = Array.FindIndex(
                        depositHeaders,
                        text => text is "سپرده" or "سپردههایبانکی");

                    if (previousDepositNameColumn is int index &&
                        depositHeaders[index].Length == 0)
                    {
                        depositHeaders[index] = "سپردههایبانکی";
                    }

                    previousDepositNameColumn = depositNameColumn >= 0
                        ? depositNameColumn
                        : null;
                    var depositColumns = MatchBankDepositHeaders(depositHeaders);

                    if (depositColumns is not null)
                    {
                        allBankDeposits.AddRange(
                            ReadBankDeposits(reader, depositColumns));

                        previousHeaders = null;
                        isEquitySection = false;

                        continue;
                    }
                    int adjustmentNameColumn = Array.FindIndex(
                        headers,
                        text => text is "نامشرکت" or "ناماوراقبهادار");

                    if (previousAdjustmentNameColumn is int adjustmentIndex &&
                        depositHeaders[adjustmentIndex].Length == 0)
                    {
                        depositHeaders[adjustmentIndex] = "ناماوراقبهادار";
                    }

                    previousAdjustmentNameColumn = adjustmentNameColumn >= 0
                        ? adjustmentNameColumn
                        : null;
                    var adjustmentColumns = MatchValuationAdjustmentHeaders(depositHeaders);

                    if (adjustmentColumns is not null)
                    {
                        allValuationAdjustments.AddRange(
                            ReadValuationAdjustments(reader, adjustmentColumns));

                        previousHeaders = null;
                        isEquitySection = false;

                        continue;
                    }
                    
                    if (isFundUnitSheet &&
                        headers.Length > 2 &&
                        headers[0].Length == 0 &&
                        headers[2] == "تعداد")
                    {
                        headers[0] = "صندوق";
                    }
                    if (sheetName == "سهام" &&
                        headers.Length > 2 &&
                        headers[0].Length == 0 &&
                        headers[1].Length == 0 &&
                        headers[2] == "تعداد")
                    {
                        headers[0] = "نامشرکت";
                    }
                    
                    var mapping = MatchPortfolioHeaders(headers);

                    if (mapping is null &&
                        previousHeaders is not null &&
                        previousHeaders.Length == headers.Length)
                    {
                        string[] merged = previousHeaders.ToArray();

                        for (int i = 0; i < headers.Length; i++)
                        {
                            if (previousHeaders[i] == "جمعداراییها")
                            {
                                merged[i] = string.Empty;
                                continue;
                            }

                            // Preserve the capital increase label when the second
                            // header row contains only the quantity label.
                            if (previousHeaders[i] == "افزایشسرمایه" &&
                                headers[i] == "تعداد")
                            {
                                continue;
                            }

                            if (headers[i].Length > 0)
                            {
                                merged[i] = headers[i];
                            }
                        }

                        mapping = MatchPortfolioHeaders(merged);
                    }

                    if (mapping.HasValue)
                    {
                        portfolioContext = true;
                        incomePeriodHeaders.Clear();

                        columns = mapping.Value.Columns;
                        capitalColumn = mapping.Value.CapitalColumn;

                        section = isFundUnitSheet
                            ? "FundUnit"
                            : mapping.Value.Section;

                        bondColumns = mapping.Value.BondColumns;
                    }

                    previousHeaders = headers;

                    continue;
                }

                string name = Convert.ToString(
                    reader.GetValue(columns[0]),
                    CultureInfo.InvariantCulture)?.Trim()
                    ?? string.Empty;
                string normalizedName = Normalize(name);
                // Ignore placeholder company names in Excel templates.
                if (normalizedName.StartsWith(
                        "شرکت", StringComparison.Ordinal) &&
                    normalizedName.Length > "شرکت".Length &&
                    normalizedName["شرکت".Length..]
                        .All(c => c is '.' or '…' or '-' or '_'))
                {
                    continue;
                }
                // Ignore page carry-forward rows.
                if (normalizedName is "نقلبهصفحهبعد" or
                                      "جمعنقلبهصفحهبعد")
                {
                    awaitingPageContinuation = true;
                    continue;
                }

                if (normalizedName is "نقلازصفحهقبل" or
                                      "جمعنقلازصفحهقبل")
                {
                    awaitingPageContinuation = false;
                    continue;
                }

                if (awaitingPageContinuation)
                {
                    if (normalizedName is "جمع" or "جمعکل")
                    {
                        throw new InvalidDataException(
                            $"Missing page continuation. Sheet={reader.Name}");
                    }

                    continue;
                }

                if (normalizedName.StartsWith("دربازهفوق", StringComparison.Ordinal) &&
                    normalizedName.Contains("نداشتهاست", StringComparison.Ordinal))
                {
                    continue;
                }
                bool isTotal = Normalize(name) is "جمع" or "جمعکل";

                if (string.IsNullOrWhiteSpace(name))
                {
                    isTotal = positions.Count > 0 &&
                        ReadNumber(reader.GetValue(columns[2])) is decimal beginningCost &&
                        ReadNumber(reader.GetValue(columns[10])) is decimal endingCost &&
                        ReadNumber(reader.GetValue(columns[11])) is decimal endingValue &&

                        Math.Abs(beginningCost -
                            positions.Sum(x => x.BeginningCost ?? 0m))
                            <= positions.Count &&

                        Math.Abs(endingCost -
                            positions.Sum(x => x.EndingCost ?? 0m))
                            <= positions.Count &&

                        Math.Abs(endingValue -
                            positions.Sum(x => x.EndingNetSaleValue ?? 0m))
                            <= positions.Count;

                    if (!isTotal)
                    {
                        continue;
                    }
                }
                if (isTotal)
                {                   
                   
                    allPositions.AddRange(positions);

                    tableCount++;

                    reportedTotalQuantity = tableCount == 1
                        ? ReadNumber(reader.GetValue(columns[8]))
                        : null;

                    positions.Clear();
                    columns = null;
                    capitalColumn = null;
                    previousHeaders = null;
                    isEquitySection = false;

                    continue;
                }

                if (Convert.ToString(
                        reader.GetValue(columns[8]),
                        CultureInfo.InvariantCulture)?.Trim() == "تعداد")
                {
                    Console.WriteLine(
                        $"Fund: Unexpected header. " +
                        $"Sheet={reader.Name}, " +
                        $"Row={reader.Depth + 1}, " +
                        $"Column={columns[8] + 1}, " +
                        $"Name={name}");
                }

                decimal? endingQuantity =
                    ReadNumber(reader.GetValue(columns[8]));

                if (endingQuantity is null)
                {
                    throw new InvalidDataException(
                        $"Ending quantity missing for '{name}'.");
                }
                decimal? capitalIncreaseQuantity = capitalColumn.HasValue
                         ? ReadNumber(reader.GetValue(capitalColumn.Value))
                         : null;
                decimal? sellQuantity = ReadNumber(reader.GetValue(columns[6]));
                if (sellQuantity.HasValue)
                {
                    sellQuantity = -Math.Abs(sellQuantity.Value);
                }
                // Ignore empty placeholder rows without financial activity.
                if (normalizedName.Count(char.IsLetter) < 2 &&
                    columns.Skip(1).Take(11).All(column =>
                        ReadNumber(reader.GetValue(column)) == 0m) &&
                    (capitalIncreaseQuantity ?? 0m) == 0m &&
                    ReadNumber(
                        (Convert.ToString(
                            reader.GetValue(columns[12]),
                            CultureInfo.InvariantCulture) ?? string.Empty)
                        .Trim()
                        .TrimEnd('%', '٪')) == 0m)
                {
                    continue;
                }
                positions.Add(new FundPortfolioRow(
                    name,
                    ReadNumber(reader.GetValue(columns[1])),
                    ReadNumber(reader.GetValue(columns[2])),
                    ReadNumber(reader.GetValue(columns[3])),
                    ReadNumber(reader.GetValue(columns[4])),
                    ReadNumber(reader.GetValue(columns[5])),
                    sellQuantity,
                    ReadNumber(reader.GetValue(columns[7])),
                    endingQuantity.Value,
                    ReadNumber(reader.GetValue(columns[9])),
                    ReadNumber(reader.GetValue(columns[10])),
                    ReadNumber(reader.GetValue(columns[11])),
                    Convert.ToString(
                        reader.GetValue(columns[12]),
                        CultureInfo.InvariantCulture),
                    reader.GetNumberFormatString(columns[12], CultureInfo.InvariantCulture),
                    capitalIncreaseQuantity,
                    section,
                    BondLicenseStatus: bondColumns is null
                       ? null
                       : Convert.ToString(reader.GetValue(bondColumns[0]), CultureInfo.InvariantCulture),
                    BondExchange: bondColumns is null
                       ? null
                       : Convert.ToString(reader.GetValue(bondColumns[1]), CultureInfo.InvariantCulture),
                    BondIssueDate: bondColumns is null
                       ? null
                       : NormalizeBondDate(reader.GetValue(bondColumns[2])),
                    BondMaturityDate: bondColumns is null
                       ? null
                       : NormalizeBondDate(reader.GetValue(bondColumns[3])),
                    BondNominalInterestRate: bondColumns is null
                       ? null
                       : ReadNumber(reader.GetValue(bondColumns[4])),
                    BondEffectiveInterestRate: bondColumns is null
                       ? null
                       : ReadNumber(reader.GetValue(bondColumns[5]))));
            }
            Console.WriteLine(
                $"Fund: Sheet={reader.Name}, " +
                $"NormalizedSheet={sheetName}, " +
                $"PendingPositions={positions.Count}, " +
                $"TotalPositions={allPositions.Count}, " +
                $"HeaderMatched={columns is not null}");
            if ((sheetName == "سهام" || isFundUnitSheet) &&
                positions.Count > 0)
            {
                allPositions.AddRange(positions);

                tableCount++;

                reportedTotalQuantity = null;

                positions.Clear();
            }
        } while (reader.NextResult());

        reportPeriodEndDate ??= coverPeriodEndDate;
        if (reportPeriodEndDate is null &&
            incomeResults.Count > 0)
        {
            string? incomePeriod =
                incomeResults[0].PeriodEndDate;

            if (!string.IsNullOrWhiteSpace(incomePeriod) &&
                incomeResults.All(x =>
                    (x.Status is "Success" or "TotalMismatch") &&
                    x.PeriodEndDate == incomePeriod))
            {
                reportPeriodEndDate = incomePeriod;
            }
        }
        var income = CompleteIncomeResult(
            incomeResults,
            availableSheets,
            reportPeriodEndDate);
        
        Console.WriteLine(
            $"Fund: ReadExcel summary: " +
            $"Period={reportPeriodEndDate ?? "NULL"}, " +
            $"Tables={tableCount}, " +
            $"Positions={allPositions.Count}, " +
            $"BankDeposits={allBankDeposits.Count}, " +
            $"Adjustments={allValuationAdjustments.Count}");

        if ((tableCount > 0 || allBankDeposits.Count > 0) &&
            reportPeriodEndDate is not null)
        {
            return new FundPortfolioReport(
                reportPeriodEndDate,
                allPositions,
                reportedTotalQuantity,
                allBankDeposits,
                allValuationAdjustments,
                income);
        }
        throw new InvalidDataException(
            "Fund portfolio table was not found or is incomplete.");
    }

    private static (
        int[] Columns,
        int? CapitalColumn,
        string Section,
        int[]? BondColumns)? MatchPortfolioHeaders(string[] headers)
    {
        // Portfolio layout with merged buy/sell headers.
        if (headers.Length >= 14 &&
            (headers[0] is "شرکت" or "نامشرکت") &&
            headers[1] == "تعداد" &&
            headers[2] == "بهایتمامشده" &&
            headers[3] == "خالصارزشفروش" &&
            headers[4] == "خریدطیدوره" &&
            headers[5].Length == 0 &&
            headers[6].Length == 0 &&
            headers[7] == "فروشطیدوره" &&
            headers[8].Length == 0 &&
            headers[9] == "تعداد" &&
            headers[10] == "قیمتبازارهرسهم" &&
            headers[11] == "بهایتمامشده" &&
            headers[12] == "خالصارزشفروش" &&
            (headers[13] is "درصدبهکلداراییها" or 
                            "درصدبهخالصداراییها"))
        {
            return (
                new[]
                {
            0, 1, 2, 3,
            5, 6,
            7, 8,
            9, 10, 11, 12, 13
                },
                4,
                "Equity",
                null);
        }
        string[] expectedHeaders =
        [
            "نامشرکت",
        "تعداد",
        "بهایتمامشده",
        "خالصارزشفروش",
        "تعداد",
        "بهایتمامشده",
        "تعداد",
        "مبلغفروش",
        "تعداد",
        "قیمتبازارهرسهم",
        "بهایتمامشده",
        "خالصارزشفروش",
        "درصدبهکلداراییها"
        ];

        var cells = headers
            .Select((text, index) => (
                Index: index,
                Text: text switch
                {
                    "شرکت" => "نامشرکت",
                    "صندوق" => "نامشرکت",
                    "تعدادواحد" => "تعداد",
                    "قیمتابطال/بازارهرواحد" => "قیمتبازارهرسهم",
                    "درصدبهکلخالصارزشداراییها" => "درصدبهکلداراییها",
                    "درصدبهخالصداراییها" => "درصدبهکلداراییها",
                    "قیمتبازار" => "قیمتبازارهرسهم",
                    "درصدبهکلداراییهایصندوق" => "درصدبهکلداراییها",
                    "مبلغخرید" => "بهایتمامشده",
                    "ناماوراق" => "نامشرکت",
                    "قیمتبازارهرورقه" => "قیمتبازارهرسهم",
                    _ => text
                }))
            .Where(x => x.Text.Length > 0)
            .ToList();

        // Ignore auxiliary columns after the portfolio table.
        int lastPortfolioColumn = cells.FindIndex(x =>
            x.Text == "درصدبهکلداراییها");

        if (lastPortfolioColumn >= 0)
        {
            cells.RemoveRange(
                lastPortfolioColumn + 1,
                cells.Count - lastPortfolioColumn - 1);
        }

        int[]? bondColumns = null;

        if (cells.Count == 19 &&
            headers[cells[0].Index] == "ناماوراق")
        {
            bondColumns = cells
                .Skip(1)
                .Take(6)
                .Select(x => x.Index)
                .ToArray();

            cells.RemoveRange(1, 6);
        }
        int? capitalColumn = null;

        if (cells.Count == 14 &&
            cells[4].Text is "افزایشسرمایه"
                or "تعدادافزایشسرمایه")
        {
            capitalColumn = cells[4].Index;
            cells.RemoveAt(4);
        }

        if (!cells.Select(x => x.Text)
            .SequenceEqual(expectedHeaders))
        {
            return null;
        }

        string section = headers[cells[0].Index] switch
        {
            "صندوق" => "FundUnit",
            "ناماوراق" => "Bond",
            _ => "Equity"
        };
        return (
            cells.Select(x => x.Index).ToArray(),
            capitalColumn,
            section,
            bondColumns);
    }
    private static int[]? MatchBankDepositHeaders(string[] headers)
    {
        string[] expectedHeaders =
        [
            "سپردههایبانکی",
        "مبلغ",
        "افزایش",
        "کاهش",
        "مبلغ",
        "درصدبهکلداراییها"
        ];

        var cells = headers
            .Select((text, index) => (
                Index: index,
                Text: text switch
                  {
                      "درصدبهکلدارایی" => "درصدبهکلداراییها",
                      "درصدبهخالصداراییها" => "درصدبهکلداراییها",
                      "سپرده" => "سپردههایبانکی",
                      _ => text
                  }))
            .Where(x => x.Text.Length > 0)
            .ToArray();

        if (!cells.Select(x => x.Text).SequenceEqual(expectedHeaders))
        {
            return null;
        }

        return cells.Select(x => x.Index).ToArray();
    }
    private static int[]? MatchValuationAdjustmentHeaders(string[] headers)
    {
        string[] expectedHeaders =
        [
            "ناماوراقبهادار",
            "تعداد",
            "قیمتپایانی",
            "قیمتتعدیلشده",
            "درصدتعدیل",
            "خالصارزشفروشتعدیلشده",
            "دلیلتعدیل"
        ];

        var cells = headers
            .Select((text, index) => (
               Index: index,
               Text: text switch
               {
                   "نامشرکت" => "ناماوراقبهادار",
                   "قیمتپسازتعدیل" => "قیمتتعدیلشده",
                   "ارزشناشیازتعدیلقیمت" => "خالصارزشفروشتعدیلشده",
                   "دلایل" => "دلیلتعدیل",
                   _ => text
               }))
            .Where(x => x.Text.Length > 0)
            .ToArray();

        if (!cells.Select(x => x.Text).SequenceEqual(expectedHeaders))
        {
            return null;
        }

        return cells.Select(x => x.Index).ToArray();
    }
    private static List<FundValuationAdjustmentRow>
    ReadValuationAdjustments(
        IExcelDataReader reader,
        int[] columns)
    {
        var adjustments = new List<FundValuationAdjustmentRow>();
        
        while (reader.Read())
        {
            string name = Convert.ToString(
                reader.GetValue(columns[0]),
                CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            if (Normalize(name) is "جمع" or "جمعکل")
            {
                break;
            }

            decimal? quantity = ReadNumber(
                reader.GetValue(columns[1]));

            if (!quantity.HasValue)
            {
                break;
            }

            adjustments.Add(new FundValuationAdjustmentRow(
                name,
                quantity,
                ReadNumber(reader.GetValue(columns[2])),
                ReadNumber(reader.GetValue(columns[3])),
                reader.GetValue(columns[4]) is string percent &&
                    percent.Trim().EndsWith('%')
                       ? ReadNumber(percent.Trim().TrimEnd('%')) / 100m
                       : ReadNumber(reader.GetValue(columns[4])),
                ReadNumber(reader.GetValue(columns[5])),
                Convert.ToString(
                    reader.GetValue(columns[6]),
                    CultureInfo.InvariantCulture)));
        }

        return adjustments;
    }
    private static List<FundBankDepositRow> ReadBankDeposits(
    IExcelDataReader reader,
    int[] columns)
    {
        var deposits = new List<FundBankDepositRow>();
        var totals = new decimal[4];
        bool hasAggregateDeposit = false;

        while (reader.Read())
        {
            string name = (
                Convert.ToString(
                    reader.GetValue(columns[0]),
                    CultureInfo.InvariantCulture) +
                    (columns[0] + 1 < columns[1]
                 ? Convert.ToString(reader.GetValue(columns[0] + 1), CultureInfo.InvariantCulture)
                 : string.Empty)).Trim();

            if (Normalize(name) is "جمع" or "جمعکل")
            {
                return deposits;
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                bool isTotal = deposits.Count > 0 &&
                    Enumerable.Range(0, 4).All(i =>
                        (Convert.ToString(
                            reader.GetValue(columns[i + 1]),
                            CultureInfo.InvariantCulture) ?? string.Empty)
                        .Any(char.IsDigit)) &&
                    Enumerable.Range(0, 4).All(i =>
                        Math.Abs(
                            (ReadNumber(reader.GetValue(columns[i + 1])) ?? 0m)
                            - totals[i]) <= deposits.Count);

                if (isTotal)
                {
                    return deposits;
                }

                continue;
            }

            var amounts = Enumerable.Range(1, 4)
                .Select(i => ReadNumber(reader.GetValue(columns[i])))
                .ToArray();

            hasAggregateDeposit = Normalize(name) == "سپردههایبانکی";

            // The aggregate layout can place the decrease value inside
            // the span between its header and the ending amount header.
            if (hasAggregateDeposit &&
                (reader.GetValue(columns[3]) is null or DBNull))
            {
                int[] candidates = Enumerable.Range(
                        columns[3] + 1,
                        columns[4] - columns[3] - 1)
                    .Where(i => reader.GetValue(i) is not (null or DBNull))
                    .ToArray();

                if (candidates.Length == 1)
                {
                    amounts[2] = ReadNumber(reader.GetValue(candidates[0]));
                }
                else
                {
                    // Do not accept an ambiguous decrease value through
                    // the single-row fallback below.
                    hasAggregateDeposit = false;
                }
            }

            for (int i = 0; i < totals.Length; i++)
            {
                totals[i] += amounts[i] ?? 0m;
            }

            deposits.Add(new FundBankDepositRow(
                name,
                amounts[0],
                amounts[1],
                amounts[2],
                amounts[3],
                Convert.ToString(
                    reader.GetValue(columns[5]),
                    CultureInfo.InvariantCulture),
                reader.GetNumberFormatString(
                    columns[5],
                    CultureInfo.InvariantCulture)));
        }

        // Some aggregate tables have no separate four-column total row.
        decimal difference = totals[0] + totals[1] - totals[2] - totals[3];

        Console.WriteLine(
            $"BANK RESULT: Aggregate={hasAggregateDeposit}, " +
            $"Count={deposits.Count}, Opening={totals[0]}, " +
            $"Increase={totals[1]}, Decrease={totals[2]}, " +
            $"Ending={totals[3]}, Difference={difference}");

        if (hasAggregateDeposit &&
            deposits.Count == 1 &&
            totals[3] > 0m &&
            Math.Abs(difference) <= 1m)
        {
            return deposits;
        }

        throw new InvalidDataException(
            "Bank deposit table is incomplete.");
    }
    private static decimal? ReadNumber(object? value)
    {
        if (value is null || value is DBNull)
        {
            return 0m;
        }

        if (value is not string text)
        {
            return Convert.ToDecimal(
                value, CultureInfo.InvariantCulture);
        }

        text = Normalize(text)
            .Replace("٬", ",", StringComparison.Ordinal)
            .Replace("٫", ".", StringComparison.Ordinal)
            .Replace("−", "-", StringComparison.Ordinal);

        if (text.Length == 0 || 
            text.All(c => c is '-' or '–' or '—' or '.' or '…'))
        {
            return 0m;
        }

        return decimal.Parse(
            text,
            NumberStyles.Number |
            NumberStyles.AllowParentheses |
            NumberStyles.AllowExponent,
            CultureInfo.InvariantCulture);
    }

    private static string Normalize(string value)
    {
        var result = new StringBuilder(value.Length);

        foreach (char c in value)
        {
            if (char.IsWhiteSpace(c) ||
                char.GetUnicodeCategory(c) ==
                    UnicodeCategory.Format)
            {
                continue;
            }

            result.Append(c switch
            {
                >= '۰' and <= '۹' =>
                    (char)('0' + c - '۰'),

                >= '٠' and <= '٩' =>
                    (char)('0' + c - '٠'),

                'ي' or 'ى' => 'ی',
                'ك' => 'ک',
                _ => c
            });
        }

        return result.ToString();
    }
    private static string? NormalizeBondDate(object? value)
    {
        string? text = Convert.ToString(
            value, CultureInfo.InvariantCulture);

        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string result = new string(
            text.Where(c =>
                !char.IsControl(c) &&
                char.GetUnicodeCategory(c) != UnicodeCategory.Format)
            .ToArray()).Trim();

        return string.IsNullOrWhiteSpace(result)
            ? null
            : result;
    }
}

internal sealed record FundPortfolioReport(
    string PeriodEndDate,
    IReadOnlyList<FundPortfolioRow> Positions,
    decimal? ReportedTotalQuantity,    
    IReadOnlyList<FundBankDepositRow>? BankDeposits = null,
    IReadOnlyList<FundValuationAdjustmentRow>? ValuationAdjustments = null,
    FundIncomeReadResult? Income = null);
internal sealed record FundPortfolioRow(
    string CompanyName,
    decimal? BeginningQuantity,
    decimal? BeginningCost,
    decimal? BeginningNetSaleValue,
    decimal? BuyQuantity,
    decimal? BuyCost,
    decimal? SellQuantity,
    decimal? SellAmount,
    decimal EndingQuantity,
    decimal? EndingMarketPrice,
    decimal? EndingCost,
    decimal? EndingNetSaleValue,
    string? AssetWeightRaw,
    string? AssetWeightFormat,
    decimal? CapitalIncreaseQuantity = null,
    string Section = "Equity",
    string? BondLicenseStatus = null,
    string? BondExchange = null,
    string? BondIssueDate = null,
    string? BondMaturityDate = null,
    decimal? BondNominalInterestRate = null,
    decimal? BondEffectiveInterestRate = null);
internal sealed record FundBankDepositRow(
    string BankName,
    decimal? BeginningAmount,
    decimal? IncreaseAmount,
    decimal? DecreaseAmount,
    decimal? EndingAmount,
    string? AssetWeightRaw,
    string? AssetWeightFormat);
internal sealed record FundValuationAdjustmentRow(
    string SecurityName,
    decimal? Quantity,
    decimal? ClosingPrice,
    decimal? AdjustedPrice,
    decimal? AdjustmentPercent,
    decimal? AdjustedNetSaleValue,
    string? AdjustmentReason);
