import { useTranslation } from "react-i18next";
import { TrendingUp, TrendingDown } from "lucide-react";
import { useQuery } from "@tanstack/react-query";
import { PortfolioNetwork } from "@/components/market-intelligence/portfolio-network";

import {
    useRef,
    useState,
    type ReactNode,
    type PointerEvent as ReactPointerEvent,
    Fragment
} from "react";
import {
    PortfolioAuditStatus,
    PortfolioSourceType,
    getPortfolioOwnershipNetwork,
    PortfolioAssetType,
} from "@/api/market-intelligence";

import type {
    PortfolioPosition,
    PortfolioReport,
} from "@/api/market-intelligence";

type PortfolioReportDialogProps = {
    open: boolean;
    parentCompanyName: string;
    parentCompanySymbol?: string | null;
    report: PortfolioReport | null;
    onClose: () => void;
    onPrevious?: () => void;
    onNext?: () => void;
    onNavigate?: (disclosureId: string) => void;
    onSelectPortfolio?: (companyId: number) => void;
    isPortfolioSwitching?: boolean;
};

export function PortfolioReportDialog({
    open,
    report,
    onClose,
    parentCompanyName: initialParentCompanyName,
    parentCompanySymbol: initialParentCompanySymbol,
    onPrevious,
    onNext,
    onNavigate,
    onSelectPortfolio,
    isPortfolioSwitching = false,
}: PortfolioReportDialogProps) {
    const { t: tMarket, i18n } = useTranslation("marketIntelligence");

    const numberLocale =
        i18n.resolvedLanguage
            ?.toLowerCase()
            .startsWith("fa")
            ? "fa-IR"
            : "en-US";

    const [windowOffset, setWindowOffset] =
        useState({ x: 0, y: 0 });

    const windowDragRef = useRef<{
        startX: number;
        startY: number;
        offsetX: number;
        offsetY: number;
    } | null>(null);

    const handlePointerDown = (
        event: ReactPointerEvent<HTMLDivElement>,
    ) => {
        if (event.button !== 0) {
            return;
        }

        event.currentTarget.setPointerCapture(
            event.pointerId,
        );

        windowDragRef.current = {
            startX: event.clientX,
            startY: event.clientY,
            offsetX: windowOffset.x,
            offsetY: windowOffset.y,
        };
    };

    const handlePointerMove = (
        event: ReactPointerEvent<HTMLDivElement>,
    ) => {
        const drag = windowDragRef.current;

        if (!drag) {
            return;
        }

        setWindowOffset({
            x:
                drag.offsetX +
                event.clientX -
                drag.startX,
            y:
                drag.offsetY +
                event.clientY -
                drag.startY,
        });
    };

    const handlePointerUp = (
        event: ReactPointerEvent<HTMLDivElement>,
    ) => {
        if (
            event.currentTarget.hasPointerCapture(
                event.pointerId,
            )
        ) {
            event.currentTarget.releasePointerCapture(
                event.pointerId,
            );
        }

        windowDragRef.current = null;
    };

    const [graphDisclosureId, setGraphDisclosureId] =
        useState<string | null>(null);

    const isFa = numberLocale === "fa-IR";
    const networkMode = report?.sourceType === PortfolioSourceType.FundPortfolio
        ? "fund" : "portfolio";
    const networkCompanyId = report?.parentCompanyId ?? 0;
    const canShowGraph = Boolean(
        open && report && report.isLatestPortfolio &&
        networkCompanyId > 0 &&
        (report.sourceType === PortfolioSourceType.MonthlyActivity ||
            report.sourceType === PortfolioSourceType.FundPortfolio)
    );
    const showGraph = canShowGraph &&
        graphDisclosureId === report?.disclosureId;

    const networkQuery = useQuery({
        queryKey: [
            "market-intelligence", "portfolio-ownership-network",
            networkCompanyId, networkMode, report?.periodEndDate,
        ],
        queryFn: () => getPortfolioOwnershipNetwork(networkCompanyId, networkMode),
        enabled: showGraph,
        retry: false,
    });

    if (!open || !report) {
        return null;
    }
    const relatedPortfolios =
    report.relatedPortfolios ?? [];

    const selectedPortfolio =
    relatedPortfolios.find(
        (item) => item.companyId === report.parentCompanyId,
    );

    const parentCompanyName =
    selectedPortfolio?.companyName ?? initialParentCompanyName;

    const parentCompanySymbol =
    selectedPortfolio?.symbol ?? initialParentCompanySymbol;

    const monthlyTarget =
        report.navigationTargets.find(
            (target) =>
                target.sourceType ===
                PortfolioSourceType.MonthlyActivity,
        );

    const financialUnauditedTarget =
        report.navigationTargets.find(
            (target) =>
                target.sourceType ===
                PortfolioSourceType.FinancialStatement &&
                target.auditStatus ===
                PortfolioAuditStatus.Unaudited,
        );

    const financialAuditedTarget =
        report.navigationTargets.find(
            (target) =>
                target.sourceType ===
                PortfolioSourceType.FinancialStatement &&
                target.auditStatus ===
                PortfolioAuditStatus.Audited,
        );

    const isMonthly =
        report.sourceType ===
        PortfolioSourceType.MonthlyActivity;

    const isFinancial =
        report.sourceType ===
        PortfolioSourceType.FinancialStatement;

    const isUnaudited =
        report.auditStatus ===
        PortfolioAuditStatus.Unaudited;

    const isAudited =
        report.auditStatus ===
        PortfolioAuditStatus.Audited;

    const listedPositions = report.positions
    .filter((position) => position.isListed)
    .sort(
        (a, b) =>
            (getDisplayMarketValue(b) ?? 0) -
            (getDisplayMarketValue(a) ?? 0),
    );

    const unlistedPositions = report.positions
    .filter((position) => !position.isListed)
    .sort(
        (a, b) =>
            (getDisplayMarketValue(b) ?? 0) -
            (getDisplayMarketValue(a) ?? 0),
    );
    const unlistedGroups = [
    {
        title: "سهام غیربورسی",
        positions: unlistedPositions.filter(
            (p) => p.assetType === null,
        ),
    },
    {
        title: "واحدهای صندوق‌های سرمایه‌گذاری",
        positions: unlistedPositions.filter(
            (p) => p.assetType === PortfolioAssetType.FundUnit,
        ),
    },
    {
        title: "اوراق بدهی",
        positions: unlistedPositions.filter(
            (p) => p.assetType === PortfolioAssetType.Bond,
        ),
    },
    {
        title: "سپرده‌های بانکی",
        positions: unlistedPositions.filter(
            (p) => p.assetType === PortfolioAssetType.BankDeposit,
        ),
    },
    {
        title: "دارایی‌های کالایی",
        positions: unlistedPositions.filter(
            (p) => p.assetType === PortfolioAssetType.Commodity,
        ),
    },
    {
        title: "مشتقات",
        positions: unlistedPositions.filter(
            (p) => p.assetType === PortfolioAssetType.Derivative,
        ),
    },
    {
        title: "سایر دارایی‌ها",
        positions: unlistedPositions.filter(
            (p) =>
                p.assetType === PortfolioAssetType.Unknown ||
                p.assetType === PortfolioAssetType.Other,
        ),
    },
].filter((group) => group.positions.length > 0);
    const totalPositions = listedPositions.length + unlistedPositions.length;

    const getReportedPositionValue = (
    position: PortfolioPosition,
): number | null => {
    if (report.sourceType === PortfolioSourceType.FundPortfolio) {
        return position.endingNetSaleValue ??
            position.endingMarketValue ??
            position.endingCost;
    }

    return position.isListed
        ? position.endingMarketValue
        : position.endingCost;
};

const listedDisplayMarketValue = listedPositions.reduce(
    (total, position) =>
        total + (getReportedPositionValue(position) ?? 0),
    0,
);

const unlistedDisplayMarketValue = unlistedPositions.reduce(
    (total, position) =>
        total + (getReportedPositionValue(position) ?? 0),
    0,
);

const totalReportedPortfolioValue = listedDisplayMarketValue + unlistedDisplayMarketValue;
const financialTarget =
        isFinancial
            ? (
                isAudited
                    ? financialAuditedTarget
                    : financialUnauditedTarget
            )
            : (
                financialUnauditedTarget ??
                financialAuditedTarget
            );

    const portfolioSelector =
    relatedPortfolios.length > 1 && onSelectPortfolio ? (
        <select
            aria-label={isFa ? "انتخاب صندوق" : "Select fund"}
            value={report.parentCompanyId}
            disabled={isPortfolioSwitching}
            onChange={(event) => {
                const companyId = Number(event.target.value);

                if (companyId !== report.parentCompanyId) {
                    onSelectPortfolio(companyId);
                }
            }}
            className="self-stretch w-[160px] cursor-pointer rounded-xl border-0 bg-emerald-500 px-3 text-sm font-bold text-white outline-none hover:bg-emerald-600 dark:bg-emerald-500 dark:hover:bg-emerald-400 disabled:opacity-50"
        >
            {relatedPortfolios.map((item) => (
                <option
                    key={item.companyId}
                    value={item.companyId}
                >
                    {item.symbol}
                </option>
            ))}
        </select>
    ) : null;
    return (
        <div
            dir={i18n.dir()}
            className="fixed left-1/2 top-12 z-50 w-[min(1200px,calc(100vw-2rem))] overflow-hidden rounded-xl border border-[var(--color-border)] bg-[var(--color-card)] shadow-2xl"
            style={{
                transform:
                    `translate(calc(-50% + ${windowOffset.x}px), ${windowOffset.y}px)`,
            }}
        >
            <div
                onPointerDown={handlePointerDown}
                onPointerMove={handlePointerMove}
                onPointerUp={handlePointerUp}
                onPointerCancel={handlePointerUp}
                dir="ltr"
                className="relative grid min-h-[64px] grid-cols-2 items-center gap-2 touch-none select-none border-b border-[var(--color-border)] px-4 py-2 cursor-grab active:cursor-grabbing lg:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)]"
            >
                {/* Right side: Previous / Next + Monthly / Financial */}
                <div dir={i18n.dir()} className="col-start-2 row-start-1 flex flex-wrap items-center justify-end gap-2 justify-self-end lg:col-start-3">
                    <div className="flex items-center overflow-hidden rounded-lg border border-[var(--color-border)] bg-[var(--color-background)] shadow-xs">
                        <button
                            type="button"
                            onPointerDown={(event) =>
                                event.stopPropagation()
                            }
                            onClick={onPrevious}
                            disabled={
                                !report.previousDisclosureId ||
                                !onPrevious
                            }
                            className="grid size-8 place-items-center text-xl font-medium transition-colors hover:bg-[var(--color-muted)] disabled:cursor-not-allowed disabled:opacity-30"
                            title={tMarket(
                                "portfolioViewer.previousReport",
                            )}
                        >
                            ‹
                        </button>

                        <div className="h-5 w-px bg-[var(--color-border)]" />

                        <button
                            type="button"
                            onPointerDown={(event) =>
                                event.stopPropagation()
                            }
                            onClick={onNext}
                            disabled={
                                !report.nextDisclosureId ||
                                !onNext
                            }
                            className="grid size-8 place-items-center text-xl font-medium transition-colors hover:bg-[var(--color-muted)] disabled:cursor-not-allowed disabled:opacity-30"
                            title={tMarket(
                                "portfolioViewer.nextReport",
                            )}
                        >
                            ›
                        </button>
                    </div>

                    <div className="flex items-center gap-1 rounded-lg bg-[var(--color-muted)] p-1">
                        <button
                            type="button"
                            onPointerDown={(event) =>
                                event.stopPropagation()
                            }
                            disabled={!monthlyTarget || !onNavigate}
                            onClick={() => {
                                if (
                                    monthlyTarget &&
                                    !isMonthly
                                ) {
                                    onNavigate?.(
                                        monthlyTarget.disclosureId,
                                    );
                                }
                            }}
                            className={
                                `rounded-md px-3 py-1.5 text-sm font-medium transition-colors ` +
                                (
                                    isMonthly
                                        ? "bg-[var(--color-background)] shadow-sm"
                                        : "text-[var(--color-muted-foreground)] hover:text-[var(--color-foreground)]"
                                ) +
                                " disabled:cursor-not-allowed disabled:opacity-40"
                            }
                        >
                            {tMarket(
                                "portfolioViewer.tabs.monthlyActivity",
                            )}
                        </button>

                        <button
                            type="button"
                            onPointerDown={(event) =>
                                event.stopPropagation()
                            }
                            disabled={!financialTarget || !onNavigate}
                            onClick={() => {
                                if (
                                    financialTarget &&
                                    !isFinancial
                                ) {
                                    onNavigate?.(
                                        financialTarget.disclosureId,
                                    );
                                }
                            }}
                            className={
                                `rounded-md px-3 py-1.5 text-sm font-medium transition-colors ` +
                                (
                                    isFinancial
                                        ? "bg-[var(--color-background)] shadow-sm"
                                        : "text-[var(--color-muted-foreground)] hover:text-[var(--color-foreground)]"
                                ) +
                                " disabled:cursor-not-allowed disabled:opacity-40"
                            }
                        >
                            {tMarket(
                                "portfolioViewer.tabs.financialStatements",
                            )}
                        </button>
                    </div>
                </div>

                {/* Center: report title */}
                <div dir={i18n.dir()} className="col-span-2 row-start-2 min-w-0 text-center lg:col-span-1 lg:col-start-2 lg:row-start-1">
                    <div className="font-semibold">                    
                        {tMarket("portfolioViewer.title")}                        
                        {parentCompanySymbol && (                        
                          <span className="mx-1 font-bold text-sky-600 dark:text-sky-400">
                              ({parentCompanySymbol})
                          </span>
                        )}                        
                        {parentCompanyName                        
                           ? ` ${parentCompanyName}`                           
                           : ""}                           
                    </div>

                    <div className="mt-0.5 text-xs text-[var(--color-muted-foreground)]">
                        {tMarket("portfolioViewer.period")}{" "}
                        <span
                            dir="ltr"
                            className="tabular-nums"
                        >
                            {report.periodEndDate}
                        </span>

                        {" — "}

                        <span className="font-bold text-[var(--color-destructive)]">
                            {isMonthly
                                ? tMarket(
                                    "portfolioViewer.tabs.monthlyActivity",
                                )
                                : isFinancial
                                    ? tMarket(
                                        "portfolioViewer.tabs.financialStatements",
                                    )
                                    : null}
                        </span>

                        {" · "}

                        {tMarket("portfolioViewer.tracingNo")}{" "}
                        <span className="tabular-nums">
                            {report.tracingNo.toLocaleString()}
                        </span>
                    </div>
                </div>

                {/* Left side: View tabs + Audit status + Close */}
                <div dir={i18n.dir()} className="col-start-1 row-start-1 flex flex-wrap items-center gap-2 justify-self-start">
                    {isFinancial && (
                        <div className="flex items-center gap-1 rounded-lg bg-[var(--color-muted)] p-1">
                            <button
                                type="button"
                                onPointerDown={(event) =>
                                    event.stopPropagation()
                                }
                                disabled={
                                    !financialUnauditedTarget ||
                                    !onNavigate
                                }
                                onClick={() => {
                                    if (
                                        financialUnauditedTarget &&
                                        !isUnaudited
                                    ) {
                                        onNavigate?.(
                                            financialUnauditedTarget
                                                .disclosureId,
                                        );
                                    }
                                }}
                                className={
                                    `rounded-md px-3 py-1.5 text-xs font-medium transition-colors ` +
                                    (
                                        isUnaudited
                                            ? "bg-[var(--color-background)] shadow-sm"
                                            : "text-[var(--color-muted-foreground)] hover:text-[var(--color-foreground)]"
                                    ) +
                                    " disabled:cursor-not-allowed disabled:opacity-40"
                                }
                            >
                                {tMarket(
                                    "portfolioViewer.tabs.unaudited",
                                )}
                            </button>

                            <button
                                type="button"
                                onPointerDown={(event) =>
                                    event.stopPropagation()
                                }
                                disabled={
                                    !financialAuditedTarget ||
                                    !onNavigate
                                }
                                onClick={() => {
                                    if (
                                        financialAuditedTarget &&
                                        !isAudited
                                    ) {
                                        onNavigate?.(
                                            financialAuditedTarget
                                                .disclosureId,
                                        );
                                    }
                                }}
                                className={
                                    `rounded-md px-3 py-1.5 text-xs font-medium transition-colors ` +
                                    (
                                        isAudited
                                            ? "bg-[var(--color-background)] shadow-sm"
                                            : "text-[var(--color-muted-foreground)] hover:text-[var(--color-foreground)]"
                                    ) +
                                    " disabled:cursor-not-allowed disabled:opacity-40"
                                }
                            >
                                {tMarket(
                                    "portfolioViewer.tabs.audited",
                                )}
                            </button>
                        </div>
                    )}

                    <div                    
                         onPointerDown={(event) => event.stopPropagation()}                         
                         className="inline-flex shrink-0 items-center gap-1 rounded-xl 
                                    border border-sky-500/25 bg-[var(--color-background)] p-1 
                                    shadow-sm dark:border-sky-400/30">
                         <button
                             type="button"
                             aria-pressed={!showGraph}
                             onClick={() => setGraphDisclosureId(null)}
                             className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-lg border px-2.5 py-1.5 text-xs font-bold transition-all duration-200 hover:-translate-y-0.5 active:translate-y-0 ${
                                 !showGraph
                                     ? "border-sky-400 bg-gradient-to-br from-sky-500 to-blue-700 text-white shadow-[0_3px_10px_rgba(14,165,233,0.35)]"
                                     : "border-sky-200 bg-sky-50 text-sky-700 hover:bg-sky-100 dark:border-sky-500/30 dark:bg-sky-500/10 dark:text-sky-300"
                             }`}
                         >
                             <svg
                                 viewBox="0 0 24 24"
                                 fill="none"
                                 stroke="currentColor"
                                 strokeWidth={1.7}
                                 strokeLinecap="round"
                                 strokeLinejoin="round"
                                 aria-hidden="true"
                                 className="size-[17px] shrink-0"
                             >
                                 <rect x="3" y="4" width="18" height="16" rx="2" />
                                 <path d="M3 9h18M3 14.5h18M10 9v11" />
                             </svg>

                             {tMarket("portfolioViewer.tabs.tableView", {
                                 defaultValue: isFa ? "نمایش جدولی" : "Table view",
                             })}
                         </button>

                         <button
                             type="button"
                             aria-pressed={showGraph}
                             disabled={!canShowGraph}
                             onClick={() => setGraphDisclosureId(report.disclosureId)}
                             className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-lg border px-2.5 py-1.5 text-xs font-bold transition-all duration-200 enabled:hover:-translate-y-0.5 enabled:active:translate-y-0 disabled:cursor-not-allowed disabled:opacity-40 ${
                                 showGraph
                                     ? "border-violet-400 bg-gradient-to-br from-violet-500 via-indigo-600 to-purple-700 text-white shadow-[0_3px_12px_rgba(139,92,246,0.45)]"
                                     : canShowGraph
                                         ? "border-violet-300 bg-gradient-to-br from-violet-50 to-fuchsia-100 text-violet-800 shadow-[0_2px_8px_rgba(139,92,246,0.18)] hover:from-violet-100 hover:to-fuchsia-200 dark:border-violet-400/40 dark:from-violet-950 dark:to-indigo-950 dark:text-violet-200"
                                         : "border-transparent bg-[var(--color-muted)] text-[var(--color-muted-foreground)]"
                             }`}
                         >
                             <svg
                                 viewBox="0 0 24 24"
                                 aria-hidden="true"
                                 className="size-[19px] shrink-0"
                             >
                                 <circle cx="8" cy="8" r="5" fill="currentColor" />
                                 <circle cx="17.5" cy="6" r="3" fill="currentColor" opacity="0.65" />
                                 <circle cx="17" cy="16" r="4.5" fill="currentColor" opacity="0.85" />
                                 <circle cx="6" cy="18" r="2.5" fill="currentColor" opacity="0.65" />
                             </svg>

                             {tMarket("portfolioViewer.tabs.graphView", {
                                 defaultValue: isFa ? "نمایش گرافیکی" : "Graphical view",
                             })}
                         </button>
                    </div>
                    <button
                        type="button"
                        onPointerDown={(event) =>
                            event.stopPropagation()
                        }
                        onClick={() => {
                            setGraphDisclosureId(null);
                            onClose();
                        }}
                        className="grid size-8 place-items-center rounded-md text-xl leading-none text-[var(--color-muted-foreground)] hover:bg-[var(--color-muted)]"
                        aria-label={tMarket("actions.close")}
                        title={tMarket("actions.close")}
                    >
                        ×
                    </button>
                </div>
            </div>
            <div className="max-h-[calc(100dvh-100px)] overflow-auto p-4">
                <div className="mb-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-[2fr_2fr_2fr_1fr_1fr_1fr]">
                    <SummaryCard
                        label={tMarket(
                            "portfolioViewer.summary.listedReportedMarketValue",
                        )}
                        value={listedDisplayMarketValue}
                        locale={numberLocale}
                    />

                    <SummaryCard
                        label={tMarket(
                            "portfolioViewer.summary.unlistedReportedValue",
                        )}
                        value={unlistedDisplayMarketValue}
                        locale={numberLocale}
                    />
                    <SummaryCard
                        label={tMarket(
                            "portfolioViewer.summary.totalReportedPortfolioValue",
                        )}
                        value={totalReportedPortfolioValue}
                        locale={numberLocale}
                    />
                    <SummaryCard
                        label={tMarket(
                            "portfolioViewer.summary.totalCompanies",
                        )}
                        value={totalPositions}
                        locale={numberLocale}
                    />

                    <SummaryCard
                        label={tMarket(
                            "portfolioViewer.summary.listedCompanies",
                        )}
                        value={listedPositions.length}
                        locale={numberLocale}
                    />

                    <SummaryCard
                        label={tMarket(
                            "portfolioViewer.summary.unlistedCompanies",
                        )}
                        value={unlistedPositions.length}
                        locale={numberLocale}
                    />
                </div>
                {report.isLatestPortfolio && (
                    <div className="mb-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                        <SummaryCard
                        label={tMarket("portfolioViewer.summary.currentPortfolioValue")}
                        value={report.currentPortfolioValue}
                        locale={numberLocale}
                        changePercent={
                            report.currentPortfolioValue != null &&
                            totalReportedPortfolioValue > 0
                                ? (
                                    report.currentPortfolioValue /
                                    totalReportedPortfolioValue - 1
                                  ) * 100
                                : null
                        }
/>

                        <SummaryCard
                            label={tMarket("portfolioViewer.summary.registeredCapital", )}
                            value={report.registeredCapital}
                            locale={numberLocale}
                        />

                        <SummaryCard
                            label={tMarket("portfolioViewer.summary.currentPortfolioValuePerShare", )}
                            value={report.currentPortfolioValuePerShare}
                            locale={numberLocale}
                        />
                        <SummaryCard
                            label={
                                report.currentSharePriceTradeDate
                                    ? tMarket(
                                        "portfolioViewer.summary.currentSharePriceWithDate",
                                        {
                                            date: formatTradeDate(report.currentSharePriceTradeDate,),
                                        },
                                    )
                                    : tMarket(
                                        "portfolioViewer.summary.currentSharePrice",
                                    )
                            }
                            value={report.currentSharePrice}
                            locale={numberLocale}
                        />
                    </div>
                )}
                {!canShowGraph && (
                        <p className="mb-3 text-xs text-[var(--color-muted-foreground)]">
                            {tMarket("portfolioViewer.graph.latestOnly", {
                                defaultValue: isFa
                                    ? "نمایش گرافیکی فعلاً برای آخرین گزارش ماهانه یا صندوق فعال است."
                                    : "Graphical view is currently available for the latest monthly or fund report.",
                            })}
                        </p>
                    )}
                {showGraph ? (
                    <div className="space-y-2">
                        {networkQuery.isError ? (
                            <div className="rounded-lg border p-4 text-center text-sm text-[var(--color-destructive)]">
                                {tMarket("portfolioViewer.graph.loadError", {
                                    defaultValue: isFa
                                        ? "دریافت اطلاعات نمودار ممکن نشد."
                                        : "Unable to load portfolio chart.",
                                })}
                                <button
                                    type="button"
                                    onClick={() => void networkQuery.refetch()}
                                    className="ms-2 underline"
                                >
                                    {tMarket("portfolioViewer.graph.retry", {
                                        defaultValue: isFa ? "تلاش مجدد" : "Retry",
                                    })}
                                </button>
                            </div>
                        ) : !networkQuery.data ? (
                            <div className="rounded-lg border p-6 text-center text-sm text-[var(--color-muted-foreground)]">
                                {tMarket("portfolioViewer.graph.loading", {
                                    defaultValue: isFa ? "در حال دریافت اطلاعات نمودار..." : "Loading chart...",
                                })}
                            </div>
                        ) : networkQuery.data.companyId !== report.parentCompanyId ||
                            networkQuery.data.periodEndDate !== report.periodEndDate ? (
                            <div className="rounded-lg border p-4 text-center text-sm text-[var(--color-muted-foreground)]">
                                {tMarket("portfolioViewer.graph.periodMismatch", {
                                    defaultValue: isFa
                                        ? "نمودار منطبق با دوره این گزارش موجود نیست."
                                        : "No chart is available for this report period.",
                                })}
                            </div>
                        ) : (
                            <>
                                <p className="text-xs text-[var(--color-muted-foreground)]">
                                    {tMarket("portfolioViewer.graph.basisNote", {
                                        defaultValue: isFa
                                            ? "نمودار بر مبنای ارزش بازار شناخته‌شده در Snapshot مالکیت است؛ ممکن است با مبالغ گزارش کدال یا ارزش روز متفاوت باشد."
                                            : "The chart uses known market values in the ownership snapshot, which may differ from reported or current values.",
                                    })}
                                </p>
                                <PortfolioNetwork
                                    key={report.disclosureId}
                                    data={networkQuery.data}
                                    showHeader={false}
                                    language={i18n.resolvedLanguage ?? i18n.language}
                                />
                            </>
                        )}
                    </div>
                ) : (
                    <div className="overflow-x-auto rounded-lg border border-[var(--color-border)]">
                        <table className="w-full min-w-[1000px] border-collapse text-center text-sm">
                            <thead>
                                <tr className="border-b bg-[var(--color-muted)]/40 text-xs font-semibold text-[var(--color-muted-foreground)]">
                                    <th className="px-3 py-2 text-right">
                                        شرکت
                                    </th>

                                    <th className="px-3 py-2">
                                        نوع
                                    </th>

                                    <th className="px-3 py-2">
                                        درصد مالکیت
                                    </th>

                                    <th className="px-3 py-2">
                                        تعداد پایان دوره
                                    </th>

                                    <th className="px-3 py-2">
                                        بهای تمام‌شده
                                    </th>

                                    <th className="px-3 py-2">                                    
                                       {report.isLatestPortfolio                                       
                                          ? "ارزش روز"                                          
                                          : "ارزش پایان دوره"}                                          
                                    </th>

                                    <th className="px-3 py-2">
                                        بهای هر سهم
                                    </th>

                                    <th className="px-3 py-2">                                    
                                        قیمت گزارش                                      
                                    </th>
                                    
                                    <th className="px-3 py-2">                                    
                                        قیمت روز                                      
                                    </th>
                                </tr>
                            </thead>

                            <tbody>
                                {listedPositions.length > 0 && (
                                    <>
                                        <PortfolioGroupHeader
                                            title={tMarket(
                                                "portfolioViewer.groups.listedInvestments",
                                            )}
                                            countLabel={tMarket(
                                                "portfolioViewer.groups.countItems",
                                                {
                                                    count:
                                                        listedPositions.length.toLocaleString(
                                                            numberLocale,
                                                        ),
                                                },
                                            )}
                                                isListed                                                
                                                actions={portfolioSelector}                                                
                                        />
                                        

                                        {listedPositions.map(
                                            (position) => (
                                                <PortfolioRow
                                                    key={position.id}
                                                    position={position}
                                                    locale={numberLocale}
                                                    listedLabel={tMarket(
                                                        "portfolioViewer.types.listed",
                                                    )}
                                                    unlistedLabel={tMarket(
                                                        "portfolioViewer.types.unlisted",
                                                    )}
                                                />
                                            ),
                                        )}
                                    </>
                                )}

                                {(report.sourceType === PortfolioSourceType.FundPortfolio                                
                                   ? unlistedGroups                                   
                                   : [                                   
                                       {                                   
                                         title: tMarket("portfolioViewer.groups.unlistedInvestments",),                                   
                                         positions: unlistedPositions,                                   
                                       },                                       
                                     ].filter((group) => group.positions.length > 0)                                     
                                     ).map((group) => (                                     
                                        <Fragment key={group.title}>                                        
                                        <PortfolioGroupHeader                                        
                                           title={group.title}                                           
                                           countLabel={tMarket( 
                                           "portfolioViewer.groups.countItems",
                {
                    count: group.positions.length.toLocaleString(
                        numberLocale,
                    ),
                },
            )}
            isListed={false}
        />

        {group.positions.map((position) => (
            <PortfolioRow
                key={position.id}
                position={position}
                locale={numberLocale}
                listedLabel={tMarket(
                    "portfolioViewer.types.listed",
                )}
                unlistedLabel={tMarket(
                    "portfolioViewer.types.unlisted",
                )}
            />
        ))}
    </Fragment>
))}
                            </tbody>
                        </table>
                    </div>
                )}
            </div>
        </div>
    );
}

