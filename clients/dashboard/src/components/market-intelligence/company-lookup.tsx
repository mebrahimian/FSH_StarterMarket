import { useEffect, useMemo, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";

import {
    getCompanyProfiles,
    type CompanyProfile,
} from "@/api/market-intelligence";

import { cn } from "@/lib/cn";

export type CompanyLookupMode =
    | "all"
    | "stock"
    | "portfolio"
    | "fund";

export type CompanyLookupProps = {
    mode?: CompanyLookupMode;
    value?: CompanyProfile | null;
    onChange: (company: CompanyProfile | null) => void;

    filter?: (company: CompanyProfile) => boolean;

    placeholder?: string;
    disabled?: boolean;
    className?: string;

    direction?: "up" | "down";
    minSearchLength?: number;
    maxResults?: number;
};

const normalizeForSearch = (value: string) =>
    value
        .trim()
        .replace(/ي/g, "ی")
        .replace(/ك/g, "ک")
        .replace(/\u200c/g, "")
        .replace(/\s+/g, "")
        .toLowerCase();

function matchesMode(
    company: CompanyProfile,
    mode: CompanyLookupMode,
): boolean {
    const isFund = Number(company.yVal) === 305;

    switch (mode) {
        case "fund":
            return isFund;

        case "portfolio":
            return (
                !isFund &&
                company.monthlyReportingType === 2
            );

        case "stock":
            return !isFund;

        default:
            return true;
    }
}

export function CompanyLookup({
    mode = "all",
    value = null,
    onChange,
    filter,
    placeholder,
    disabled = false,
    className,
    direction = "down",
    minSearchLength = 2,
    maxResults = 20,
 }: CompanyLookupProps)  
 {
    const { t, i18n } = useTranslation("marketIntelligence",);

    const [search, setSearch] = useState(value?.symbol ?? "",);

    const [debouncedSearch, setDebouncedSearch] =
        useState(search);

    const [isOpen, setIsOpen] = useState(false);

    const {
        data: companyProfiles = [],
        isLoading,
        isError,
    } = useQuery<CompanyProfile[]>({
        queryKey: [
            "market-intelligence",
            "company-profiles",
        ],
        queryFn: getCompanyProfiles,
    });

    useEffect(() => {
        if (value) {
            setSearch(value.symbol);
            setIsOpen(false);
        }
    }, [value]);

    useEffect(() => {
        const timer = window.setTimeout(() => {
            setDebouncedSearch(search);
        }, 300);

        return () => window.clearTimeout(timer);
    }, [search]);

    const searchText =
        normalizeForSearch(debouncedSearch);

    const isDebouncing =
        normalizeForSearch(search) !== searchText;

    const matchingCompanies = useMemo(() => {
        if (searchText.length < minSearchLength) {
            return [];
        }

        return companyProfiles
            .filter((company) => {
                if (!matchesMode(company, mode)) {
                    return false;
                }

                if (filter && !filter(company)) {
                    return false;
                }

                const symbol = normalizeForSearch(
                    company.normalizedSymbol ??
                    company.symbol,
                );

                const name = normalizeForSearch(
                    company.normalizedName ??
                    company.companyName ??
                    "",
                );

                return (
                    symbol.includes(searchText) ||
                    name.includes(searchText)
                );
            })
            .sort((a, b) => {
                const aSymbol = normalizeForSearch(
                    a.normalizedSymbol ?? a.symbol,
                );

                const bSymbol = normalizeForSearch(
                    b.normalizedSymbol ?? b.symbol,
                );

                const aExact = aSymbol === searchText;
                const bExact = bSymbol === searchText;

                if (aExact !== bExact) {
                    return aExact ? -1 : 1;
                }

                const aStarts =
                    aSymbol.startsWith(searchText);

                const bStarts =
                    bSymbol.startsWith(searchText);

                if (aStarts !== bStarts) {
                    return aStarts ? -1 : 1;
                }

                return a.symbol.localeCompare(
                    b.symbol,
                    "fa",
                );
            })
            .slice(0, maxResults);
    }, [
        companyProfiles,
        searchText,
        mode,
        filter,
        minSearchLength,
        maxResults,
    ]);

    return (
        <div
            dir={i18n.dir()}
            className={cn(
                "relative min-w-0 w-full",
                className,
            )}
        >
            <input
                type="text"
                value={search}
                disabled={disabled}
                placeholder={
                    isLoading
                        ? t("companyLookup.loading")
                        : placeholder ??
                          t("companyLookup.placeholder")
                }
                aria-label={
                    placeholder ??
                    t("companyLookup.placeholder")
                }
                autoComplete="off"
                onFocus={() => setIsOpen(true)}
                onBlur={() => setIsOpen(false)}
                onKeyDown={(event) => {
                    if (event.key === "Escape") {
                        setIsOpen(false);
                    }

                    if (
                        event.key === "Enter" &&
                        isOpen &&
                        !isDebouncing &&
                        matchingCompanies.length > 0
                    ) {
                        event.preventDefault();

                        const company =
                            matchingCompanies[0];

                        setSearch(company.symbol);
                        setIsOpen(false);
                        onChange(company);
                    }
                }}
                onChange={(event) => {
                    setSearch(event.target.value);

                    if (value !== null) {
                        onChange(null);
                    }

                    setIsOpen(true);
                }}
                className={cn(
                    "h-8 w-full rounded-lg border",
                    "border-[var(--color-border)]",
                    "bg-[var(--color-background)]",
                    "text-[var(--color-foreground)]",
                    "px-3 text-start text-sm",
                    "outline-none transition",
                    "focus:border-[var(--color-ring)]",
                    "disabled:opacity-50",
                )}
            />

            {isOpen &&
                !disabled &&
                !isLoading &&
                !isError &&
                !isDebouncing &&
                searchText.length >= minSearchLength && (
                    <div className={cn(                    
                        "absolute z-50 max-h-72 w-full overflow-y-auto rounded-lg",                        
                        "border border-blue-900 bg-blue-100 text-red-950 shadow-xl",                        
                        direction === "up"                        
                            ? "bottom-full mb-1"                            
                            : "top-full mt-1",)}>
                        {matchingCompanies.length === 0 &&                         
                            (<div className={cn(                            
                                    "px-3 py-2 text-sm",
                                    "text-[var(--color-muted-foreground)]",)}>
                                {t("companyLookup.noResults")}
                             </div>)                         
                        }

                        {matchingCompanies.map(
                            (company) => (
                                <button
                                    key={company.instrumentId}
                                    type="button"
                                    className={cn(
                                        "flex w-full items-center",
                                        "justify-between gap-3",
                                        "border-b px-3 py-2",
                                        "text-start text-sm",
                                        "border-[var(--color-border)]",
                                        "hover:bg-[var(--color-muted)]",
                                        "last:border-0",
                                    )}
                                    onMouseDown={(event) =>
                                        event.preventDefault()
                                    }
                                    onClick={() => {
                                        setSearch(
                                            company.symbol,
                                        );

                                        setIsOpen(false);
                                        onChange(company);
                                    }}
                                >
                                    <span className="shrink-0 font-semibold">
                                        {company.symbol}
                                    </span>

                                    <span
                                        className={cn(
                                            "truncate text-xs",
                                            "text-[var(--color-muted-foreground)]",
                                        )}
                                    >
                                        {company.companyName ?? ""}
                                    </span>
                                </button>
                            ),
                        )}
                    </div>
                )}

            {isError && (
                <div className="mt-1 text-xs text-red-600">
                    {t("companyLookup.loadError")}
                </div>
            )}
        </div>
    );
}