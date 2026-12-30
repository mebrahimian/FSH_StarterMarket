using ExcelDataReader;
using System.Globalization;
using System.Text.RegularExpressions;

namespace FSH.Modules.MarketIntelligence.Services.Codal.Funds;

public sealed partial class FundPortfolioReader
{
    private static string NormalizeIncomeText(string value) =>
        Normalize(value).Replace('آ', 'ا');

    private static bool IsIncomeSummarySheet(string sheetName)
    {
        string name = NormalizeIncomeText(sheetName);

        name = Regex.Replace(
            name,
            @"\(\d+\)$",
            string.Empty,
            RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(2));

        return name is
            "درامد" or
            "درامدها" or
            "جمعدرامدها" or
            "درامدحاصلازسرمایهگذاریها";
    }
    private static int? DetectIncomeBasis(string text)
    {
        string normalized = NormalizeIncomeText(text);

        if (normalized.Contains(
            "ازابتدایسال", StringComparison.Ordinal))
        {
            return 2;
        }

        if (normalized.Contains(
            "منتهیبه", StringComparison.Ordinal))
        {
            return 1;
        }

        return null;
    }
    private static int? DetectIncomeColumnBasis(string text)
    {
        string normalized = NormalizeIncomeText(text);

        if (normalized.StartsWith(
            "ازابتدایسال", StringComparison.Ordinal))
        {
            return 2;
        }

        if (normalized.StartsWith(
            "طیماه", StringComparison.Ordinal) ||
            normalized == "ماهانه")
        {
            return 1;
        }

        return null;
    }
    private static bool IsIncomeSummaryRow(IExcelDataReader reader)
    {
        var cells = Enumerable.Range(0, reader.FieldCount)
            .Select(i => NormalizeIncomeText(
                IncomeCellText(reader, i) ?? string.Empty))
            .ToArray();

        int description = Array.FindIndex(cells, x =>
            x is "شرح" or "شرحدرامد" or "توضیحات");

        int note = Array.FindIndex(cells, x =>
            x is "یادداشت" or "شمارهیادداشت");

        int amount = Array.FindIndex(cells, x =>
            x is "مبلغ" or "مبلغ(ریال)" or "مبلغریال");

        int incomeWeight = Array.FindIndex(cells, x =>
            x.Contains(
                "درصدازکلدرامد",
                StringComparison.Ordinal));

        return amount >= 0 &&
               incomeWeight > amount &&
               (
                   description >= 0 ||
                   (
                       note > 0 &&
                       note < amount &&
                       cells.Take(note).All(string.IsNullOrEmpty)
                   )
               );
    }
    private static FundIncomeReadResult IncomeFailure(string status, string detail) =>
        new(status, [], null, detail, []);

    private static FundIncomeReadResult CompleteIncomeResult(
    List<FundIncomeReadResult> results,
    List<string> sheets,
    string? portfolioPeriod)
    {
        FundIncomeReadResult Fail(string status, string detail) =>
            IncomeFailure(status, detail) with
            {
                AvailableSheets = sheets.ToArray()
            };

        if (results.Count == 0)
        {
            return Fail(
                "MissingSheet",
                "No recognized income summary sheet.");
        }

        var allRows = new List<FundIncomeRow>();
        var detectedBases = new HashSet<int?>();
        var warnings = new List<string>();

        string? period = null;

        foreach (var result in results)
        {
            if (result.Status is not ("Success" or "TotalMismatch"))
            {
                return result with
                {
                    AvailableSheets = sheets.ToArray()
                };
            }

            if (result.PeriodEndDate is not null &&
                result.PeriodEndDate != portfolioPeriod)
            {
                return Fail(
                    "PeriodMismatch",
                    $"Income={result.PeriodEndDate}; Portfolio={portfolioPeriod}");
            }

            period ??= result.PeriodEndDate;

            if (result.Rows.Count == 0)
            {
                return Fail(
                    "InvalidRow",
                    "No income rows found.");
            }

            var bases = result.Rows
                .Select(x => x.IncomeBasis)
                .Distinct()
                .ToArray();

            foreach (int? basis in bases)
            {
                if (results.Count > 1 && basis is null)
                {
                    return Fail(
                        "MultipleSummarySheets",
                        "Income basis is unknown in multiple summary sheets.");
                }

                if (!detectedBases.Add(basis))
                {
                    return Fail(
                        "MultipleSummarySheets",
                        $"Duplicate income basis: {basis}");
                }
            }

            allRows.AddRange(result.Rows);

            if (result.Status == "TotalMismatch")
            {
                warnings.Add(
                    $"IncomeBasis={string.Join(",", bases)}; {result.Detail}");
            }
        }

        return new FundIncomeReadResult(
            warnings.Count > 0 ? "TotalMismatch" : "Success",
            allRows.ToArray(),
            period,
            warnings.Count > 0
                ? string.Join(" || ", warnings)
                : null,
            sheets.ToArray());
    }