function SummaryCard({
    label,
    value,
    locale,
    changePercent,
}: {
    label: string;
    value: number | null;
    locale: string;
    changePercent?: number | null;
}) {
    return (
        <div className="rounded-lg border border-[var(--color-border)] bg-[var(--color-background)] px-4 py-3">
            <div className="text-xs text-[var(--color-muted-foreground)]">
                {label}
            </div>

            <div
                dir="ltr"
                className="mt-1 text-lg font-semibold tabular-nums"
            >
                {formatNumber(value, locale)}
            </div>

            {changePercent != null && (
                <div
                    className={`mt-1 text-xs font-semibold ${
                        changePercent > 0
                            ? "text-emerald-600 dark:text-emerald-400"
                            : changePercent < 0
                                ? "text-red-600 dark:text-red-400"
                                : "text-[var(--color-muted-foreground)]"
                    }`}
                >
                    <span className="me-1 inline-flex align-middle">
                       {changePercent > 0 ? (
                         <TrendingUp className="size-4" />
                           ) : changePercent < 0 ? (
                         <TrendingDown className="size-4" />
                           ) : (
                         "—"
                       )}
                  </span>  
                    <span dir="ltr">
                        {changePercent.toLocaleString(locale, {
                            minimumFractionDigits: 2,
                            maximumFractionDigits: 2,
                            signDisplay: "exceptZero",
                        })}%
                    </span>
                    {" نسبت به گزارش"}
                </div>
            )}
        </div>
    );
}

