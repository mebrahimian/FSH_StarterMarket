using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace FSH.Modules.MarketIntelligence.Services.Codal.Processors;

public static class MonthlyActivityCapitalExtractor
{
    public static (
        decimal? RegisteredCapitalMillionRial,
        decimal? UnregisteredCapitalMillionRial)
        Extract(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return (null, null);
        }

        return (
            ExtractValue(html, "ctl00_lblListedCapital"),
            ExtractValue(html, "ctl00_txbUnauthorizedCapital")
        );
    }

    private static decimal? ExtractValue(
        string html,
        string elementId)
    {
        string pattern =
            $"""<span\b[^>]*\bid\s*=\s*["']{Regex.Escape(elementId)}["'][^>]*>(?<value>.*?)</span\s*>""";

        Match match = Regex.Match(
            html,
            pattern,
            RegexOptions.IgnoreCase |
            RegexOptions.Singleline,
            TimeSpan.FromSeconds(2));

        if (!match.Success)
        {
            return null;
        }

        string value = WebUtility.HtmlDecode(
            match.Groups["value"].Value);
        value = Regex.Replace(
            value,
            "<[^>]+>",
            string.Empty,
            RegexOptions.None,
            TimeSpan.FromSeconds(2));


        value = value
            .Replace(",", string.Empty, StringComparison.Ordinal)
            .Replace("٬", string.Empty, StringComparison.Ordinal)
            .Replace('٫', '.')
            .Trim();

        for (int i = 0; i < 10; i++)
        {
            value = value
                .Replace((char)('۰' + i), (char)('0' + i))
                .Replace((char)('٠' + i), (char)('0' + i));
        }

        return decimal.TryParse(
            value,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out decimal capital) && capital >= 0
                ? capital
                : null;
    }
}