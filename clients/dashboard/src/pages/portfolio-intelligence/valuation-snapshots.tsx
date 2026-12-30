import { useAuth } from "@/auth/use-auth";
import { useEffect, useRef, useState } from "react";
import { CompanyLookup } from "@/components/market-intelligence/company-lookup";
import type { ComponentProps } from "react";
import { useTranslation } from "react-i18next";
import { LockKeyhole } from "lucide-react";
import {
    getPortfolioValuationSnapshots,
    getPortfolioByDisclosureId,
} from "@/api/market-intelligence";

import type {
    PortfolioValuationItem,
    PortfolioValuationResponse,
    PortfolioReport,
} from "@/api/market-intelligence";

import { PortfolioReportDialog } from
    "@/components/market-intelligence/portfolio-report-dialog";

const PAGE_SIZE = 20;
const REFRESH_INTERVAL_MS = 60_000;

type PortfolioValuationSnapshotsPageProps = {
    mode?: "portfolio" | "fund";
};

export default function PortfolioValuationSnapshotsPage({
    mode = "portfolio",
}: PortfolioValuationSnapshotsPageProps) {
    const { t: tMarket, i18n } =
        useTranslation("marketIntelligence");
    const { user } = useAuth();
    const isAdmin = user?.isAdmin === true;
    const isPersian = (i18n.resolvedLanguage ?? i18n.language)
        .toLowerCase()
        .startsWith("fa");

    const locale = isPersian ? "fa-IR" : "en-US";
    const direction = isPersian ? "rtl" : "ltr";
    
    const [search, setSearch] = useState("");

    const [selectedCompany, setSelectedCompany] =
    useState<ComponentProps<typeof CompanyLookup>["value"]>(null);

    const [pageNumber, setPageNumber] = useState(1);
    const [sortBy, setSortBy] = useState("DISCOUNT");
    const [sortDir, setSortDir] =
        useState<"asc" | "desc">("desc");

    const [refreshVersion, setRefreshVersion] = useState(0);

    const [data, setData] = useState<PortfolioValuationResponse | null>(null);
    const previousPricesRef = useRef<Map<number, number>>(new Map());
    const [priceChanges, setPriceChanges] = useState<Record<number, "up" | "down">>({});
    const previousPortfolioValuesRef = useRef<Map<number, number>>(new Map());
    const [portfolioChanges, setPortfolioChanges] = useState<Record<number, "up" | "down">>({});
    const [loading, setLoading] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const [selectedReport, setSelectedReport] = useState<PortfolioReport | null>(null);
    const [selectedCompanyName, setSelectedCompanyName] = useState("");
    const [selectedCompanySymbol, setSelectedCompanySymbol] = useState("");
    const [detailsLoadingId, setDetailsLoadingId] = useState<string | null>(null);
    const [detailsError, setDetailsError] = useState<string | null>(null);
    const detailRequestId = useRef(0);
    const [isPortfolioSwitching, setIsPortfolioSwitching] = useState(false);

    const formatNumber = (
        value: number | null | undefined,
        decimals = 0,
    ): string => {
        if (value == null) return "—";

        return value.toLocaleString(locale, {
            minimumFractionDigits: decimals,
            maximumFractionDigits: decimals,
        });
    };
    const formatCalculatedAt = (value: string | null | undefined,    
         ): string => {
                        if (!value) return "—";

    const date = new Date(value);
    if (Number.isNaN(date.getTime())) return "—";
    return new Intl.DateTimeFormat(locale, {
    calendar: "persian",
        timeZone: "Asia/Tehran",
        year: "numeric",
        month: "2-digit",
        day: "2-digit",
        hour: "2-digit",
        minute: "2-digit",
        hourCycle: "h23",
       }).format(date).replace(/\s*AP\b/g, "").trim();
    };
    // Refresh automatically every 60 seconds.
    useEffect(() => {
        const timer = window.setInterval(() => {
            setRefreshVersion(value => value + 1);
        }, REFRESH_INTERVAL_MS);

        return () => window.clearInterval(timer);
    }, []);
    //
    // Read persisted PortfolioValuationSnapshots.
    useEffect(() => {
    if (!data) return;

    const changes: Record<number, "up" | "down"> = {};

    for (const item of data.items ?? []) {
        if (
            item.isLocked ||
            item.currentPortfolioValue == null
        ) {
            continue;
        }

        const previousValue =
            previousPortfolioValuesRef.current.get(item.companyId);

        const currentValue = item.currentPortfolioValue;

        if (previousValue !== undefined) {
            if (currentValue > previousValue) {
                changes[item.companyId] = "up";
            } else if (currentValue < previousValue) {
                changes[item.companyId] = "down";
            }
        }

        previousPortfolioValuesRef.current.set(
            item.companyId,
            currentValue,
        );
    }

    setPortfolioChanges(changes);

    if (Object.keys(changes).length === 0) {
        return;
    }

    const timeoutId = window.setTimeout(() => {
        setPortfolioChanges({});
    }, 1000);

    return () => window.clearTimeout(timeoutId);
}, [data]);

// Read persisted PortfolioValuationSnapshots.
useEffect(() => {
    let active = true;

    setLoading(true);
    setError(null);

    getPortfolioValuationSnapshots({
        mode,
        search,
        pageNumber,
        pageSize: PAGE_SIZE,
        sortBy,
        sortDir,
    })
        .then(result => {
            if (active) {
                setData(result);
            }
        })
        .catch((err: unknown) => {
            if (active) {
                setError(
                    err instanceof Error
                        ? err.message
                        : "LOAD_ERROR",
                );
            }
        })
        .finally(() => {
            if (active) {
                setLoading(false);
            }
        });

    return () => {
        active = false;
    };
}, [mode, search, pageNumber, sortBy, sortDir, refreshVersion]);

const totalCount = data?.totalCount ?? 0;
    const totalPages = Math.max(
        1,
        Math.ceil(totalCount / PAGE_SIZE),
    );
    const items = data?.items ?? [];
    const openDetails = async (
        item: PortfolioValuationItem,
    ) => {
        const requestId = ++detailRequestId.current;

        setDetailsLoadingId(item.disclosureId);
        setDetailsError(null);
        setSelectedReport(null);

        try {
            const report = await getPortfolioByDisclosureId(                
                item.disclosureId,                
                true,                
                mode === "fund" ? item.companyId : undefined,);

            if (requestId !== detailRequestId.current) {
                return;
            }

            if (!report) {
                setDetailsError("NOT_FOUND");
                return;
            }

            setSelectedCompanyName(
                item.companyName ?? item.symbol ?? "",
            );
            setSelectedCompanySymbol(item.symbol ?? "");
            setSelectedReport(report);
        } catch {
            if (requestId === detailRequestId.current) {
                setDetailsError("DETAILS_ERROR");
            }
        } finally {
            if (requestId === detailRequestId.current) {
                setDetailsLoadingId(null);
            }
        }
    };
    //
    const handlePortfolioSelection = async (
    companyId: number,
) => {
    if (
        !selectedReport ||
        isPortfolioSwitching ||
        companyId === selectedReport.parentCompanyId
    ) {
        return;
    }

    const selectedPortfolio =
        (selectedReport.relatedPortfolios ?? []).find(
            (item) => item.companyId === companyId,
        );

    if (!selectedPortfolio) {
        return;
    }

    const requestId = ++detailRequestId.current;

    setIsPortfolioSwitching(true);
    setDetailsError(null);

    try {
        const report = await getPortfolioByDisclosureId(
            selectedReport.disclosureId,
            false,
            companyId,
        );

        if (requestId !== detailRequestId.current) {
            return;
        }

        if (!report) {
            setDetailsError("NOT_FOUND");
            return;
        }

        setSelectedCompanyName(
            selectedPortfolio.companyName,
        );

        setSelectedCompanySymbol(
            selectedPortfolio.symbol,
        );

        setSelectedReport(report);
    } catch {
        if (requestId === detailRequestId.current) {
            setDetailsError("DETAILS_ERROR");
        }
    } finally {
        if (requestId === detailRequestId.current) {
            setIsPortfolioSwitching(false);
        }
    }
};

    useEffect(() => { if (!data) return;

    const changes: Record<number, "up" | "down"> = {};

    for (const item of data.items ?? []) {
        if (
            item.isLocked ||
            item.currentSharePrice == null
        ) {
            continue;
        }

        const previousPrice =
            previousPricesRef.current.get(item.companyId);

        const currentPrice = item.currentSharePrice;

        if (previousPrice !== undefined) {
            if (currentPrice > previousPrice) {
                changes[item.companyId] = "up";
            } else if (currentPrice < previousPrice) {
                changes[item.companyId] = "down";
            }
        }

        previousPricesRef.current.set(
            item.companyId,
            currentPrice,
        );
    }

    setPriceChanges(changes);

    if (Object.keys(changes).length === 0) {
        return;
    }

    const timeoutId = window.setTimeout(() => {
        setPriceChanges({});
    }, 1000);

    return () => window.clearTimeout(timeoutId);
    }, [data]);
    //
    //

    return (
        <div className="space-y-6 px-0 py-6" dir={direction}>
            <div className="flex flex-wrap items-start justify-between gap-4">
                <div>
                    <h1 className="text-2xl font-bold">
                        {tMarket("portfolioValuation.title")}
                    </h1>

                    <p className="mt-2 text-muted-foreground">
                        {tMarket(mode === "fund"                        
                           ? "portfolioValuation.fundDescription"                           
                           : "portfolioValuation.description")}
                    </p>
                </div>

                <div className="flex flex-wrap gap-2">
                    <button
                        type="button"
                        className="rounded-md border px-4 py-2 text-sm hover:bg-muted disabled:opacity-50"
                        onClick={() => {
                            setRefreshVersion(value => value + 1);
                        }}
                        disabled={loading}
                    >
                        {isPersian ? "به‌روزرسانی" : "Refresh"}
                    </button>                    
                </div>
            </div>

            <div className="rounded-lg border bg-card p-4">
                <form
                    className="flex flex-wrap items-end gap-3"
                    
                >                    
                <div className="min-w-56 flex-1">                
                   <label className="mb-2 block text-sm">                   
                      {tMarket("portfolioValuation.searchLabel")}                      
                   </label>                   
                   <CompanyLookup                   
                       mode={mode}                       
                       value={selectedCompany}                       
                       onChange={(company) => {                       
                                                setSelectedCompany(company);                                                
                                                setPageNumber(1);                                                
                                                setSearch(company?.symbol ?? "");                                                
                                              }                                              
                                }                                
                       placeholder={tMarket("portfolioValuation.searchPlaceholder")}/>                       
                </div>
                <div>
                   <label className="mb-2 block text-sm">
                      {tMarket("portfolioValuation.sortLabel")}
                   </label>
                   <select
                            className="rounded-md border bg-background px-3 py-2 text-sm"
                            value={sortBy}
                            onChange={event => {
                                setSortBy(event.target.value);
                                setPageNumber(1);
                            }}
                        >
                            <option value="DISCOUNT">
                                {tMarket("portfolioValuation.sortOptions.discount")}
                            </option>
                            <option value="SYMBOL">
                                {tMarket("portfolioValuation.sortOptions.symbol")}
                            </option>
                            <option value="CURRENTPORTFOLIOVALUE">
                                {tMarket("portfolioValuation.sortOptions.portfolioValue")}
                            </option>
                            <option value="CURRENTPORTFOLIOVALUEPERSHARE">
                                {tMarket("portfolioValuation.sortOptions.valuePerShare")}
                            </option>
                            <option value="CURRENTSHAREPRICE">
                                {tMarket("portfolioValuation.sortOptions.sharePrice")}
                            </option>
                   </select>
                </div>

                <div>
                   <label className="mb-2 block text-sm">
                       {tMarket("portfolioValuation.sortDirection")}
                   </label>
                   <select
                            className="rounded-md border bg-background px-3 py-2 text-sm"
                            value={sortDir}
                            onChange={event => {
                                setSortDir(
                                    event.target.value as "asc" | "desc",
                                );
                                setPageNumber(1);
                            }}
                        >
                            <option value="desc">
                                {tMarket("portfolioValuation.descending")}
                            </option>
                            <option value="asc">
                                {tMarket("portfolioValuation.ascending")}
                            </option>
                   </select>
                </div>
                </form>
            </div>
            {error && (
                <div
                    role="alert"
                    className="rounded-md border border-destructive p-4 text-sm text-destructive"
                >
                    {tMarket("portfolioValuation.loadError")}
                    <pre className="mt-2 whitespace-pre-wrap break-all text-xs" dir="ltr">
                        {error}
                    </pre>
                </div>
            )}

            {detailsError && (
                <div
                    role="alert"
                    className="rounded-md border border-destructive p-4 text-sm text-destructive"
                >
                    {tMarket(
                        detailsError === "NOT_FOUND"
                            ? "portfolioValuation.detailsNotFound"
                            : "portfolioValuation.detailsError",
                    )}
                </div>
            )}

            <div className="overflow-hidden rounded-lg border bg-card">
                <div className="flex items-center justify-between border-b p-4">
                    <h2 className="font-semibold">
                        {tMarket(                        
                           mode === "fund"                           
                              ? "portfolioValuation.fundResultsTitle"                              
                              : "portfolioValuation.resultsTitle")}
                    </h2>
                    <span className="text-sm text-muted-foreground">
                        {tMarket("portfolioValuation.totalCount")}
                        {": "}
                        {formatNumber(totalCount)}
                    </span>
                </div>

                <div className="overflow-x-auto">
                    <table className="w-full min-w-[1100px] text-start text-sm">
                        <thead className="bg-muted/50">
                            <tr className="border-b">
                                <th className="p-3 text-start">
                                    {tMarket("portfolioValuation.columns.symbol")}
                                </th>
                                <th className="p-3 text-start">
                                    {tMarket("portfolioValuation.columns.period")}
                                </th>
                                <th className="p-3 text-start">
                                    {tMarket("portfolioValuation.columns.portfolioValue")}
                                </th>
                                <th className="p-3 text-start">
                                    {tMarket("portfolioValuation.columns.valuePerShare")}
                                </th>
                                <th className="p-3 text-start">
                                    {tMarket("portfolioValuation.columns.sharePrice")}
                                </th>                                
                                                             
                                <th className="p-3">                                
                                    {tMarket("portfolioValuation.columns.scale")}
                                </th>
                                {isAdmin && (   
                                   <th className="p-3 text-start">
                                       {tMarket("portfolioValuation.columns.coverage")}
                                   </th>)
                                }
                                <th className="p-3 text-start">
                                    {tMarket("portfolioValuation.columns.details")}
                                </th>
                            </tr>
                        </thead>

                        <tbody>
                            {items.map(item => {
                                const priceToPortfolioValuePercent =
                                   item.discountToPortfolioValuePercent == null
                                     ? null
                                     : 100 - item.discountToPortfolioValuePercent;

                                const complete =
                                    item.pricedListedPositionCount ===
                                    item.listedPositionCount;
                                const lockedValue = (
                                     <span className="inline-flex items-center gap-1.5 text-muted-foreground">
                                         <LockKeyhole
                                             className="size-3.5"
                                             aria-hidden="true"
                                         />
                                         <span>••••</span>
                                     </span>
);
                                return (
                                    <tr  key={item.companyId}                                    
                                         className={                                          
                                           !item.isLocked &&                                         
                                           formatCalculatedAt(item.calculatedAt).slice(0, 10) !==                                            
                                             item.currentSharePriceTradeDate?.replace(/\d/g, d => Number(d).toLocaleString(locale))                                             
                                                ? "border-b bg-red-50 hover:bg-red-50"                                                
                                                : "border-b hover:bg-muted/30"}>
                                        <td className="p-3">
                                            <div className="flex items-center gap-1.5 font-semibold">
                                               {item.isLocked && (
                                               <LockKeyhole className="size-3.5 text-amber-500"
                                                            aria-hidden="true"
                                               />
                                               )}
                                               <span>{item.symbol ?? "—"}</span>
                                            </div>
                                            <div className="mt-1 text-xs text-muted-foreground">
                                                {item.companyName}
                                            </div>
                                        </td>
                                        <td className="p-3">
                                            {item.periodEndDate?.replace(/\d/g, d =>                                            
                                            Number(d).toLocaleString(locale))}
                                        </td>
                                       <td className={[                                       
                                          "p-3 tabular-nums",                                          
                                          "transition-colors ease-out",                                          
                                          portfolioChanges[item.companyId] ? "duration-700" : "duration-[3000ms]",                                          
                                          "motion-reduce:transition-none",
                                          !item.isLocked && portfolioChanges[item.companyId] === "up"                                          
                                             ? "bg-emerald-500/20"                                             
                                             : !item.isLocked && portfolioChanges[item.companyId] === "down"                                            
                                                 ? "bg-rose-500/20"                                                 
                                                 : "",    ].join(" ")}>                                                 
                                          {item.isLocked                                          
                                              ? lockedValue                                              
                                              : (<>                                              
                                                  {formatNumber(item.currentPortfolioValue)}                                                  
                                                  {item.calculatedAt && (
                                                    <div className="mt-1 text-xs text-muted-foreground whitespace-nowrap text-start">                                                    
                                                        <span dir="ltr">                                                        
                                                           {formatCalculatedAt(item.calculatedAt)}                                                           
                                                        </span>                                                        
                                                    </div>)}
                                                 </>                                                 
                                                 )                                                 
                                          }                                            
                                        </td>
                                        <td className="p-3 tabular-nums">
                                            {item.isLocked                                            
                                               ? lockedValue                                               
                                               : formatNumber(item.currentPortfolioValuePerShare)}
                                        </td>
                                        <td className={["p-3 tabular-nums",                                        
                                                        "transition-colors ease-out",
                                                        portfolioChanges[item.companyId] ? "duration-700" : "duration-[3000ms]",
                                                        "motion-reduce:transition-none",
                                                        !item.isLocked && priceChanges[item.companyId] === "up"
                                                            ? "bg-emerald-500/20"
                                                            : !item.isLocked && priceChanges[item.companyId] === "down"
                                                              ? "bg-rose-500/20"
                                                              : "",].join(" ")}>
                                                 {item.isLocked                                                  
                                                    ? (lockedValue)                                                     
                                                    : (<>
                                                         {formatNumber(item.currentSharePrice)}
                                                         <div className="mt-1 text-xs text-muted-foreground">
                                                             {item.currentSharePriceTradeDate?.replace(/\d/g, d =>                                                             
                                                                Number(d).toLocaleString(locale))}
                                                         </div>
                                                         </>
                                                      )                                                      
                                                 }
                                        </td>
                                        <td className="p-3">                                        
                                            {item.isLocked                                             
                                                ? (lockedValue)                                        
                                                : priceToPortfolioValuePercent == null                                                            
                                                    ? ("—")                                                                
                                                    : ( <span className=                                                               
                                                           {priceToPortfolioValuePercent < 100                                                               
                                                               ? "font-semibold text-emerald-600"                                                                   
                                                               : priceToPortfolioValuePercent > 100                                                                   
                                                                    ? "font-semibold text-rose-600"                                                                       
                                                                    : "font-semibold"                                                                             
                                                           }                                                           
                                                        >
                                                           {formatNumber(priceToPortfolioValuePercent, 2)}%
                                                        </span>
                                                      )}
                                        </td>
                                        {isAdmin &&                                         
                                           (<td className="p-3">                                           
                                               {item.isLocked                                                
                                                  ? (lockedValue)                                                  
                                                  : (<> {formatNumber(item.pricedListedPositionCount)}
                                               {" / "}
                                               {formatNumber(item.listedPositionCount)}
                                               {!complete && (<div className="text-xs text-amber-600">
                                                                {tMarket("portfolioValuation.incompletePricing")}
                                                              </div>)}                                                              
                                               </>                                               
                                           )}
                                            </td>)}
                                        <td className="p-3">
                                            <button
                                                type="button"
                                                className="rounded-md border px-3 py-1.5 text-xs hover:bg-muted disabled:opacity-50"
                                                disabled={item.isLocked || detailsLoadingId !== null}
                                                onClick={() =>
                                                    void openDetails(item)
                                                }
                                            >
                                                {detailsLoadingId ===
                                                item.disclosureId
                                                    ? tMarket(
                                                        "portfolioValuation.loadingDetails",
                                                    )
                                                    : tMarket(
                                                        "portfolioValuation.viewPortfolio",
                                                    )}
                                            </button>
                                        </td>
                                    </tr>
                                );
                            })}

                            {items.length === 0 && (
                                <tr>
                                    <td
                                        colSpan={isAdmin ? 8 : 7}
                                        className="p-8 text-center text-muted-foreground"
                                    >
                                        {loading
                                            ? tMarket("portfolioValuation.loading")
                                            : tMarket("portfolioValuation.empty")}
                                    </td>
                                </tr>
                            )}
                        </tbody>
                    </table>
                </div>

                <div className="flex flex-wrap items-center justify-between gap-3 p-4">
                   <div className="flex gap-2">
                         <button
                             type="button"
                             className="rounded-md border px-4 py-2 text-sm disabled:opacity-40"
                             disabled={pageNumber <= 1 || loading}
                             onClick={() => setPageNumber(1)}
                         >
                             {tMarket("portfolioValuation.first")}
                         </button>

                         <button
                             type="button"
                             className="rounded-md border px-4 py-2 text-sm disabled:opacity-40"
                             disabled={pageNumber <= 1 || loading}
                             onClick={() => setPageNumber(p => Math.max(1, p - 1))}
                         >
                             {tMarket("portfolioValuation.previous")}
                         </button>
                         <span className="mt-3 text-sm text-muted-foreground">
                             {tMarket("portfolioValuation.pageStatus", {
                                 page: formatNumber(pageNumber),
                                 total: formatNumber(totalPages),
                             })}
                         </span>
                         <button
                             type="button"
                             className="rounded-md border px-4 py-2 text-sm disabled:opacity-40"
                             disabled={pageNumber >= totalPages || loading}
                             onClick={() => setPageNumber(p => Math.min(totalPages, p + 1))}
                         >
                             {tMarket("portfolioValuation.next")}
                         </button>

                         <button
                             type="button"
                             className="rounded-md border px-4 py-2 text-sm disabled:opacity-40"
                             disabled={pageNumber >= totalPages || loading}
                             onClick={() => setPageNumber(totalPages)}
                         >
                             {tMarket("portfolioValuation.last")}
                         </button>
                    </div>
                </div>
            </div>

            <p className="text-xs text-muted-foreground">
                {tMarket("portfolioValuation.disclaimer")}
            </p>

            <PortfolioReportDialog
                open={selectedReport !== null}
                report={selectedReport}
                parentCompanyName={selectedCompanyName}
                parentCompanySymbol={selectedCompanySymbol}
                isPortfolioSwitching={isPortfolioSwitching}
                onSelectPortfolio={(companyId) =>
                    void handlePortfolioSelection(companyId)
                }
                onClose={() => {
                    detailRequestId.current += 1;
                    setSelectedReport(null);
                    setDetailsLoadingId(null);
                    setIsPortfolioSwitching(false);
                }}
             />
        </div>
    );
}