function PortfolioGroupHeader({
    title,
    countLabel,
    isListed,
    actions,
}: {
    title: string;
    countLabel: string;
    isListed: boolean;
    actions?: ReactNode;
}) {
    return (
        <tr>
            <td
                colSpan={9}
                className={
                    isListed
                        ? "relative border-y border-emerald-500/20 bg-emerald-500/10 px-3 py-2.5 text-start font-semibold text-emerald-700 dark:text-emerald-300"
                        : "relative border-y border-amber-500/20 bg-amber-500/10 px-3 py-2.5 text-start font-semibold text-amber-700 dark:text-amber-300"
                }
            >
                <div className={actions ? "pe-[140px]" : ""}>
                    {title}

                    <span className="ms-2 text-xs font-normal opacity-70">
                        {countLabel}
                    </span>
                </div>

                {actions && (
                    <div className="absolute inset-y-0 end-0 flex items-stretch">
                        {actions}
                    </div>
                )}
            </td>
        </tr>
    );
}
function PortfolioRow({
    position,
    locale,
    listedLabel,
    unlistedLabel,
}: {
    position: PortfolioPosition;
    locale: string;
    listedLabel: string;
    unlistedLabel: string;
}) {

    const assetTypeLabels: Record<number, string> = {
    [PortfolioAssetType.Unknown]: "نامشخص",
    [PortfolioAssetType.FundUnit]: "واحد‌صندوق",
    [PortfolioAssetType.Bond]: "اوراق‌بدهی",
    [PortfolioAssetType.BankDeposit]: "سپرده‌بانکی",
    [PortfolioAssetType.Commodity]: "کالایی",
    [PortfolioAssetType.Derivative]: "مشتقات",
    [PortfolioAssetType.Other]: "سایر‌دارایی‌ها",
};

const assetTypeLabel = position.assetType != null
    ? assetTypeLabels[position.assetType] ?? "سایر دارایی‌ها"
    : position.isListed
        ? listedLabel
        : unlistedLabel;
    const displayName =
        position.symbol ??
        position.companyName ??
        position.rawCompanyName;

    return (
        <tr
            className={
                position.isListed
                    ? "border-b bg-emerald-500/[0.04] transition-colors last:border-0 hover:bg-emerald-500/[0.09]"
                    : "border-b bg-amber-500/[0.055] transition-colors last:border-0 hover:bg-amber-500/[0.11]"
            }
        >
            <td className="px-3 py-2 text-right">
    <div
        className="w-[210px] truncate whitespace-nowrap"
        title={position.companyName ?? position.rawCompanyName}
    >
        <span className="font-medium">
            {displayName}{" "}
        </span>

        {position.symbol && position.companyName && (
            <span className="ms-1 text-xs text-[var(--color-muted-foreground)]">
                {position.companyName}
            </span>
        )}
    </div>
</td>

            <td className="px-0 py-2">            
               {assetTypeLabel}            
            </td>

            <NumberCell
                value={position.ownershipPercent}
                locale={locale}
            />

            <NumberCell
                value={position.endingQuantity}
                locale={locale}
            />

            <NumberCell
                value={position.endingCost}
                locale={locale}
            />

            <NumberCell
                value={getDisplayMarketValue(position)}
                locale={locale}
            />

            <NumberCell
                value={position.endingCostPerShare}
                locale={locale}
            />

            <NumberCell
                value={position.endingMarketPrice}
                locale={locale}
            />

            <NumberCell
                value={position.currentPrice}
                locale={locale}
            />
        </tr>
    );
}
function NumberCell({
    value,
    locale,
}: {
    value: number | null;
    locale: string;
}) {
    return (
        <td
            dir="ltr"
            className="px-0 py-2 tabular-nums"
        >
            {formatNumber(value, locale)}
        </td>
    );
}
function formatNumber(
    value: number | null,
    locale: string,
) {
    return value?.toLocaleString(locale) ?? "—";
}
function formatTradeDate(
    value: string | null | undefined,
): string | null {
    if (!value || value.length !== 8) {
        return value ?? null;
    }

    return `${value.slice(0, 4)}/${value.slice(4, 6)}/${value.slice(6, 8)}`;
}
function getDisplayMarketValue(
    position: PortfolioPosition,
): number | null {
    return position.currentValue ??
        position.endingNetSaleValue ??
        position.endingMarketValue ??
        position.endingCost;
}