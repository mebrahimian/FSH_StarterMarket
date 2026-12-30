import { Info } from "lucide-react";
import { useQuery } from "@tanstack/react-query";
import { PerformanceAnalysis } from "./performance-analysis";
import type { PerformanceSnapshot } from "@/api/market-intelligence";
import { useEffect, useState } from "react";
import { PerformanceHistory } from "./performance-history";
import { useTranslation } from "react-i18next";
import { PerformanceAggregate } from "./performance-aggregate";
import {
    getPerformanceSnapshots,
    getIndustries,
    getMySubscriptionSelections,
    type IndustryReference,
    type PerformanceMode,
    type PerformanceResponse,
    type PerformanceSortBy,
} from "@/api/market-intelligence";

export type { PerformanceMode } from "@/api/market-intelligence";

type PerformanceDashboardProps = {
    mode: PerformanceMode;
};

type QueryState = {
    periodMonth: string;
    search: string;
    industryId: string;
    industryGroupId: string;
    pageNumber: number;
    pageSize: number;
    sortBy: PerformanceSortBy;
    sortDir: "asc" | "desc";
    revision: number;
};

type LoadResult = {
    query: QueryState;
    data: PerformanceResponse | null;
    error: string | null;
};

export function PerformanceDashboard({
    mode,
}: PerformanceDashboardProps) {
    return (
        <PerformanceDashboardContent
            key={mode}
            mode={mode}
        />
    );
}

