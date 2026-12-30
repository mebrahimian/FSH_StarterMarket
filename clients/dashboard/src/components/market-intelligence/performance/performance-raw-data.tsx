import { useTranslation } from "react-i18next";

import type {
    PerformanceMode,
    PerformanceSnapshot,
} from "@/api/market-intelligence";

type PerformanceRawDataProps = {
    mode: PerformanceMode;
    items: PerformanceSnapshot[];
    months: {
        prefix: string;
        monthNumber: number;
    }[];
};

const persianMonths = [
    "فروردین",
    "اردیبهشت",
    "خرداد",
    "تیر",
    "مرداد",
    "شهریور",
    "مهر",
    "آبان",
    "آذر",
    "دی",
    "بهمن",
    "اسفند",
];

export function PerformanceRawData({
    mode,
    items,
    months,
}: PerformanceRawDataProps) {
    const { i18n } = useTranslation();

    const isPersian = (
        i18n.resolvedLanguage ?? i18n.language
    ).toLowerCase().startsWith("fa");

    const tr = (fa: string, en: string) =>
        isPersian ? fa : en;

    const locale = isPersian ? "fa-IR" : "en-US";
    const isPortfolio = mode === "portfolio" || mode === "fund";

    const numberFormatter = new Intl.NumberFormat(
        locale,
        {
            maximumFractionDigits: isPortfolio ? 0 : 2,
        },
    );

    function formatNumber(
        value: number | null | undefined,
    ) {
        return value == null || !Number.isFinite(value)
            ? "—"
            : numberFormatter.format(value);
    }

    function renderAmount(
        value: number | null | undefined,
        border = false,
    ) {
        return (
            <td
                dir="ltr"
                className={`whitespace-nowrap p-3 text-center tabular-nums ${
                    border ? "border-e" : ""
                }`}
            >
                {formatNumber(value)}
            </td>
        );
    }

    const groups = [
        tr("فروش ماهانه (PTD)", "Monthly sales"),
        tr("فروش سه‌ماهه", "3-month sales"),
        tr("فروش شش‌ماهه", "6-month sales"),
        tr("فروش تجمعی (YTD)", "Fiscal YTD"),
    ];

    return (
        <div className="min-w-0 space-y-3">

            <div className="text-center text-sm font-medium">
                {tr(
                    "مبالغ مبنای محاسبات عملکرد",
                    "Underlying performance values",
                )}
            </div>

            {isPortfolio && (
                <p className="text-center text-xs text-muted-foreground">
                    {tr(
                        "مبالغ به میلیون ریال",
                        "Amounts in million IRR",
                    )}
                </p>
            )}

            <div className="overflow-x-auto rounded-lg border">

                <table
                    className={`w-full text-sm ${
                        isPortfolio
                            ? "min-w-[600px]"
                            : "min-w-[1100px]"
                    }`}
                >
                    <thead className="bg-muted/50">

                        {isPortfolio ? (
                            <tr className="border-b">

                                <th className="border-e p-3 text-center">
                                    {tr("ماه", "Month")}
                                </th>

                                <th className="p-3 text-center">
                                    {tr(
                                        "ارزش پرتفوی جاری",
                                        "Current portfolio value",
                                    )}
                                </th>

                                <th className="p-3 text-center">
                                    {tr(
                                        "ارزش سال قبل",
                                        "Prior year value",
                                    )}
                                </th>

                                <th className="p-3 text-center">
                                    {tr(
                                        "تاریخ ارزش‌گذاری",
                                        "Valuation date",
                                    )}
                                </th>

                            </tr>
                        ) : (
                            <>
                                <tr className="border-b">

                                    <th
                                        rowSpan={2}
                                        className="border-e p-3 text-center"
                                    >
                                        {tr("ماه", "Month")}
                                    </th>

                                    {groups.map(group => (
                                        <th
                                            key={group}
                                            colSpan={2}
                                            className="border-e p-3 text-center"
                                        >
                                            {group}
                                        </th>
                                    ))}

                                </tr>

                                <tr className="border-b text-xs">

                                    {groups.map(group => (
                                        <SubHeaders
                                            key={group}
                                            current={tr("جاری", "Current")}
                                            previous={tr("سال قبل", "Prior year")}
                                        />
                                    ))}

                                </tr>
                            </>
                        )}

                    </thead>

                    <tbody>

                        {months.map(({ prefix, monthNumber }) => {

                            const matchingItems = items.filter(
                                item =>
                                    item.periodEndDate.startsWith(
                                        `${prefix}/`,
                                    ),
                            );

                            const rows: (PerformanceSnapshot | null)[] =
                                matchingItems.length > 0
                                    ? matchingItems
                                    : [null];

                            const monthName = isPersian
                                ? persianMonths[monthNumber - 1] ?? prefix
                                : prefix.slice(5, 7);

                            const monthYear = Number(
                                prefix.slice(0, 4),
                            ).toLocaleString(locale, {
                                useGrouping: false,
                            });

                            return rows.map((snapshot, index) => (

                                <tr
                                    key={`${prefix}-${index}`}
                                    className="border-b last:border-b-0 hover:bg-muted/30"
                                >

                                    <td
                                        title={snapshot?.periodEndDate}
                                        className="whitespace-nowrap border-e p-3 text-center font-medium"
                                    >
                                        {monthName} {monthYear}
                                    </td>

                                    {renderAmount(
                                        snapshot?.currentValue,
                                    )}

                                    {renderAmount(
                                        snapshot?.previousYearValue,
                                        true,
                                    )}

                                    {isPortfolio ? (
                                        <td
                                            dir="ltr"
                                            className="whitespace-nowrap p-3 text-center"
                                        >
                                            {snapshot?.sourceValuationAsOfDate ?? "—"}
                                        </td>
                                    ) : (
                                        <>
                                            {renderAmount(
                                                snapshot?.rollingThreeMonthAmount,
                                            )}

                                            {renderAmount(
                                                snapshot?.previousYearRollingThreeMonthAmount,
                                                true,
                                            )}

                                            {renderAmount(
                                                snapshot?.rollingSixMonthAmount,
                                            )}

                                            {renderAmount(
                                                snapshot?.previousYearRollingSixMonthAmount,
                                                true,
                                            )}

                                            {renderAmount(
                                                snapshot?.yearToDateAmount,
                                            )}

                                            {renderAmount(
                                                snapshot?.previousYearToDateAmount,
                                            )}
                                        </>
                                    )}

                                </tr>
                            ));
                        })}

                    </tbody>

                </table>

            </div>

        </div>
    );
}

function SubHeaders({
    current,
    previous,
}: {
    current: string;
    previous: string;
}) {
    return (
        <>
            <th className="p-3 text-center">
                {current}
            </th>

            <th className="border-e p-3 text-center">
                {previous}
            </th>
        </>
    );
}