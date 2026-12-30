import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";

import {
    Dialog,
    DialogContent,
    DialogHeader,
    DialogTitle,
    DialogDescription,
} from "@/components/ui/dialog";

import {
    getPerformanceHistory,
    type PerformanceMode,
    type PerformanceHistoryResponse,
} from "@/api/market-intelligence";
import { PerformanceRawData } from "./performance-raw-data";
type PerformanceHistoryProps = {
    mode: PerformanceMode;
    companyId: number;
    symbol: string | null;
    onClose: () => void;
    view?: "performance" | "raw";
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

export function PerformanceHistory({
    mode,
    companyId,
    symbol,
    onClose,
    view = "performance",
}: PerformanceHistoryProps) {
    const { i18n } = useTranslation();

    const isPersian = (
        i18n.resolvedLanguage ?? i18n.language
    ).toLowerCase().startsWith("fa");

    const tr = (fa: string, en: string) =>
        isPersian ? fa : en;

    const locale = isPersian ? "fa-IR" : "en-US";
    const isPortfolio = mode === "portfolio" || mode === "fund";

    const [data, setData] =
        useState<PerformanceHistoryResponse | null>(null);

    const [error, setError] =
        useState<string | null>(null);

    const [selectedYear, setSelectedYear] =
        useState("");

    useEffect(() => {
        let cancelled = false;

        getPerformanceHistory(mode, companyId)
            .then((response) => {
                if (!cancelled) {
                    setData(response);
                }
            })
            .catch((err: unknown) => {
                if (!cancelled) {
                    setError(
                        err instanceof Error
                            ? err.message
                            : "Request failed",
                    );
                }
            });

        return () => {
            cancelled = true;
        };
    }, [mode, companyId]);

    function getFiscalYearEnd(
        value: string | null | undefined,
    ): string | null {
        if (!value) {
            return null;
        }

        const date = value.trim();

        return /^[0-9]{4}\/(0[1-9]|1[0-2])\/(0[1-9]|[12][0-9]|3[01])$/.test(date)
            ? date
            : null;
    }

    const allItems = data?.items ?? [];

    const years = Array.from(
        new Set(
            allItems
                .map(item =>
                    getFiscalYearEnd(item.fiscalYearEndDate),
                )
                .filter(
                    (value): value is string => value !== null,
                ),
        ),
    ).sort().reverse();

    const hasUnknownFiscalYear = allItems.some(
        item => !getFiscalYearEnd(item.fiscalYearEndDate),
    );

    const yearOptions = hasUnknownFiscalYear
        ? [...years, "unknown"]
        : years;

    const year = yearOptions.includes(selectedYear)
        ? selectedYear
        : yearOptions[0] ?? "";

    const items = allItems
        .filter(item => {
            const fiscalEnd =
                getFiscalYearEnd(item.fiscalYearEndDate);

            return year === "unknown"
                ? fiscalEnd === null
                : fiscalEnd === year;
        })
        .sort((a, b) =>
            a.periodEndDate.localeCompare(b.periodEndDate),
        );

    const monthPrefixes = new Set(
        items.map(item =>
            item.periodEndDate.slice(0, 7),
        ),
    );

    if (year && year !== "unknown") {
        const endYear = Number(year.slice(0, 4));
        const endMonth = Number(year.slice(5, 7));
        const endIndex = endYear * 12 + endMonth - 1;

        for (let offset = 11; offset >= 0; offset--) {
            const monthIndex = endIndex - offset;
            const y = Math.floor(monthIndex / 12);
            const m = monthIndex % 12 + 1;

            monthPrefixes.add(
                `${y}/${String(m).padStart(2, "0")}`,
            );
        }
    }

    const displayMonths = Array.from(monthPrefixes)
        .sort()
        .map(prefix => ({
            prefix,
            monthNumber: Number(prefix.slice(5, 7)),
        }));

    function formatFiscalYear(value: string) {
        if (value === "unknown") {
            return tr(
                "سال مالی نامشخص",
                "Unknown fiscal year",
            );
        }

        const fiscalYear = value.slice(0, 4);

        const label = years.filter(
            date => date.startsWith(fiscalYear),
        ).length > 1
            ? value
            : fiscalYear;

        return isPersian
            ? label.replace(
                /[0-9]/g,
                digit => "۰۱۲۳۴۵۶۷۸۹"[Number(digit)],
            )
            : label;
    }

    function formatNumber(
        value: number | null | undefined,
    ) {
        if (value == null || !Number.isFinite(value)) {
            return "—";
        }

        return new Intl.NumberFormat(locale, {
            maximumFractionDigits: isPortfolio ? 0 : 2,
        }).format(value);
    }

    function renderPercent(
        value: number | null | undefined,
    ) {
        if (value == null || !Number.isFinite(value)) {
            return "—";
        }

        const color = value > 0
            ? "text-emerald-600 dark:text-emerald-400"
            : value < 0
                ? "text-rose-600 dark:text-rose-400"
                : "text-muted-foreground";

        return (
            <span
                dir="ltr"
                className={`font-medium tabular-nums ${color}`}
            >
                {value > 0 ? "+" : ""}
                {Math.round(value)}%
            </span>
        );
    }

    return (
        <Dialog
            open={true}
            onOpenChange={(open) => {
                if (!open) {
                    onClose();
                }
            }}
        >
            <DialogContent
                className="max-h-[90vh] overflow-y-auto sm:max-w-5xl"
                dir={isPersian ? "rtl" : "ltr"}
            >
                <DialogHeader className="w-full items-center !text-center sm:!text-center">
                    <DialogTitle className="w-full !text-center">
                        {isPortfolio
                            ? tr(
                                "تاریخچه ارزش پرتفوی",
                                "Portfolio value history",
                            )
                            : tr(
                                "تاریخچه فروش",
                                "Sales history",
                            )}
                        {" — "}
                        {data?.symbol ?? symbol}
                    </DialogTitle>

                    <DialogDescription className="w-full !text-center">
                        {data?.companyName ?? ""}
                    </DialogDescription>
                </DialogHeader>

                {!data && !error && (
                    <div className="py-12 text-center text-muted-foreground">
                        {tr(
                            "در حال دریافت اطلاعات...",
                            "Loading history...",
                        )}
                    </div>
                )}

                {error && (
                    <div
                        role="alert"
                        className="rounded-md border p-4 text-rose-600"
                    >
                        {error}
                    </div>
                )}

                {data?.isLocked && (
                    <div className="py-8 text-center text-muted-foreground">
                        {tr(
                            "نیازمند دسترسی اشتراک",
                            "Subscription required",
                        )}
                    </div>
                )}

                {data && !data.isLocked && (
                    <div className="min-w-0 space-y-4">

    <div className="flex flex-col items-center gap-2 text-center">

        <div
            dir="ltr"
            className="flex items-center justify-center gap-2"
        >
            <button
                type="button"
                disabled={
                    years.indexOf(year) < 0 ||
                    years.indexOf(year) >= years.length - 1
                }
                onClick={() =>
                    setSelectedYear(
                        years[years.indexOf(year) + 1],
                    )
                }
                className="h-10 w-10 rounded-md border hover:bg-muted disabled:opacity-30"
                title={tr("سال قبل", "Previous year")}
                aria-label={tr("سال قبل", "Previous year")}
            >
                ←
            </button>

            <select
                dir={isPersian ? "rtl" : "ltr"}
                value={year}
                disabled={yearOptions.length === 0}
                onChange={(event) =>
                    setSelectedYear(event.target.value)
                }
                aria-label={tr("سال مالی", "Fiscal year")}
                className="h-10 min-w-36 rounded-md border bg-background px-4 text-center text-sm font-medium"
            >
                {yearOptions.map((item) => (
                    <option key={item} value={item}>
                        {item === "unknown"
                            ? formatFiscalYear(item)
                            : `${tr("سال مالی", "Fiscal year")} ${formatFiscalYear(item)}`}
                    </option>
                ))}
            </select>

            <button
                type="button"
                disabled={years.indexOf(year) <= 0}
                onClick={() =>
                    setSelectedYear(
                        years[years.indexOf(year) - 1],
                    )
                }
                className="h-10 w-10 rounded-md border hover:bg-muted disabled:opacity-30"
                title={tr("سال بعد", "Next year")}
                aria-label={tr("سال بعد", "Next year")}
            >
                →
            </button>
        </div>

        {year !== "unknown" &&
            displayMonths.length > 0 && (
                <p className="text-xs text-muted-foreground">
                    {tr("از", "From")}
                    {" "}
                    {displayMonths[0].prefix}
                    {" "}
                    {tr("تا", "to")}
                    {" "}
                    {displayMonths[displayMonths.length - 1].prefix}
                </p>
            )}
    </div>
    {view === "raw" ? (
    <PerformanceRawData
        mode={mode}
        items={items}
        months={displayMonths}
    />
) : (
    <div className="min-w-0 overflow-x-auto rounded-lg border">

        <table className="w-full min-w-[760px] text-sm">

            <thead className="bg-muted/50">

                <tr className="border-b">

                    <th
                        rowSpan={2}
                        scope="col"
                        className="border-e p-3 text-center"
                    >
                        {tr("ماه", "Month")}
                    </th>

                    <th
                        colSpan={3}
                        scope="colgroup"
                        className="border-e p-3 text-center font-semibold"
                    >
                        {isPortfolio
                            ? tr(
                                "ارزش پرتفوی",
                                "Portfolio value",
                            )
                            : tr(
                                "فروش ماهانه (PTD)",
                                "Monthly sales (PTD)",
                            )}
                    </th>

                    <th
                        colSpan={isPortfolio ? 1 : 3}
                        scope="colgroup"
                        className="p-3 text-center font-semibold"
                    >
                        {isPortfolio
                            ? tr(
                                "عملکرد سال مالی (YTD)",
                                "Fiscal performance (YTD)",
                            )
                            : tr(
                                "فروش تجمعی (YTD)",
                                "Cumulative sales (YTD)",
                            )}
                    </th>

                </tr>

                <tr className="border-b text-xs">

                    <th className="p-3 text-center">
                        {tr("جاری", "Current")}
                    </th>

                    <th className="p-3 text-center">
                        {tr("سال قبل", "Prior year")}
                    </th>

                    <th className="border-e p-3 text-center">
                        {tr("رشد (%)", "Growth (%)")}
                    </th>

                    {!isPortfolio && (
                        <>
                            <th className="p-3 text-center">
                                {tr("جاری", "Current")}
                            </th>

                            <th className="p-3 text-center">
                                {tr("سال قبل", "Prior year")}
                            </th>
                        </>
                    )}

                    <th className="p-3 text-center">
                        {tr("رشد (%)", "Growth (%)")}
                    </th>

                </tr>

            </thead>

            <tbody>

                {displayMonths.map(({ prefix, monthNumber }) => {

                    const monthItems = items.filter(
                        item =>
                            item.periodEndDate.startsWith(
                                `${prefix}/`,
                            ),
                    );

                    const monthLabel = isPersian
                        ? persianMonths[monthNumber - 1] ?? prefix
                        : prefix.slice(5, 7);

                    const monthYear = Number(
                        prefix.slice(0, 4),
                    ).toLocaleString(locale, {
                        useGrouping: false,
                    });

                    if (monthItems.length === 0) {
                        return (
                            <tr
                                key={prefix}
                                className="border-b last:border-b-0 text-muted-foreground"
                            >
                                <td className="whitespace-nowrap border-e p-3 text-center">
                                    {monthLabel} {monthYear}
                                </td>

                                {Array.from({
                                    length: isPortfolio ? 4 : 6,
                                }).map((_, index) => (
                                    <td
                                        key={index}
                                        className={`p-3 text-center ${
                                            index === 2 ? "border-e" : ""
                                        }`}
                                    >
                                        —
                                    </td>
                                ))}
                            </tr>
                        );
                    }

                    return monthItems.map(
                        (snapshot, rowIndex) => (

                            <tr
                                key={`${snapshot.periodEndDate}-${rowIndex}`}
                                className="border-b last:border-b-0 hover:bg-muted/30"
                            >

                                <td
                                    title={snapshot.periodEndDate}
                                    className="whitespace-nowrap border-e p-3 text-center font-medium"
                                >
                                    {monthLabel} {monthYear}
                                </td>

                                <td
                                    dir="ltr"
                                    className="whitespace-nowrap p-3 text-center tabular-nums"
                                >
                                    {formatNumber(snapshot.currentValue)}
                                </td>

                                <td
                                    dir="ltr"
                                    className="whitespace-nowrap p-3 text-center tabular-nums"
                                >
                                    {formatNumber(snapshot.previousYearValue)}
                                </td>

                                <td className="whitespace-nowrap border-e p-3 text-center">
                                    {renderPercent(
                                        snapshot.monthlyYoYGrowthPercent,
                                    )}
                                </td>

                                {!isPortfolio && (
                                    <>
                                        <td
                                            dir="ltr"
                                            className="whitespace-nowrap p-3 text-center tabular-nums"
                                        >
                                            {formatNumber(snapshot.yearToDateAmount)}
                                        </td>

                                        <td
                                            dir="ltr"
                                            className="whitespace-nowrap p-3 text-center tabular-nums"
                                        >
                                            {formatNumber(snapshot.previousYearToDateAmount)}
                                        </td>
                                    </>
                                )}

                                <td className="whitespace-nowrap p-3 text-center font-semibold">
                                    {renderPercent(
                                        snapshot.yearToDateGrowthPercent,
                                    )}
                                </td>

                            </tr>

                        ),
                    );
                })}

            </tbody>

        </table>

    </div>
    )}
<p className="text-xs text-muted-foreground">
                            {tr(
                                "علامت — نشان‌دهنده اطلاعات ناموجود یا خارج از محدوده دسترسی است.",
                                "A dash indicates unavailable or inaccessible data.",
                            )}
                        </p>
                    </div>
                )}
            </DialogContent>
        </Dialog>
    );
}
