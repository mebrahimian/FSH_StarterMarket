import { useTranslation } from "react-i18next";

import type {
    PerformanceAggregate as AggregateData,
    PerformanceAggregateMetric,
    PerformanceMode,
} from "@/api/market-intelligence";

type PerformanceAggregateProps = {
    mode: PerformanceMode;
    aggregate: AggregateData;
    scopeName: string;
};

export function PerformanceAggregate({
    mode,
    aggregate,
    scopeName,
}: PerformanceAggregateProps) {
    const { i18n } = useTranslation();

    const isPersian = (
        i18n.resolvedLanguage ?? i18n.language
    ).toLowerCase().startsWith("fa");

    const tr = (fa: string, en: string) =>
        isPersian ? fa : en;

    const locale = isPersian ? "fa-IR" : "en-US";
    const isPortfolio = mode === "portfolio";

    function formatNumber(value: number | null) {
        if (value == null || !Number.isFinite(value)) {
            return "—";
        }

        return new Intl.NumberFormat(locale, {
            maximumFractionDigits: 0,
        }).format(value);
    }

    function renderGrowth(value: number | null) {
        if (value == null || !Number.isFinite(value)) {
            return (
                <span className="text-muted-foreground">
                    —
                </span>
            );
        }

        const color = value > 0
            ? "text-emerald-600 dark:text-emerald-400"
            : value < 0
                ? "text-rose-600 dark:text-rose-400"
                : "text-muted-foreground";

        return (
            <span
                dir="ltr"
                className={`tabular-nums ${color}`}
            >
                {value > 0 ? "+" : ""}
                {formatNumber(value)}%
            </span>
        );
    }

    function renderMetric(
        title: string,
        metric: PerformanceAggregateMetric | null,
    ) {
        return (
            <div className="min-w-0 rounded-lg border bg-card p-4 text-center">

                <p className="text-sm text-muted-foreground">
                    {title}
                </p>

                <div className="my-3 text-2xl font-bold">
                    {renderGrowth(
                        metric?.growthPercent ?? null,
                    )}
                </div>

                <p className="text-xs text-muted-foreground">
                    {formatNumber(
                        metric?.companyCount ?? 0,
                    )}
                    {" "}
                    {tr(
                        "شرکت قابل مقایسه",
                        "comparable companies",
                    )}
                </p>

            </div>
        );
    }

    return (
        <section className="min-w-0 space-y-4">

            <div className="space-y-1 text-center">

                <h2 className="text-lg font-bold">
                    {scopeName}
                </h2>

                <p className="text-sm text-muted-foreground">
                    <span dir="ltr">
                        {aggregate.periodMonth}
                    </span>
                    {" — "}
                    {tr(
                        "عملکرد تجمیعی",
                        "Aggregate performance",
                    )}
                </p>

            </div>

            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 xl:grid-cols-4">

                <div className="min-w-0 rounded-lg border bg-card p-4 text-center">

                    <p className="text-sm text-muted-foreground">
                        {isPortfolio
                            ? tr(
                                "مجموع ارزش پرتفوی",
                                "Total portfolio value",
                            )
                            : tr(
                                "مجموع فروش ماهانه",
                                "Total monthly sales",
                            )}
                    </p>

                    <div
                        dir="ltr"
                        className="my-3 break-all text-2xl font-bold tabular-nums"
                    >
                        {formatNumber(
                            aggregate.currentValue,
                        )}
                    </div>

                    {isPortfolio && (
                        <p className="text-xs text-muted-foreground">
                            {tr(
                                "میلیون ریال",
                                "Million IRR",
                            )}
                        </p>
                    )}

                    <p className="mt-1 text-xs text-muted-foreground">
                        {formatNumber(
                            aggregate.valueCompanyCount,
                        )}
                        {" / "}
                        {formatNumber(
                            aggregate.resultCompanyCount,
                        )}
                        {" "}
                        {tr("شرکت", "companies")}
                    </p>

                </div>

                {renderMetric(
                    tr(
                        "رشد نسبت به ماه مشابه سال قبل",
                        "Monthly YoY growth",
                    ),
                    aggregate.monthlyYoY,
                )}

                {renderMetric(
                    isPortfolio
                        ? tr(
                            "تغییر ارزش سه‌ماهه",
                            "3-month value change",
                        )
                        : tr(
                            "رشد فروش سه‌ماهه",
                            "3-month sales growth",
                        ),
                    aggregate.threeMonth,
                )}

                {renderMetric(
                    isPortfolio
                        ? tr(
                            "تغییر ارزش شش‌ماهه",
                            "6-month value change",
                        )
                        : tr(
                            "رشد فروش شش‌ماهه",
                            "6-month sales growth",
                        ),
                    aggregate.sixMonth,
                )}

            </div>

        </section>
    );
}