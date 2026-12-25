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
    internal async Task<FundPortfolioReport> ReadAsync(
    string disclosureUrl,
    CancellationToken cancellationToken = default)
    {
        string baseUrl = configuration["Codal:BaseUrl"]
            ?? throw new InvalidOperationException(
                "Codal:BaseUrl is not configured.");

        var attachmentUri = new Uri(
            new Uri(baseUrl), disclosureUrl);

        var totalWatch = Stopwatch.StartNew();

        Debug.WriteLine("Fund: Waiting for request gate...");

        string html = await requestGate.ExecuteAsync(
            async ct =>
            {
                Debug.WriteLine(
                    $"Fund: Gate entered after {totalWatch.Elapsed.TotalSeconds:F2}s");

                var httpWatch = Stopwatch.StartNew();

                string result = await httpClient.GetStringAsync(
                    attachmentUri, ct);

                Debug.WriteLine(
                    $"Fund: HTTP completed after {httpWatch.Elapsed.TotalSeconds:F2}s");

                return result;
            },
            cancellationToken);

        Debug.WriteLine(
            $"Fund: HTML total elapsed {totalWatch.Elapsed.TotalSeconds:F2}s");

        var links = new HashSet<string>(
    StringComparer.OrdinalIgnoreCase);

        var excelLinks = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        foreach (string row in Regex.Matches(
            html,
            @"<tr\b[^>]*>[\s\S]*?</tr>",
            RegexOptions.IgnoreCase |
            RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(5))
            .Select(match => match.Value))
        {
            string decodedRow = WebUtility.HtmlDecode(row);
            string normalized = Normalize(decodedRow);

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

            string url = WebUtility.HtmlDecode(
                link.Groups["url"].Value);

            if (decodedRow.Contains(
                    "/xls.gif",
                    StringComparison.OrdinalIgnoreCase))
            {
                excelLinks.Add(url);
            }

            if (normalized.Contains(
                    "پرتفوی", StringComparison.Ordinal) ||
                normalized.Contains(
                    "پورتفوی", StringComparison.Ordinal))
            {
                links.Add(url);
            }
        }

        // Fallback: use the only Excel attachment
        // when no portfolio attachment is identified by description.
        if (links.Count == 0 && excelLinks.Count == 1)
        {
            links.Add(excelLinks.Single());

            Console.WriteLine(
    $"Fund: Single Excel attachment selected by fallback. Count={excelLinks.Count}");
        }
        Console.WriteLine($"Fund: Attachment links found: {links.Count}");

        if (links.Count != 1)
        {
            throw new InvalidDataException(
                $"Expected one portfolio attachment. Found {links.Count}.");
        }

        var downloadUri = new Uri(
            attachmentUri, links.Single());

        Console.WriteLine($"Fund: Download URL: {downloadUri}");

        var downloadWatch = Stopwatch.StartNew();

        byte[] content = await requestGate.ExecuteAsync(
            async ct =>
            {
                Console.WriteLine(
                    $"Fund: Download gate entered after {downloadWatch.Elapsed.TotalSeconds:F2}s");

                var httpWatch = Stopwatch.StartNew();

                byte[] result = await httpClient.GetByteArrayAsync(
                    downloadUri, ct);

                Console.WriteLine(
                    $"Fund: Excel HTTP completed after {httpWatch.Elapsed.TotalSeconds:F2}s");

                return result;
            },
            cancellationToken);

        Debug.WriteLine($"Fund: Excel size: {content.Length} bytes");

        using var stream = new MemoryStream(content);

        var report = ReadExcel(stream);

        Console.WriteLine(
            $"Fund: Positions read: {report.Positions.Count}");

        Console.WriteLine(
            $"Fund: Total elapsed {totalWatch.Elapsed.TotalSeconds:F2}s");

        return report;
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
                    if ((sheetName is "جلد" or "روکش" or "صفحهنخست" or "سربرگ") && 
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

                    bool isPortfolioPeriodSheet = sheetName is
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
    "سپردههایبانکی";

                    Match dateMatch = Regex.Match(
                        headerText,
                        @"منتهیبه(?<date>\d{4}/\d{2}/\d{2})",
                        RegexOptions.CultureInvariant,
                        TimeSpan.FromSeconds(2));

                    if (dateMatch.Success)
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
                if ((normalizedName.StartsWith("دربازهفوق", StringComparison.Ordinal) &&
                    normalizedName.Contains("نداشتهاست", StringComparison.Ordinal)) ||
                    normalizedName is "نقلازصفحهقبل" or
                                      "نقلبهصفحهبعد" or
                                      "جمعنقلازصفحهقبل" or
                                      "جمعنقلبهصفحهبعد")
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
            headers[13] == "درصدبهکلداراییها" &&
            headers.Skip(14).All(string.IsNullOrEmpty))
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