function PerformanceDashboardContent({
    mode,
}: PerformanceDashboardProps) {
    const { t, i18n } = useTranslation([
    "navigation",
    "marketIntelligence",
]);

    const isPersian = (
        i18n.resolvedLanguage ?? i18n.language
    ).toLowerCase().startsWith("fa");

    const tr = (fa: string, en: string) =>
        isPersian ? fa : en;

    const locale = isPersian ? "fa-IR" : "en-US";

    const isFund = mode === "fund";
    const isPortfolio = mode === "portfolio" || isFund;
    const { data: selections } = useQuery({
    queryKey: [
        "market-intelligence",
        "subscription",
        "me",
        "selections",
    ],
    queryFn: getMySubscriptionSelections,
    enabled: isPortfolio && !isFund,
});

const defaultSymbols =
    selections?.defaultPortfolioValuationCompanyIds
        ?.map(x => `«${x.symbol}»`)
        .join(isPersian ? "، " : ", ") ?? "";

const accessMessage = isFund
    ? tr(
        "عملکرد تاریخی صندوق‌ها ویژه کاربران دارای اشتراک طلایی است.",
        "Historical fund performance is available to Gold subscribers only.",
    )
    : t(
    isPortfolio
        ? defaultSymbols
            ? "performanceAccess.portfolio"
            : "performanceAccess.portfolioFallback"
        : "performanceAccess.sales",
    {
        ns: "marketIntelligence",
        symbols: defaultSymbols,
    },
);
    const title = isFund
        ? t("items.fundPortfolioPerformance")
        : isPortfolio
        ? t("items.portfolioPerformance")
        : t("items.salesPerformance");

    const [searchInput, setSearchInput] = useState("");

    const [historyCompany, setHistoryCompany] =
    useState<{
        companyId: number;
        symbol: string | null;
        view: "performance" | "raw";
    } | null>(null);
    const [analysisCompany, setAnalysisCompany] =
    useState<{
        symbol: string | null;
        snapshot: PerformanceSnapshot;
    } | null>(null);
    const dateParts = new Intl.DateTimeFormat(
        "en-US-u-ca-persian-nu-latn",
        {
            year: "numeric",
            month: "numeric",
            timeZone: "Asia/Tehran",
        },
    ).formatToParts(new Date());

    const currentPersianYear = Number(
        dateParts.find(part => part.type === "year")?.value,
    );

    const currentPersianMonth = Number(
        dateParts.find(part => part.type === "month")?.value,
    );

    const latestYear = currentPersianMonth === 1
        ? currentPersianYear - 1
        : currentPersianYear;

    const latestMonth = currentPersianMonth === 1
        ? 12
        : currentPersianMonth - 1;

    const latestPeriod =
        `${latestYear}/${String(latestMonth).padStart(2, "0")}`;

    const periodYears = Array.from(
        { length: Math.max(0, latestYear - 1399 + 1) },
        (_, index) => latestYear - index,
    );

    const monthNames = [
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

    const [query, setQuery] = useState<QueryState>({
        periodMonth: latestPeriod,        
        search: "",        
        industryId: "",        
        industryGroupId: "",        
        pageNumber: 1,        
        pageSize: 20,        
        sortBy: "MONTHLYYOY",        
        sortDir: "desc",        
        revision: 0,    
    });

const [industries, setIndustries] =
    useState<IndustryReference[]>([]);

const [industriesLoading, setIndustriesLoading] =
    useState(true);

const [industriesError, setIndustriesError] =
    useState(false);

useEffect(() => {
    let cancelled = false;

    if (mode === "fund") {
        return;
    }

    getIndustries(mode)
        .then((response) => {
            if (!cancelled) {
                setIndustries(response);
            }
        })
        .catch(() => {
            if (!cancelled) {
                setIndustriesError(true);
            }
        })
        .finally(() => {
            if (!cancelled) {
                setIndustriesLoading(false);
            }
        });

    return () => {
        cancelled = true;
    };
}, [mode]);

const industryGroups =
    industries.find(
        (item) => item.industryId === query.industryId,
    )?.groups ?? [];


    const [result, setResult] =
        useState<LoadResult | null>(null);

    // =============================================
    // Load server-side performance data
    // =============================================

    useEffect(() => {
        let cancelled = false;

        getPerformanceSnapshots(mode, {
                periodMonth: query.periodMonth,
    search: query.search,
    industryId: isFund ? "" : query.industryId,
    industryGroupId: isFund ? "" : query.industryGroupId,
    pageNumber: query.pageNumber,
    pageSize: query.pageSize,
    sortBy: query.sortBy,
    sortDir: query.sortDir,
})
            .then((response) => {
                if (!cancelled) {
                    setResult({
                        query,
                        data: response,
                        error: null,
                    });
                }
            })
            .catch((error: unknown) => {
                if (!cancelled) {
                    setResult({
                        query,
                        data: null,
                        error:
                            error instanceof Error
                                ? error.message
                                : "Request failed",
                    });
                }
            });

        return () => {
            cancelled = true;
        };
    }, [mode, query]);

    const currentResult =
        result?.query === query ? result : null;

    const loading = currentResult === null;

    const data = currentResult?.data ?? null;

    const error = currentResult?.error ?? null;

    const items = data?.items ?? [];
    const aggregate = data?.aggregate ?? null;

    // =============================================
    // Formatting
    // =============================================

    function formatNumber(
        value: number | null | undefined,
    ): string {
        if (value == null || !Number.isFinite(value)) {
            return "—";
        }

        return new Intl.NumberFormat(locale, {
            maximumFractionDigits: isPortfolio ? 0 : 2,
        }).format(value);
    }

    function formatPeriod(
        value: string | null | undefined,
    ): string {
        if (!value) {
            return "—";
        }

        if (!isPersian) {
            return value;
        }

        return value.replace(
            /[0-9]/g,
            (digit) => "۰۱۲۳۴۵۶۷۸۹"[Number(digit)],
        );
    }

    function renderPercent(
        value: number | null | undefined,
    ) {
        if (value == null || !Number.isFinite(value)) {
            return (
                <span className="text-muted-foreground">
                    —
                </span>
            );
        }

        const color =
            value > 0
                ? "text-emerald-600 dark:text-emerald-400"
                : value < 0
                    ? "text-rose-600 dark:text-rose-400"
                    : "text-muted-foreground";

        return (
            <span
                dir="ltr"
                className={`whitespace-nowrap font-medium tabular-nums ${color}`}
            >
                {value > 0 ? "+" : ""}{Math.round(value)}%
            </span>
        );
    }

    // =============================================
    // Search, sort and pagination
    // =============================================

    useEffect(() => {
        const search = searchInput.trim();

        if (search === query.search) {
            return;
        }

        const timer = window.setTimeout(() => {
            setQuery((previous) =>
                previous.search === search
                    ? previous
                    : {
                        ...previous,
                        search,
                        pageNumber: 1,
                    },
            );
        }, 500);

        return () => window.clearTimeout(timer);
    }, [searchInput, query.search]);

    function applySearch() {
        const search = searchInput.trim();

        setQuery((previous) =>
            previous.search === search
                ? previous
                : {
                    ...previous,
                    search,
                    pageNumber: 1,
                },
        );
    }

    function clearSearch() {
        setSearchInput("");

        setQuery((previous) => ({
            ...previous,
            search: "",
            pageNumber: 1,
        }));
    }

    function changeSort(sortBy: PerformanceSortBy) {
        setQuery((previous) => ({
            ...previous,
            sortBy,
            sortDir:
                previous.sortBy === sortBy
                    ? previous.sortDir === "asc"
                        ? "desc"
                        : "asc"
                    : sortBy === "SYMBOL" ||
                        sortBy === "COMPANYNAME"
                        ? "asc"
                        : "desc",
            pageNumber: 1,
        }));
    }

    function changePage(pageNumber: number) {
        setQuery((previous) => ({
            ...previous,
            pageNumber: Math.max(1, pageNumber),
        }));
    }

    function reload() {
        setQuery((previous) => ({
            ...previous,
            revision: previous.revision + 1,
        }));
    }

    function renderSortableHeader(
        label: string,
        sortBy: PerformanceSortBy,
    ) {
        const active = query.sortBy === sortBy;

        return (
            <th
                scope="col"
                aria-sort={
                    active
                        ? query.sortDir === "asc"
                            ? "ascending"
                            : "descending"
                        : "none"
                }
                className="whitespace-nowrap px-2 py-3 text-center"
            >
                <button
                    type="button"
                    onClick={() => changeSort(sortBy)}
                    className={`inline-flex items-center gap-1 transition-colors hover:text-primary ${
                        active
                            ? "font-bold text-primary"
                            : "font-medium"
                    }`}
                >
                    {label}

                    <span
                        aria-hidden="true"
                        className={
                            active
                                ? "text-primary"
                                : "text-muted-foreground"
                        }
                    >
                        {active
                            ? query.sortDir === "asc"
                                ? "↑"
                                : "↓"
                            : "↕"}
                    </span>
                </button>
            </th>
        );
    }

    const buttonClass =
        "rounded-md border bg-background px-3 py-2 text-sm " +
        "transition-colors hover:bg-muted " +
        "disabled:cursor-not-allowed disabled:opacity-40";

    const totalCount = data?.totalCount ?? 0;

    const totalPages = data?.totalPages ?? 0;

    const firstItem =
        totalCount > 0
            ? (query.pageNumber - 1) * query.pageSize + 1
            : 0;

    const lastItem =
        totalCount > 0
            ? Math.min(
                query.pageNumber * query.pageSize,
                totalCount,
            )
            : 0;

    // =============================================
    // Dashboard
    // =============================================

    return (
        <div
            className="min-w-0 space-y-5 p-3 md:p-6"
            dir={isPersian ? "rtl" : "ltr"}
        >
            {/* Page header */}

            <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
                <div className="min-w-0 flex-1 space-y-2">            
                   <h1 className="text-2xl font-bold">
                       {title}
                   </h1>
                   <p className="text-sm text-muted-foreground">
                        {isPortfolio
                            ? tr(
                                isFund
    ? "تحلیل تغییرات تاریخی ارزش پرتفوی صندوق‌ها از سال ۱۳۹۹"
    : "تحلیل تغییرات تاریخی ارزش پرتفوی شرکت‌ها از سال ۱۳۹۹",
                                isFund
    ? "Historical fund portfolio value analysis since 1399"
    : "Historical portfolio value analysis since 1399",
                            )
                            : tr(
                                "تحلیل روند فروش و عملکرد تاریخی شرکت‌ها از سال ۱۳۹۹",
                                "Historical sales performance analysis since 1399",
                            )}
                    </p>
                </div>
                <div className="flex items-start gap-2 rounded-lg border border-sky-500/20 bg-sky-500/5 px-3 py-2 lg:w-[55%]">
                    <Info
                        className="mt-0.5 h-4 w-4 shrink-0 text-sky-600 dark:text-sky-400"
                        aria-hidden="true"
                    />

                    <div className="space-y-1">
                        <div className="text-xs font-semibold text-sky-700 dark:text-sky-300">
                            {t("performanceAccess.title", {
                                ns: "marketIntelligence",
                            })}
                        </div>

                        <p className="text-xs leading-5 text-muted-foreground">
                            {accessMessage}
                        </p>
                    </div>
                </div>
            </div>

            {/* Search and controls */}

            <div className="rounded-lg border bg-card p-4">

    <div className="mb-4 flex flex-wrap items-center justify-center gap-3 border-b pb-4">

        <span className="text-sm font-semibold">
            {tr("دوره مقایسه", "Comparison period")}
        </span>

        <select
            value={query.periodMonth.slice(0, 4)}
            aria-label={tr("سال", "Year")}
            onChange={(event) => {
                const year = event.target.value;

                setQuery(previous => {
                    if (!year) {
                        return {
                            ...previous,
                            periodMonth: "",
                            pageNumber: 1,
                        };
                    }

                    const maxMonth =
                        Number(year) === latestYear
                            ? latestMonth
                            : 12;

                    const month = Math.min(
                        Number(previous.periodMonth.slice(5, 7))
                            || maxMonth,
                        maxMonth,
                    );

                    return {
                        ...previous,
                        periodMonth:
                            `${year}/${String(month).padStart(2, "0")}`,
                        pageNumber: 1,
                    };
                });
            }}
            className="h-10 rounded-md border bg-background px-4 text-sm"
        >
            <option value="">
                {tr(
                    mode === "fund" ? "آخرین دوره هر صندوق" : "آخرین دوره هر شرکت",
                                mode === "fund" ? "Latest period of each fund" : "Latest per company",
                )}
            </option>

            {periodYears.map(year => (
                <option key={year} value={year}>
                    {year.toLocaleString(locale, {
                        useGrouping: false,
                    })}
                </option>
            ))}
        </select>

        <select
            value={query.periodMonth.slice(5, 7)}
            disabled={!query.periodMonth}
            aria-label={tr("ماه", "Month")}
            onChange={(event) =>
                setQuery(previous => ({
                    ...previous,
                    periodMonth:
                        `${previous.periodMonth.slice(0, 4)}/${event.target.value}`,
                    pageNumber: 1,
                }))
            }
            className="h-10 min-w-32 rounded-md border bg-background px-4 text-sm disabled:opacity-40"
        >
            {!query.periodMonth && (
                <option value="">—</option>
            )}

            {monthNames
                .slice(
                    0,
                    Number(query.periodMonth.slice(0, 4)) === latestYear
                        ? latestMonth
                        : 12,
                )
                .map((month, index) => {
                    const code = String(index + 1).padStart(2, "0");

                    return (
                        <option key={code} value={code}>
                            {isPersian ? month : code}
                        </option>
                    );
                })}
        </select>

    </div>

                <div className="flex flex-wrap items-center gap-3">

                    <form
                        className="flex min-w-0 flex-1 flex-wrap items-center gap-2"
                        onSubmit={(event) => {
                            event.preventDefault();
                            applySearch();
                        }}
                    >
                        <input
                            type="search"
                            value={searchInput}
                            onChange={(event) =>
                                setSearchInput(event.target.value)
                            }
                            placeholder={tr(
                                mode === "fund" ? "جستجوی نماد یا نام صندوق..." : "جستجوی نماد یا نام شرکت...",
                                mode === "fund" ? "Search symbol or fund name..." : "Search symbol or company...",
                            )}
                            aria-label={tr(
                                mode === "fund" ? "جستجوی صندوق" : "جستجوی شرکت",
                                mode === "fund" ? "Search fund" : "Search company",
                            )}
                            className="h-10 min-w-40 flex-1 rounded-md border bg-background px-3 text-sm outline-none focus:ring-2 focus:ring-ring"
                        />

                        

                        {(searchInput || query.search) && (
                            <button
                                type="button"
                                onClick={clearSearch}
                                className={buttonClass}
                            >
                                {tr("پاک کردن", "Clear")}
                            </button>
                        )}
                    </form>
                    <div className="flex min-w-0 flex-col items-center gap-2 sm:flex-row">
                         {!isFund && (
                             <>
                         <select
                             value={query.industryId}
                             disabled={industriesLoading || industriesError}
                             aria-label={tr("صنعت", "Industry")}
                             onChange={(event) =>
                                 setQuery((previous) => ({
                                     ...previous,
                                     industryId: event.target.value,
                                     industryGroupId: "",
                                     pageNumber: 1,
                                 }))
                             }
                             className="h-10 w-full min-w-0 rounded-md border bg-background px-3 text-sm sm:w-44"
                         >
                             <option value="">
                                 {tr("همه صنایع", "All industries")}
                             </option>

                             {industries.map((industry) => (
                                 <option
                                     key={industry.industryId}
                                     value={industry.industryId}
                                 >
                                     {industry.industryName}
                                 </option>
                             ))}
                         </select>

                         <select
                             value={query.industryGroupId}
                             disabled={
                                 industriesLoading ||
                                 industriesError ||
                                 industryGroups.length === 0
                             }
                             aria-label={tr("زیرگروه صنعت", "Industry group")}
                             onChange={(event) =>
                                 setQuery((previous) => ({
                                     ...previous,
                                     industryGroupId: event.target.value,
                                     pageNumber: 1,
                                 }))
                             }
                             className="h-10 w-full min-w-0 rounded-md border bg-background px-3 text-sm disabled:opacity-50 sm:w-44"
                         >
                             <option value="">
                                 {tr("همه زیرگروه‌ها", "All groups")}
                             </option>

                             {industryGroups.map((group) => (
                                 <option
                                     key={group.industryGroupId}
                                     value={group.industryGroupId}
                                 >
                                     {group.industryGroupName}
                                 </option>
                             ))}
                         </select>
                             </>
                         )}

                         {!isFund && industriesError && (
                             <span className="text-xs text-rose-600">
                                 {tr(
                                     "خطا در دریافت صنایع",
                                     "Failed to load industries",
                                 )}
                             </span>
                         )}
                    </div>
                    <div className="flex items-center gap-2">
                        <span className="text-sm text-muted-foreground">
                            {tr("تعداد نمایش", "Page size")}
                        </span>

                        <select
                            value={query.pageSize}
                            aria-label={tr(
                                "تعداد ردیف در صفحه",
                                "Rows per page",
                            )}
                            onChange={(event) =>
                                setQuery((previous) => ({
                                    ...previous,
                                    pageSize: Number(
                                        event.target.value,
                                    ),
                                    pageNumber: 1,
                                }))
                            }
                            className="h-10 rounded-md border bg-background px-3 text-sm"
                        >
                            {[10, 20, 50, 100].map((size) => (
                                <option
                                    key={size}
                                    value={size}
                                >
                                    {formatNumber(size)}
                                </option>
                            ))}
                        </select>

                        <button
                            type="button"
                            onClick={reload}
                            disabled={loading}
                            className={buttonClass}
                        >
                            {tr("بروزرسانی", "Refresh")}
                        </button>
                    </div>
                </div>

                <div className="mt-4 text-sm text-muted-foreground">
                    {loading
                        ? tr("در حال دریافت اطلاعات...", "Loading data...")
                        : !error
                            ? `${formatNumber(totalCount)} ${tr(mode === "fund" ? "صندوق" : "شرکت",
                                mode === "fund" ? "funds" : "companies")}`
                            : null}
                </div>
            </div>

            {/* Error */}

            {error && (
                <div
                    role="alert"
                    className="rounded-lg border border-rose-500/30 bg-rose-500/5 p-4"
                >
                    <p className="font-medium text-rose-600 dark:text-rose-400">
                        {tr(
                            "خطا در دریافت اطلاعات عملکرد",
                            "Failed to load performance data",
                        )}
                    </p>

                    <p
                        dir="auto"
                        className="mt-2 break-all text-sm text-muted-foreground"
                    >
                        {error}
                    </p>

                    <button
                        type="button"
                        onClick={reload}
                        className={`mt-3 ${buttonClass}`}
                    >
                        {tr("تلاش مجدد", "Try again")}
                    </button>
                </div>
            )}
            {!loading && !error && aggregate && (            
               <PerformanceAggregate            
                 mode={mode}            
                 aggregate={aggregate}/>)               
            }
            {/* Performance table */}

            {!error && (
                <div
                    aria-busy={loading}
                    className="min-w-0 overflow-hidden rounded-lg border bg-card"
                >
                    <div className="overflow-x-auto">
                        <table className="w-full text-sm">
                            <thead className="border-b bg-muted/50 text-muted-foreground">
                                <tr>
                                    <th className="py-3 text-center">
                                        #
                                    </th>

                                    {renderSortableHeader(
                                        tr("نماد", "Symbol"),
                                        "SYMBOL",
                                    )}

                                    {renderSortableHeader(
                                        tr(mode === "fund" ? "نام صندوق" : "نام‌شرکت",
                                mode === "fund" ? "Fund name" : "Company"),
                                        "COMPANYNAME",
                                    )}

                                    <th className="whitespace-nowrap py-3 text-center font-medium">
                                        {tr("پایان‌دوره", "Period")}
                                    </th>

                                    {renderSortableHeader(
                                        isPortfolio
                                            ? tr(
                                                "ارزش‌پرتفوی",
                                                "Portfolio value",
                                            )
                                            : tr(
                                                "فروش‌ماهانه",
                                                "Monthly sales",
                                            ),
                                        "CURRENTVALUE",
                                    )}

                                    {renderSortableHeader(
                                        tr("رشد‌سالانه‌ماه", "Monthly YoY"),
                                        "MONTHLYYOY",
                                    )}

                                    {renderSortableHeader(
                                        tr("عملکرد۳ماهه", "3 months"),
                                        "THREEMONTH",
                                    )}

                                    {renderSortableHeader(
                                        tr("عملکرد۶ماهه", "6 months"),
                                        "SIXMONTH",
                                    )}

                                    {renderSortableHeader(
                                        tr("ازابتدای‌سال‌مالی", "Fiscal YTD"),
                                        "YTD",
                                    )}

                                    <th className="whitespace-nowrap py-3 text-center font-medium">
                                        {tr("داده‌های پایه", "Underlying data")}
                                    </th>
                                    <th className="whitespace-nowrap py-3 text-center font-medium">
                                        {tr("تحلیل‌تاریخی", "Historical analysis")}
                                    </th>
                                </tr>
                            </thead>

                            <tbody>
                                {loading && (
                                    <tr>
                                        <td
                                            colSpan={11}
                                            className="h-40 text-center text-muted-foreground"
                                        >
                                            <span
                                                role="status"
                                                className="animate-pulse"
                                            >
                                                {tr(
                                                    "در حال دریافت اطلاعات...",
                                                    "Loading performance data...",
                                                )}
                                            </span>
                                        </td>
                                    </tr>
                                )}

                                {!loading && items.length === 0 && (
                                    <tr>
                                        <td
                                            colSpan={11}
                                            className="h-40 text-center text-muted-foreground"
                                        >
                                            {tr(
                                                "اطلاعاتی یافت نشد.",
                                                "No results found.",
                                            )}
                                        </td>
                                    </tr>
                                )}

                                {!loading &&
                                    items.map((item, index) => {
                                        const snapshot = item.isLocked
                                            ? null
                                            : item.snapshot;

                                        return (
                                            <tr
                                                key={item.companyId}
                                                className="border-b transition-colors last:border-b-0 hover:bg-muted/30"
                                            >
                                                <td className="py-4 text-center text-muted-foreground">
                                                    {formatNumber(
                                                        firstItem + index,
                                                    )}
                                                </td>
                                                <td className="whitespace-nowrap py-4 text-center font-bold">
                                                    {item.symbol || "—"}
                                                </td>
                                                <td className="min-w-32 py-4">
                                                    {item.companyName || "—"}
                                                </td>
                                                <td dir="ltr" className="whitespace-nowrap py-4 text-center tabular-nums">
                                                    {formatPeriod(snapshot?.periodEndDate, )}
                                                </td>
                                                {item.isLocked                                                 
                                                   ? (
                                                       <td colSpan={5} className="py-4 text-center">
                                                          <span className="text-xs text-muted-foreground">
                                                             {tr("نیازمند دسترسی اشتراک", "Subscription required",)}
                                                          </span>
                                                       </td>                                                       
                                                     )                                                      
                                                   : (                                                   
                                                       <>
                                                      <td dir="ltr" className="whitespace-nowrap py-4 text-center font-medium tabular-nums">
                                                         {formatNumber(snapshot?.currentValue,)}
                                                      </td>
                                                      <td className="py-4 text-center">
                                                         {renderPercent(snapshot?.monthlyYoYGrowthPercent,)}
                                                      </td>
                                                      <td className="py-4 text-center">
                                                         {renderPercent(snapshot?.threeMonthGrowthPercent,)}
                                                      </td>
                                                      <td className="py-4 text-center">
                                                         {renderPercent(snapshot?.sixMonthGrowthPercent,)}
                                                      </td>
                                                      <td className="py-4 text-center">
                                                         {renderPercent(snapshot?.yearToDateGrowthPercent,)}
                                                      </td>
                                                      </>
                                                      )                                                    
                                                }
                                                <td className="whitespace-nowrap py-4 text-center">                                                
                                                   {item.isLocked                                                    
                                                      ? (                                                   
                                                          <span title={tr("نیازمند دسترسی اشتراک", "Subscription required",)}>                                                     
                                                               🔒                                                     
                                                          </span>)                                                          
                                                      : (                                                      
                                                          <button type="button"                                                          
                                                                  onClick={() => setHistoryCompany({companyId: item.companyId,
                                                                       symbol: item.symbol,
                                                                       view: "raw", }) }                                                                   
                                                                  className="inline-flex items-center justify-center rounded-md p-2 text-primary hover:bg-muted"                                                                  
                                                                  title={tr("مشاهده داده‌های پایه", "View underlying data",)}                                                                  
                                                                  aria-label={tr("مشاهده داده‌های پایه", "View underlying data",)}>                                                                  
                                                               <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor"                                                                
                                                                    strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round"                                                                    
                                                                    aria-hidden="true">                                                                    
                                                                    <rect x="3" y="4" width="18" height="16" rx="2" />                                                               
                                                                    <path d="M3 9h18M3 14h18M9 4v16M15 4v16" />                                                               
                                                               </svg>                                                               
                                                          </button>                                                          
                                                        )                                                        
                                                  }                                                  
                                                </td>
                                                <td className="whitespace-nowrap px-2 py-4 text-center">
                                                    {item.isLocked ? (
                                                        <span>🔒</span>
                                                    ) : snapshot ? (
                                                        <button
                                                            type="button"
                                                            onClick={() =>
                                                                setAnalysisCompany({
                                                                    symbol: item.symbol,
                                                                    snapshot,
                                                                })
                                                            }
                                                            className="inline-flex items-center justify-center rounded-md p-2 text-primary hover:bg-muted"
                                                            title={tr("تحلیل تاریخی", "Historical analysis")}
                                                            aria-label={tr("تحلیل تاریخی", "Historical analysis")}
                                                        >
                                                            <svg
                                                                width="20"
                                                                height="20"
                                                                viewBox="0 0 24 24"
                                                                fill="none"
                                                                stroke="currentColor"
                                                                strokeWidth="1.7"
                                                                strokeLinecap="round"
                                                                strokeLinejoin="round"
                                                                aria-hidden="true"
                                                            >
                                                                <path d="M3 3v18h18" />
                                                                <path d="M7 16v-3" />
                                                                <path d="M12 16v-6" />
                                                                <path d="M17 16v-9" />
                                                                <path d="m7 9 5-4 5 1 4-4" />
                                                            </svg>
                                                        </button>
                                                    ) : (
                                                        "—"
                                                    )}                                                    
                                                </td>
                                            </tr>
                                        );
                                    })}
                            </tbody>
                        </table>
                    </div>

                    {/* Pagination */}

                    <div className="flex flex-wrap items-center justify-between gap-3 border-t p-4">
                        <div className="text-xs text-muted-foreground">
                            {!loading &&
                                `${tr("نمایش", "Showing")} ${formatNumber(firstItem)} ${tr("تا", "to")} ${formatNumber(lastItem)} ${tr("از", "of")} ${formatNumber(totalCount)}`}
                        </div>

                        <div className="flex flex-wrap items-center gap-2">
                            <button
                                type="button"
                                onClick={() => changePage(1)}
                                disabled={
                                    loading ||
                                    query.pageNumber <= 1
                                }
                                className={buttonClass}
                            >
                                {tr("اول", "First")}
                            </button>

                            <button
                                type="button"
                                onClick={() =>
                                    changePage(
                                        query.pageNumber - 1,
                                    )
                                }
                                disabled={
                                    loading ||
                                    query.pageNumber <= 1
                                }
                                className={buttonClass}
                            >
                                {tr("قبلی", "Previous")}
                            </button>

                            <span className="px-2 text-sm tabular-nums">
                                {formatNumber(
                                    totalPages > 0
                                        ? query.pageNumber
                                        : 0,
                                )}
                                {" / "}
                                {formatNumber(totalPages)}
                            </span>

                            <button
                                type="button"
                                onClick={() =>
                                    changePage(
                                        query.pageNumber + 1,
                                    )
                                }
                                disabled={
                                    loading ||
                                    !data?.hasNext
                                }
                                className={buttonClass}
                            >
                                {tr("بعدی", "Next")}
                            </button>

                            <button
                                type="button"
                                onClick={() =>
                                    changePage(totalPages)
                                }
                                disabled={
                                    loading ||
                                    totalPages === 0 ||
                                    query.pageNumber >= totalPages
                                }
                                className={buttonClass}
                            >
                                {tr("آخر", "Last")}
                            </button>
                        </div>
                    </div>
                </div>
            )}

            {historyCompany && (            
               <PerformanceHistory               
                  key={`${mode}-${historyCompany.companyId}-${historyCompany.view}`}
                  mode={mode}
                  companyId={historyCompany.companyId}                                
                  symbol={historyCompany.symbol}                                
                  view={historyCompany.view}                                
                  onClose={() => setHistoryCompany(null)}/>                  
                               )                               
            }
            {analysisCompany && (            
               <PerformanceAnalysis                
                    mode={mode}
                    symbol={analysisCompany.symbol}
                    snapshot={analysisCompany.snapshot}
                    onClose={() => setAnalysisCompany(null)}/>                                 
                                )
                                
            }
            {/* Metric explanation */}

            <div className="rounded-lg border bg-muted/20 p-4 text-xs leading-6 text-muted-foreground">
                <p>
                    {isPortfolio
                        ? tr(
                            "درصدهای عملکرد بیانگر تغییر ارزش پرتفوی هستند و الزاماً معادل بازده سرمایه‌گذاری نیستند.",
                            "Performance percentages represent changes in portfolio value, not necessarily investment returns.",
                        )
                        : tr(
                            "عملکرد سه‌ماهه، شش‌ماهه و از ابتدای سال مالی بر اساس مقایسه فروش تجمیعی با دوره مشابه سال قبل محاسبه می‌شود.",
                            "Three-month, six-month and fiscal YTD growth compare cumulative sales with the equivalent prior-year periods.",
                        )}
                </p>

                <p>
                    {tr(
                        "علامت — نشان‌دهنده اطلاعات ناموجود یا غیرقابل محاسبه است.",
                        "A dash indicates unavailable or non-calculable data.",
                    )}
                </p>
            </div>
        </div>
    );
}