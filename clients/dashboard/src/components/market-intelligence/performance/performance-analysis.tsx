import { useTranslation } from "react-i18next";
import { PerformanceChart } from "./performance-chart";
import type {
    PerformanceMode,
    PerformanceSnapshot,
} from "@/api/market-intelligence";

import {
    Dialog,
    DialogContent,
    DialogHeader,
    DialogTitle,
    DialogDescription,
} from "@/components/ui/dialog";

type PerformanceAnalysisProps = {
    mode: PerformanceMode;
    symbol: string | null;
    snapshot: PerformanceSnapshot;
    onClose: () => void;
};

const historyPeriods = [3, 6, 12, 24, 60];

export function PerformanceAnalysis({
    mode,
    symbol,
    snapshot,
    onClose,
}: PerformanceAnalysisProps) {
    const { i18n } = useTranslation();

    const isPersian = (
        i18n.resolvedLanguage ?? i18n.language
    ).toLowerCase().startsWith("fa");

    const tr = (fa: string, en: string) =>
        isPersian ? fa : en;

    const locale = isPersian ? "fa-IR" : "en-US";
    const isPortfolio = mode === "portfolio" || mode === "fund";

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
                className={`font-semibold tabular-nums ${color}`}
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
                dir={isPersian ? "rtl" : "ltr"}
                className="max-h-[90vh] overflow-y-auto sm:max-w-5xl"
            >
                <DialogHeader className="w-full items-center !text-center">
                    <DialogTitle className="w-full !text-center">
                        {isPortfolio
                            ? tr(
                                "تحلیل تاریخی پرتفوی",
                                "Portfolio historical analysis",
                            )
                            : tr(
                                "تحلیل تاریخی فروش",
                                "Sales historical analysis",
                            )}

                        {" — "}

                        {symbol ?? "—"}
                    </DialogTitle>

                    <DialogDescription className="w-full !text-center">
                        {tr("دوره مورد بررسی", "Analysis period")}

                        {" — "}

                        {snapshot.periodEndDate}
                    </DialogDescription>
                </DialogHeader>

                
                <PerformanceChart                
                    key={`${mode}-${snapshot.companyId}-${snapshot.periodEndDate}`}                    
                    mode={mode}                    
                    companyId={snapshot.companyId}                    
                    periodEndDate={snapshot.periodEndDate}/>
                <div className="min-w-0 overflow-x-auto rounded-lg border">

                    <table className="w-full min-w-[800px] text-sm">

                        <thead className="bg-muted/50">

                            <tr className="border-b">

                                <th className="p-3 text-center">
                                    {tr("بازه", "Period")}
                                </th>

                                <th className="p-3 text-center">
                                    {isPortfolio
                                        ? tr(
                                            "تغییر تاریخی (%)",
                                            "Historical change (%)",
                                        )
                                        : tr(
                                            "مبلغ میانگین",
                                            "Average value",
                                        )}
                                </th>

                                <th className="p-3 text-center">
                                    {tr(
                                        "نسبت به میانگین (%)",
                                        "Vs. average (%)",
                                    )}
                                </th>

                                <th className="p-3 text-center">
                                    {tr(
                                        "سقف تاریخی",
                                        "Historical high",
                                    )}
                                </th>

                                <th className="p-3 text-center">
                                    {tr(
                                        "تاریخ سقف",
                                        "High period",
                                    )}
                                </th>

                                <th className="p-3 text-center">
                                    {tr(
                                        "نسبت به سقف (%)",
                                        "Vs. high (%)",
                                    )}
                                </th>

                            </tr>

                        </thead>

                        <tbody>

                            {historyPeriods.map(months => {

                                const window =
                                    snapshot.historyWindows?.find(
                                        item => item.months === months,
                                    );

                                return (
                                    <tr
                                        key={months}
                                        className="border-b last:border-b-0 hover:bg-muted/30"
                                    >
                                        <td className="whitespace-nowrap p-4 text-center font-semibold">
                                            {formatNumber(months)}

                                            {" "}

                                            {tr("ماهه", "months")}
                                        </td>

                                        <td className="whitespace-nowrap p-4 text-center">
                                            {isPortfolio
                                                ? renderPercent(
                                                    window?.historicalChangePercent,
                                                )
                                                : formatNumber(
                                                    window?.averageValue,
                                                )}
                                        </td>

                                        <td className="whitespace-nowrap p-4 text-center">
                                            {renderPercent(
                                                window?.currentVsAveragePercent,
                                            )}
                                        </td>

                                        <td className="whitespace-nowrap p-4 text-center tabular-nums">
                                            {formatNumber(
                                                window?.highValue,
                                            )}
                                        </td>

                                        <td
                                            dir="ltr"
                                            className="whitespace-nowrap p-4 text-center"
                                        >
                                            {window?.highPeriod ?? "—"}
                                        </td>

                                        <td className="whitespace-nowrap p-4 text-center">
                                            {renderPercent(
                                                window?.currentVsHighPercent,
                                            )}
                                        </td>

                                    </tr>
                                );
                            })}

                        </tbody>

                    </table>

                </div>

                {isPortfolio && (
                    <p className="text-xs text-muted-foreground">
                        {tr(
                            "مبالغ به میلیون ریال هستند.",
                            "Amounts are in million IRR.",
                        )}
                    </p>
                )}

                <p className="text-xs text-muted-foreground">
                    {tr(
                        "علامت — نشان‌دهنده اطلاعات ناموجود یا غیرقابل محاسبه است.",
                        "A dash indicates unavailable or non-calculable data.",
                    )}
                </p>

            </DialogContent>
        </Dialog>
    );
}