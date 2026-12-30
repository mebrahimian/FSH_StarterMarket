import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";

import {
    getPerformanceHistory,
    type PerformanceMode,
    type PerformanceHistoryResponse,
} from "@/api/market-intelligence";

type PerformanceChartProps = {
    mode: PerformanceMode;
    companyId: number;
    periodEndDate: string;
};

const ranges = [3, 6, 12, 24, 60];

export function PerformanceChart({
    mode,
    companyId,
    periodEndDate,
}: PerformanceChartProps) {
    const { i18n } = useTranslation();

    const isPersian = (
        i18n.resolvedLanguage ?? i18n.language
    ).toLowerCase().startsWith("fa");

    const tr = (fa: string, en: string) =>
        isPersian ? fa : en;

    const locale = isPersian ? "fa-IR" : "en-US";
    const isPortfolio = mode === "portfolio" || mode === "fund";

    const [range, setRange] = useState(12);

    const [hoveredIndex, setHoveredIndex] =
        useState<number | null>(null);

    const [data, setData] =
        useState<PerformanceHistoryResponse | null>(null);

    const [error, setError] =
        useState<string | null>(null);

    useEffect(() => {
        let cancelled = false;

        getPerformanceHistory(mode, companyId)
            .then(response => {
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

    // =============================================
    // Historical data
    // =============================================

    const endYear = Number(periodEndDate.slice(0, 4));
    const endMonth = Number(periodEndDate.slice(5, 7));

    const endIndex = endYear * 12 + endMonth - 1;

    const valuesByMonth = new Map<string, number | null>();

    const accessibleItems = [...(data?.items ?? [])]
        .filter(item => item.periodEndDate <= periodEndDate)
        .sort((a, b) =>
            a.periodEndDate.localeCompare(b.periodEndDate),
        );

    for (const item of accessibleItems) {
        valuesByMonth.set(
            item.periodEndDate.slice(0, 7),
            item.currentValue,
        );
    }

    const points = Array.from({ length: range }, (_, i) => {
        const index = endIndex - range + 1 + i;

        const year = Math.floor(index / 12);
        const month = index % 12 + 1;

        const period =
            `${year}/${String(month).padStart(2, "0")}`;

        return {
            period,
            value: valuesByMonth.get(period) ?? null,
        };
    });

    const validValues = points
        .map(point => point.value)
        .filter(
            (value): value is number =>
                value !== null && Number.isFinite(value),
        );

    const max = Math.max(0, ...validValues);
    const min = Math.min(0, ...validValues);
    const span = max - min || 1;

    const width = 900;
    const height = 260;

    const left = 95;
    const right = 20;
    const top = 20;
    const bottom = 35;

    const chartWidth = width - left - right;
    const chartHeight = height - top - bottom;

    const getX = (index: number) =>
        left + index / Math.max(1, points.length - 1)
        * chartWidth;

    const getY = (value: number) =>
        top + (max - value) / span * chartHeight;

    let path = "";
    let hasPreviousPoint = false;

    points.forEach((point, index) => {
        if (
            point.value == null ||
            !Number.isFinite(point.value)
        ) {
            hasPreviousPoint = false;
            return;
        }

        path +=
            `${hasPreviousPoint ? "L" : "M"} ` +
            `${getX(index)} ${getY(point.value)} `;

        hasPreviousPoint = true;
    });

    const formatter = new Intl.NumberFormat(locale, {
        maximumFractionDigits: isPortfolio ? 0 : 2,
    });

    const axisFormatter = new Intl.NumberFormat(locale, {
        notation: "compact",
        maximumFractionDigits: 1,
    });

    // =============================================
    // Market data
    // =============================================

    function formatMarketValue(
        value: number | null | undefined,
        decimals = 0,
    ) {
        if (value == null || !Number.isFinite(value)) {
            return "—";
        }

        return new Intl.NumberFormat(locale, {
            maximumFractionDigits: decimals,
        }).format(value);
    }

    function formatMarketDate(
        value: string | null | undefined,
    ) {
        if (!value) {
            return "—";
        }

        const date = new Date(
            `${value.slice(0, 10)}T00:00:00Z`,
        );

        if (!Number.isFinite(date.getTime())) {
            return "—";
        }

        return new Intl.DateTimeFormat(
            isPersian
                ? "fa-IR-u-ca-persian"
                : "en-US",
            {
                year: "numeric",
                month: "2-digit",
                day: "2-digit",
                timeZone: "UTC",
            },
        ).format(date);
    }

    const marketData = data?.marketData;
    const marketCards: {
        title: string;
        value: string;
        date: string | null | undefined;
        time?: string | null | undefined;
        valueClassName?: string;
    }[] = [
        {
            title: tr(
                "قیمت پایانی (ریال)",
                "Closing price (IRR)",
            ),
            value: formatMarketValue(
                marketData?.closingPrice,
            ),
            date: marketData?.priceDate,
        },
        ...(mode === "fund" ? [
            {
                title: tr(
                    "NAV ابطال (ریال)",
                    "Redemption NAV (IRR)",
                ),
                value: formatMarketValue(
                    marketData?.navRedemption,
                ),
                date: marketData?.navDate,
                time: marketData?.navTime,
            },
            {
                title: tr(
                    "NAV صدور (ریال)",
                    "Subscription NAV (IRR)",
                ),
                value: formatMarketValue(
                    marketData?.navSubscription,
                ),
                date: marketData?.navDate,
                time: marketData?.navTime,
            },
            {
                title: marketData?.priceDate &&
                    marketData?.navDate &&
                    marketData.priceDate !== marketData.navDate
                    ? tr(
                        "حباب قیمت (اختلاف تاریخ)",
                        "Price premium (different dates)",
                    )
                    : tr(
                        "حباب قیمت پایانی",
                        "Closing price premium",
                    ),
                valueClassName:
                    marketData?.navPremiumPercent == null
                        ? ""
                        : marketData.navPremiumPercent > 0
                            ? "text-red-600 dark:text-red-400"
                            : marketData.navPremiumPercent < 0
                                ? "text-green-600 dark:text-green-400"
                                : "",
                value: marketData?.navPremiumPercent != null
                    ? (
                        marketData.navPremiumPercent > 0
                            ? "+"
                            : ""
                    ) + formatMarketValue(
                        marketData.navPremiumPercent,
                        2,
                    ) + "%"
                    : "—",
                date: marketData?.priceDate === marketData?.navDate
                    ? marketData?.navDate
                    : null,
            },
        ] : [
        {
            title: tr(
                "سود هر سهم (EPS)",
                "EPS (IRR)",
            ),
            value: formatMarketValue(
                marketData?.eps,
            ),
            date: marketData?.valuationDate,
        },
        {
            title: tr("P/E سهم", "Stock P/E"),
            value: formatMarketValue(marketData?.pe, 2,),
            date: marketData?.valuationDate,
        },
        {
            title: tr("P/E گروه", "Sector P/E"),
            value: formatMarketValue(marketData?.sectorPe, 2,),
            date: marketData?.valuationDate,
        },
        ]),
    ];

    // =============================================
    // Tooltip
    // =============================================

    const hoveredPoint =
        hoveredIndex === null
            ? null
            : points[hoveredIndex];

    return (
        <section className="min-w-0 space-y-3 rounded-lg border p-3">

            {/* Latest market data */}

            {!data?.isLocked && (
                <div className="space-y-2">

                    <p className="text-center text-xs text-muted-foreground">
                        {tr(
                            "آخرین اطلاعات بازار",
                            "Latest market data",
                        )}
                    </p>

                    <div className="grid grid-cols-4 gap-2">

                        {marketCards.map(card => (
                            <div
                                key={card.title}
                                className="min-w-0 rounded-lg border bg-card p-2 text-center"
                            >
                                <p className="text-sm text-muted-foreground">
                                    {card.title}
                                </p>

                                <div
                                    dir="ltr"
                                    className={`my-2 text-2xl font-bold tabular-nums ${
                                        data?.hasLatestAccess
                                            ? card.valueClassName ?? ""
                                            : ""
                                    }`}
                                >
                                    {data?.hasLatestAccess
                                        ? card.value
                                        : "—"}
                                </div>

                                <p className="text-xs text-muted-foreground">
                                    {data?.hasLatestAccess
                                        ? (
                                            <>
                                                {formatMarketDate(card.date)}
                                                {card.date && card.time && (
                                                    <span
                                                        dir="ltr"
                                                        className="block"
                                                    >
                                                        {card.time.slice(0, 8)}
                                                    </span>
                                                )}
                                            </>
                                        )
                                        : "—"}
                                </p>
                            </div>
                        ))}

                    </div>

                    {!data?.hasLatestAccess && (
                        <p className="text-center text-xs text-muted-foreground">
                            {tr(
                                "اطلاعات روز نیازمند دسترسی اشتراک است.",
                                "Latest market data requires subscription access.",
                            )}
                        </p>
                    )}

                </div>
            )}

            {/* Chart title */}

            <h3 className="text-center font-semibold">
                {isPortfolio
                    ? tr(
                        "روند تاریخی ارزش پرتفوی",
                        "Portfolio value history",
                    )
                    : tr(
                        "روند تاریخی فروش",
                        "Sales history",
                    )}
            </h3>

            {/* Chart ranges */}

            <div className="flex flex-wrap justify-center gap-2">

                {ranges.map(months => (
                    <button
                        key={months}
                        type="button"
                        onClick={() => {
                            setHoveredIndex(null);
                            setRange(months);
                        }}
                        className={`rounded-md border px-3 py-1.5 text-sm ${
                            range === months
                                ? "bg-primary text-primary-foreground"
                                : "hover:bg-muted"
                        }`}
                    >
                        {formatter.format(months)}
                        {" "}
                        {tr("ماهه", "months")}
                    </button>
                ))}

            </div>

            {/* Chart content */}

            {error ? (
                <p className="py-8 text-center text-rose-600">
                    {error}
                </p>
            ) : !data ? (
                <p className="py-8 text-center text-muted-foreground">
                    {tr(
                        "در حال دریافت تاریخچه...",
                        "Loading history...",
                    )}
                </p>
            ) : data.isLocked ? (
                <p className="py-8 text-center text-muted-foreground">
                    {tr(
                        "نیازمند دسترسی اشتراک",
                        "Subscription required",
                    )}
                </p>
            ) : validValues.length === 0 ? (
                <p className="py-8 text-center text-muted-foreground">
                    {tr(
                        "اطلاعاتی برای نمایش وجود ندارد.",
                        "No historical data available.",
                    )}
                </p>
            ) : (
                <svg
                    viewBox={`0 0 ${width} ${height}`}
                    className="h-auto w-full"
                    style={{ direction: "ltr" }}
                    role="img"
                    aria-label={tr(
                        "نمودار عملکرد تاریخی",
                        "Historical performance chart",
                    )}
                    onPointerLeave={() =>
                        setHoveredIndex(null)
                    }
                >

                    {/* Horizontal grid */}

                    {Array.from({ length: 5 }, (_, i) => {
                        const value = min + span * i / 4;
                        const y = getY(value);

                        return (
                            <g key={i}>
                                <line
                                    x1={left}
                                    x2={width - right}
                                    y1={y}
                                    y2={y}
                                    stroke="currentColor"
                                    opacity="0.12"
                                    strokeDasharray="4 4"
                                />

                                <text
                                    x={left - 10}
                                    y={y + 4}
                                    textAnchor="end"
                                    fontSize="11"
                                    fill="currentColor"
                                    opacity="0.7"
                                >
                                    {axisFormatter.format(value)}
                                </text>
                            </g>
                        );
                    })}

                    {/* Historical trend */}

                    <path
                        d={path}
                        fill="none"
                        stroke="#0ea5e9"
                        strokeWidth="2.5"
                        strokeLinejoin="round"
                        strokeLinecap="round"
                    />

                    {/* Interactive data points */}

                    {points.map((point, index) => (
                        point.value != null &&
                        Number.isFinite(point.value) && (
                            <g
                                key={point.period}
                                onPointerEnter={() =>
                                    setHoveredIndex(index)
                                }
                                onPointerLeave={() =>
                                    setHoveredIndex(null)
                                }
                                className="cursor-crosshair"
                            >
                                <circle
                                    cx={getX(index)}
                                    cy={getY(point.value)}
                                    r="10"
                                    fill="transparent"
                                    pointerEvents="all"
                                />

                                <circle
                                    cx={getX(index)}
                                    cy={getY(point.value)}
                                    r={
                                        hoveredIndex === index
                                            ? 6
                                            : 3.5
                                    }
                                    fill="#0ea5e9"
                                    pointerEvents="none"
                                />
                            </g>
                        )
                    ))}

                    {/* Horizontal axis */}

                    {points.map((point, index) => {
                        const step = Math.ceil(
                            points.length / 6,
                        );

                        if (
                            index % step !== 0 &&
                            index !== points.length - 1
                        ) {
                            return null;
                        }

                        return (
                            <text
                                key={point.period}
                                x={getX(index)}
                                y={height - 10}
                                textAnchor="middle"
                                fontSize="11"
                                fill="currentColor"
                                opacity="0.7"
                            >
                                {point.period}
                            </text>
                        );
                    })}

                    {/* Tooltip */}

                    {hoveredIndex !== null &&
                        hoveredPoint?.value != null &&
                        Number.isFinite(hoveredPoint.value) && (
                            <g
                                pointerEvents="none"
                                transform={`translate(
                                    ${Math.max(
                                        left,
                                        Math.min(
                                            getX(hoveredIndex) - 110,
                                            width - right - 220,
                                        ),
                                    )}
                                    ${
                                        getY(hoveredPoint.value) - top > 65
                                            ? getY(hoveredPoint.value) - 65
                                            : getY(hoveredPoint.value) + 12
                                    }
                                )`}
                            >
                                <rect
                                    width="220"
                                    height="54"
                                    rx="8"
                                    className="fill-popover stroke-border"
                                    strokeWidth="1"
                                />

                                <text
                                    x="110"
                                    y="20"
                                    textAnchor="middle"
                                    fontSize="12"
                                    className="fill-muted-foreground"
                                >
                                    {hoveredPoint.period}
                                </text>

                                <text
                                    x="110"
                                    y="40"
                                    textAnchor="middle"
                                    fontSize="15"
                                    fontWeight="bold"
                                    className="fill-foreground"
                                >
                                    {formatter.format(
                                        hoveredPoint.value,
                                    )}
                                </text>
                            </g>
                        )}

                </svg>
            )}

            {isPortfolio && (
                <p className="text-center text-xs text-muted-foreground">
                    {tr(
                        "مبالغ به میلیون ریال",
                        "Amounts in million IRR",
                    )}
                </p>
            )}

        </section>
    );
}