    private static bool IsIncomeDetailSheet(string sheetName)
    {
        string name = NormalizeIncomeText(sheetName);

        return name.StartsWith("درامدسرمایهگذاریدر", StringComparison.Ordinal)
            || name.StartsWith("درامدسرمایهگذاریمشتقه", StringComparison.Ordinal)
            || name.StartsWith("درامدسپردهبانکی", StringComparison.Ordinal)
            || name.StartsWith("درامدسود", StringComparison.Ordinal)
            || name.StartsWith("درامدناشیاز", StringComparison.Ordinal)
            || name.StartsWith("درامداعمالاختیار", StringComparison.Ordinal)
            || name.StartsWith("سوداوراق", StringComparison.Ordinal)
            || name.StartsWith("سودسپردهبانکی", StringComparison.Ordinal)
            || name == "سایردرامدها"
            || name == "سودترجیحی"
            || name == "مبالغتخصیصیاوراق";
    }
    private static FundIncomeReadResult ReadIncomeSummarySheet(
    IExcelDataReader reader,
    bool currentRowAlreadyRead = false,
    IReadOnlyList<string>? precedingPeriodHeaders = null)
    {
        var rows = new List<FundIncomeRow>();
        var observedHeaders = new List<string>();
        string[]? previousIncomeHeader = null;
        string? period = null;
        int? incomeBasis = null;
        if (precedingPeriodHeaders is not null)
        {
            foreach (string header in precedingPeriodHeaders)
            {
                int? basis = DetectIncomeBasis(header);

                if (basis.HasValue &&
                    (incomeBasis is null || basis == 2))
                {
                    incomeBasis = basis;
                }

                Match periodMatch = Regex.Match(
                    header,
                    @"منتهیبه(?<date>\d{4}/\d{2}/\d{2})",
                    RegexOptions.CultureInvariant,
                    TimeSpan.FromSeconds(2));

                if (periodMatch.Success)
                {
                    string detected = periodMatch.Groups["date"].Value;

                    if (period is not null && period != detected)
                    {
                        return IncomeFailure(
                            "PeriodMismatch",
                            $"Conflicting income dates: {period}, {detected}");
                    }

                    period = detected;
                }
            }
        }
        int description = -1, note = -1, amount = -1, incomeWeight = -1, assetWeight = -1;
        bool headerMatched = false;
        int periodControlColumn = -1;
        int yearControlColumn = -1;
        try
        {
            while (currentRowAlreadyRead || reader.Read())
            {
                currentRowAlreadyRead = false;
                if (!headerMatched)
                {
                    var cells = Enumerable.Range(0, reader.FieldCount)
                        .Select(i => NormalizeIncomeText(IncomeCellText(reader, i) ?? string.Empty)).ToArray();
                    string text = string.Concat(cells);
                    int periodColumn = Array.IndexOf(cells, "دوره");
                    int yearColumn = Array.IndexOf(cells, "سال");

                    if (periodColumn >= 0 &&
                        yearColumn > periodColumn)
                    {
                        periodControlColumn = periodColumn;
                        yearControlColumn = yearColumn;
                    }
                    int? detectedBasis = DetectIncomeBasis(text);

                    if (detectedBasis.HasValue && (incomeBasis is null || detectedBasis == 2))
                    {
                        incomeBasis = detectedBasis;
                    }
                    if (text.Length == 0)
                    {
                        continue;
                    }
                    string[]? groupHeaders = previousIncomeHeader;
                    previousIncomeHeader = cells;
                    if (observedHeaders.Count < 20)
                    {
                        observedHeaders.Add(string.Join(" | ", cells.Where(x => x.Length > 0)));
                    }
                    Match match = Regex.Match(text, @"منتهیبه(?<date>\d{4}/\d{2}/\d{2})",
                        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
                    if (match.Success)
                    {
                        string detected = match.Groups["date"].Value;
                        if (period is not null && period != detected)
                        {
                            return IncomeFailure("PeriodMismatch", $"Conflicting income dates: {period}, {detected}");
                        }
                        period = detected;
                    }
                    description = Array.FindIndex(cells, x => x is "شرح" or "شرحدرامد" or "توضیحات");

                    note = Array.FindIndex(cells, x => x is "یادداشت" or "شمارهیادداشت");

                    amount = Array.FindIndex(cells, x => x is "مبلغ" or "مبلغ(ریال)" or "مبلغریال");

                    incomeWeight = Array.FindIndex(cells,   x => x.Contains("درصدازکلدرامد", StringComparison.Ordinal));

                    assetWeight = Array.FindIndex(cells,
                        x => x.Contains("درصدازکلدارا", StringComparison.Ordinal) ||
                             x.Contains("درصدبهکلدارا", StringComparison.Ordinal));

                    headerMatched = amount >= 0 &&
                        (description >= 0 ||
                        (note > 0 &&
                        note < amount &&
                        incomeWeight > amount &&
                        cells.Take(note).All(string.IsNullOrEmpty)));
                    if (headerMatched)
                    {
                        int[] amountColumns = Enumerable.Range(0, cells.Length)
                            .Where(i => cells[i] is
                                "مبلغ" or "مبلغ(ریال)" or "مبلغریال")
                            .ToArray();

                        if (amountColumns.Length > 1)
                        {
                            return ReadDualIncomeSummaryRows(
                                reader,
                                cells,
                                groupHeaders,
                                amountColumns,
                                description,
                                note,
                                period);
                        }
                    }
                    continue;
                }
                // Detect the description column when its header is blank.
                if (description < 0)
                {
                    string amountText = NormalizeIncomeText(
                        IncomeCellText(reader, amount) ?? string.Empty);

                    if (amountText is "" or "ریال")
                    {
                        continue;
                    }

                    int[] candidates = Enumerable.Range(0, note)
                        .Where(i =>
                            (IncomeCellText(reader, i) ?? string.Empty)
                                .Any(char.IsLetter))
                        .ToArray();

                    if (candidates.Length != 1)
                    {
                        return IncomeFailure(
                            "UnknownHeaders",
                            "Cannot identify unlabeled income description column.");
                    }

                    description = candidates[0];
                }
                string? raw = IncomeCellText(reader, description);
                if (string.IsNullOrWhiteSpace(raw))
                {
                    if (rows.Count == 0 &&
                        NormalizeIncomeText(
                            IncomeCellText(reader, amount) ?? string.Empty) == "ریال")
                    {
                        continue;
                    }
                    decimal? total = ReadIncomeNumber(
                        reader, amount, false);

                    if (rows.Count == 0)
                    {
                        if (total.HasValue)
                        {
                            return IncomeFailure(
                                "InvalidRow",
                                "Income amount without description.");
                        }

                        continue;
                    }

                    if (total.HasValue)
                    {
                        decimal sum = rows.Sum(x => x.IncomeAmountRial);

                        if (total.Value != sum)
                        {
                            return new FundIncomeReadResult(
                                "TotalMismatch",
                                rows.ToArray(),
                                period,
                                $"Reported={total}; Calculated={sum}",
                                []);
                        }
                    }

                    return new FundIncomeReadResult(
                        "Success", rows.ToArray(), period, null, []);
                }
                string name = NormalizeIncomeText(raw);
                if (name is "جمع" or "جمعکل" or "جمعدرامدها" or "جمعکلدرامدها")
                {
                    // Temporary diagnostic log
                    Console.WriteLine(
                        $"Fund: INCOME TOTAL Row={reader.Depth + 1}, " +
                        $"AmountColumn={amount}, " +
                        string.Join(" | ",
                            Enumerable.Range(0, reader.FieldCount)
                                .Select(i =>
                                    $"{i}=[{IncomeCellText(reader, i)}]")));

                    decimal? total = ReadIncomeNumber(reader, amount, false);

                    decimal sum = rows.Sum(x => x.IncomeAmountRial);

                    if (rows.Count == 0)
                    {
                        return IncomeFailure(
                            "InvalidRow",
                            "No income rows found.");
                    }
                    // Resolve income basis using auxiliary control totals.
                    if (periodControlColumn >
                            Math.Max(amount, Math.Max(incomeWeight, assetWeight)) &&
                        yearControlColumn > periodControlColumn)
                    {
                        int? confirmedBasis = null;
                        int? candidateBasis = null;

                        while (reader.Read())
                        {
                            if (reader.GetValue(periodControlColumn) is not double ||
                                reader.GetValue(yearControlColumn) is not double)
                            {
                                candidateBasis = null;
                                continue;
                            }

                            decimal? periodValue = ReadIncomeNumber(
                                reader, periodControlColumn, false);

                            decimal? yearValue = ReadIncomeNumber(
                                reader, yearControlColumn, false);

                            if (candidateBasis.HasValue &&
                                periodValue == 0m &&
                                yearValue == 0m)
                            {
                                confirmedBasis = candidateBasis;
                                break;
                            }

                            bool matchesPeriod = total.HasValue &&
                                periodValue == total;

                            bool matchesYear = total.HasValue &&
                                yearValue == total;

                            if (matchesPeriod == matchesYear)
                            {
                                candidateBasis = null;
                            }
                            else if (matchesYear)
                            {
                                candidateBasis = 2;
                            }
                            else
                            {
                                candidateBasis = 1;
                            }
                        }

                        if (!confirmedBasis.HasValue)
                        {
                            return IncomeFailure(
                                "UnknownIncomeBasis",
                                "Income control totals could not confirm the basis.");
                        }

                        rows = rows
                            .Select(x => x with
                            {
                                IncomeBasis = confirmedBasis.Value
                            })
                            .ToList();

                        Console.WriteLine(
                            $"Fund: Income basis confirmed by control totals. " +
                            $"Basis={confirmedBasis.Value}");
                    }
                    if (total.HasValue && total.Value != sum)
                    {
                        return new FundIncomeReadResult(
                            "TotalMismatch",
                            rows.ToArray(),
                            period,
                            $"Reported={total}; Calculated={sum}; Rows={rows.Count}",
                            []);
                    }

                    return new FundIncomeReadResult(
                        "Success", rows.ToArray(), period, null, []);
                }
                decimal? value = ReadIncomeNumber(reader, amount, false);
                if (value is null)
                {
                    return IncomeFailure("InvalidRow", $"Missing income amount: {raw}");
                }
                string? noteText = note >= 0 ? IncomeCellText(reader, note) : null;
                if (raw.Length > 512 || noteText?.Length > 100)
                {
                    return IncomeFailure("InvalidRow", "Income description or note exceeds storage limit.");
                }
                rows.Add(new FundIncomeRow(
                    rows.Count + 1,
                    raw,
                    noteText,
                    value.Value,
                    ReadIncomeNumber(reader, incomeWeight, true),
                    ReadIncomeNumber(reader, assetWeight, true),
                    incomeBasis));
            }
        }
        catch (FormatException ex)
        {
            return IncomeFailure("InvalidNumber", ex.Message);
        }
        catch (OverflowException ex)
        {
            return IncomeFailure("InvalidNumber", ex.Message);
        }
        catch (InvalidCastException ex)
        {
            return IncomeFailure("InvalidNumber", ex.Message);
        }
        return headerMatched
            ? IncomeFailure("MissingTotal", "Income summary ended without a total row.")
            : IncomeFailure("UnknownHeaders", string.Join(" || ", observedHeaders));
    }
    private static FundIncomeReadResult ReadDualIncomeSummaryRows(
    IExcelDataReader reader,
    string[] headers,
    string[]? groupHeaders,
    int[] amountColumns,
    int description,
    int note,
    string? period)
    {
        if (amountColumns.Length != 2 ||
            groupHeaders is null ||
            groupHeaders.Length != headers.Length)
        {
            return IncomeFailure(
                "UnknownHeaders",
                "Cannot identify dual income column groups.");
        }

        int[] groupStarts = Enumerable.Range(0, groupHeaders.Length)
            .Where(i => DetectIncomeColumnBasis(
                groupHeaders[i]).HasValue)
            .ToArray();

        if (groupStarts.Length != 2 ||
            groupStarts[0] > amountColumns[0] ||
            groupStarts[1] <= amountColumns[0] ||
            groupStarts[1] > amountColumns[1] ||
            description >= amountColumns[0] ||
            note >= amountColumns[0])
        {
            return IncomeFailure(
                "UnknownHeaders",
                "Income column groups do not match amount columns.");
        }

        var groups = new List<(
            int Basis,
            int Amount,
            int IncomeWeight,
            int AssetWeight)>();

        for (int i = 0; i < amountColumns.Length; i++)
        {
            int start = groupStarts[i];

            int end = i + 1 < groupStarts.Length
                ? groupStarts[i + 1]
                : headers.Length;

            int? basis = DetectIncomeColumnBasis(
                groupHeaders[start]);

            if (!basis.HasValue ||
                groups.Any(x => x.Basis == basis.Value))
            {
                return IncomeFailure(
                    "UnknownHeaders",
                    "Unknown or duplicate income column basis.");
            }

            int amount = amountColumns[i];

            int incomeWeight = Array.FindIndex(
                headers,
                start,
                end - start,
                x => x.Contains(
                    "درصدازکلدرامد",
                    StringComparison.Ordinal));

            int assetWeight = Array.FindIndex(
                headers,
                start,
                end - start,
                x => x.Contains(
                         "درصدازکلدارا",
                         StringComparison.Ordinal) ||
                     x.Contains(
                         "درصدبهکلدارا",
                         StringComparison.Ordinal));

            if (incomeWeight <= amount ||
                (assetWeight >= 0 && assetWeight <= amount))
            {
                return IncomeFailure(
                    "UnknownHeaders",
                    $"Invalid income columns for basis {basis}");
            }

            groups.Add((
                basis.Value,
                amount,
                incomeWeight,
                assetWeight));

            Console.WriteLine(
                $"Fund: IncomeBasis={basis}, " +
                $"AmountColumn={amount}, " +
                $"IncomeWeightColumn={incomeWeight}, " +
                $"AssetWeightColumn={assetWeight}");
        }

        var rows = new List<FundIncomeRow>();

        int rowSequence = 0;

        while (reader.Read())
        {
            bool isUnitRow = groups.All(group =>
                NormalizeIncomeText(
                    IncomeCellText(reader, group.Amount)
                    ?? string.Empty) is "" or "ریال");

            if (description < 0)
            {
                if (isUnitRow)
                {
                    continue;
                }

                int[] candidates = Enumerable.Range(0, note)
                    .Where(i =>
                        (IncomeCellText(reader, i) ?? string.Empty)
                        .Any(char.IsLetter))
                    .ToArray();

                if (candidates.Length != 1)
                {
                    return IncomeFailure(
                        "UnknownHeaders",
                        "Cannot identify income description column.");
                }

                description = candidates[0];
            }

            string? raw = IncomeCellText(reader, description);

            string name = NormalizeIncomeText(
                raw ?? string.Empty);

            bool isTotal = name is
                "جمع" or
                "جمعکل" or
                "جمعدرامدها" or
                "جمعکلدرامدها";

            if (string.IsNullOrWhiteSpace(raw) || isTotal)
            {
                if (!isTotal && isUnitRow)
                {
                    continue;
                }

                if (rows.Count == 0)
                {
                    return IncomeFailure(
                        "InvalidRow",
                        "Income total or amount without income rows.");
                }

                var warnings = new List<string>();

                foreach (var group in groups)
                {
                    decimal? total = ReadIncomeNumber(
                        reader, group.Amount, false);

                    decimal sum = rows
                        .Where(x => x.IncomeBasis == group.Basis)
                        .Sum(x => x.IncomeAmountRial);

                    Console.WriteLine(
                        $"Fund: Income total. Basis={group.Basis}, " +
                        $"Reported={total}, Calculated={sum}");

                    if (total.HasValue && total.Value != sum)
                    {
                        warnings.Add(
                            $"Basis={group.Basis}; " +
                            $"Reported={total}; Calculated={sum}; " +
                            $"Rows={rowSequence}");
                    }
                }

                return new FundIncomeReadResult(
                    warnings.Count > 0
                        ? "TotalMismatch"
                        : "Success",
                    rows.ToArray(),
                    period,
                    warnings.Count > 0
                        ? string.Join(" || ", warnings)
                        : null,
                    []);
            }

            string? noteText = note >= 0
                ? IncomeCellText(reader, note)
                : null;

            if (raw.Length > 512 || noteText?.Length > 100)
            {
                return IncomeFailure(
                    "InvalidRow",
                    "Income description or note exceeds storage limit.");
            }

            rowSequence++;

            foreach (var group in groups)
            {
                decimal? value = ReadIncomeNumber(
                    reader, group.Amount, false);

                if (value is null)
                {
                    return IncomeFailure(
                        "InvalidRow",
                        $"Missing income amount. " +
                        $"Basis={group.Basis}; Description={raw}");
                }

                rows.Add(new FundIncomeRow(
                    rowSequence,
                    raw,
                    noteText,
                    value.Value,
                    ReadIncomeNumber(
                        reader, group.IncomeWeight, true),
                    ReadIncomeNumber(
                        reader, group.AssetWeight, true),
                    group.Basis));
            }
        }

        return IncomeFailure(
            "MissingTotal",
            "Dual income summary ended without a total row.");
    }
    private static string? IncomeCellText(
    IExcelDataReader reader, int index)
    {
        if (index < 0 || index >= reader.FieldCount)
        {
            return null;
        }

        string? value = Convert.ToString(
            reader.GetValue(index),
            CultureInfo.InvariantCulture)?.Trim();

        return string.IsNullOrWhiteSpace(value)
            ? null
            : value;
    }

    private static decimal? ReadIncomeNumber(IExcelDataReader reader, int index, bool percent)
    {
        if (index < 0 || index >= reader.FieldCount)
        {
            return null;
        }
        string? text = IncomeCellText(reader, index);
        if (text is null)
        {
            return null;
        }
        object? value = reader.GetValue(index);
        if (value is bool or DateTime or TimeSpan)
        {
            throw new FormatException($"Unexpected income numeric value: {text}");
        }
        if (percent &&
            string.Equals(
                text.Trim().TrimEnd('%', '٪').Trim(),
                "NaN",
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        if (percent && (text.EndsWith('%') || text.EndsWith('٪')))
        {
            return ReadNumber(text.TrimEnd('%', '٪'));
        }
        decimal? number = ReadNumber(value);
        if (percent && value is not string &&
            reader.GetNumberFormatString(index, CultureInfo.InvariantCulture)?.Contains('%', StringComparison.Ordinal) == true)
        {
            number *= 100m;
        }
        return number;
    }

    
}
internal sealed record FundIncomeRow(
    int RowSequence,
    string RawDescription,
    string? NoteReference,
    decimal IncomeAmountRial,
    decimal? IncomeWeightPercent,
    decimal? TotalAssetsWeightPercent,
    int? IncomeBasis = null);
internal sealed record FundIncomeReadResult(
    string Status, IReadOnlyList<FundIncomeRow> Rows,
    string? PeriodEndDate, string? Detail, IReadOnlyList<string> AvailableSheets);

