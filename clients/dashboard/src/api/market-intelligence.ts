import { apiFetch } from "@/lib/api-client";

export type PagedResponse<T> = {
  items: T[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNext: boolean;
    hasPrevious: boolean;
};
export type MatchPortfolioCompanyInput = {
    rawCompanyName: string;
    fSortName: string;
    isListed: boolean;
    companyId: number;
};
export type DisclosureParseStatus =
  | "Pending"
  | "Success"
  | "Failed"
  | "NoData"
  | "Skipped";

export type DisclosureSortBy =
  | "tracingNo"
  | "symbol"
  | "companyName"
  | "publishDateTime"
    | "sentDateTime"
    | "salesParsedAt";
export type CodalMissingPeriod = {
    periodEndDate: string;
    publishDate: string | null;
};

export type CodalSymbolCoverageGap = {
    symbol: string;
    availableMonths: number;
    missingMonths: number;
    oldestAvailablePeriod: string | null;
    newestAvailablePeriod: string | null;
    missingPeriods: string[];
    missingPeriodDetails: CodalMissingPeriod[];
};
export type CodalDataQualityReport = {
    historyCoverage: {           
        windowEndPeriod: string | null;
        gaps: CodalSymbolCoverageGap[];
    };    
};
export type DisclosureDto = {
  id: string;
  tracingNo: number;
  symbol: string;
  companyName: string;
  title: string;
  letterCode: string;
  sentDateTimeRaw?: string | null;
  publishDateTimeRaw?: string | null;
  sentDateTime?: string | null;
  publishDateTime?: string | null;
  hasHtml: boolean;
  isEstimate: boolean;
  url: string;
  hasExcel: boolean;
  hasPdf: boolean;
  hasXbrl: boolean;
  hasAttachment: boolean;
  attachmentUrl?: string | null;
  pdfUrl?: string | null;
  excelUrl?: string | null;
  xbrlUrl?: string | null;
  tedanUrl?: string | null;
  let?: number | null;
  rt?: number | null;
  ct?: number | null;
  ft?: number | null;
  reportingTypeCode?: number | null;
  salesParseStatus: DisclosureParseStatus;
  salesParsedAt?: string | null;
  hasPortfolio: boolean;
  hasSales: boolean;
};

export type CodalIncrementalSchedule = {
    startHour: number;
    morningEndHour: number;
    endHour: number;
    busyPeriodEndDay: number;
    busyMorningMinutes: number;
    busyAfternoonMinutes: number;
    normalMorningMinutes: number;
    normalAfternoonMinutes: number;
    thursdayBusyMorningMinutes: number;
    thursdayBusyAfternoonMinutes: number;
    thursdayNormalMorningMinutes: number;
    thursdayNormalAfternoonMinutes: number;
    fridayMinutes: number;
};
export type SearchDisclosuresParams = {
  search?: string;
    let?: number | null;
    lets?: readonly number[];
    includeNullLet?: boolean;
  rt?: number | null;
  reportingTypeCode?: number | null;
  salesParseStatus?: DisclosureParseStatus | null;
  pageNumber?: number;
  pageSize?: number;
  sortBy?: DisclosureSortBy;
    sortDir?: "asc" | "desc";
};

export const PortfolioAssetType = {
    Unknown: 0,
    FundUnit: 1,
    Bond: 2,
    BankDeposit: 3,
    Commodity: 4,
    Derivative: 5,
    Other: 6,
} as const;


export type PortfolioPosition = {
    id: string;
    rowSequence: number;
    childCompanyId: number | null;
    rawCompanyName: string;
    fSortName: string;
    isListed: boolean;
    assetType: number | null;
    symbol: string | null;
    companyName: string | null;
    capital: number | null;
    nominalValue: number | null;
    beginningQuantity: number | null;
    beginningCost: number | null;
    beginningMarketValue: number | null;
    changeQuantity: number | null;
    changeCost: number | null;
    changeMarketValue: number | null;
    ownershipPercent: number | null;
    endingQuantity: number | null;
    endingCost: number | null;
    endingMarketValue: number | null;
    endingNetSaleValue: number | null;
    endingCostPerShare: number | null;
    endingMarketPrice: number | null;
    increaseDecrease: number | null;
    notes: string | null;
    currentPrice: number | null;
    currentValue: number | null;
    currentPriceTradeDate: string | null;
    usesCurrentMarketPrice: boolean;
};
export const PortfolioSourceType = {
    None: 0,
    MonthlyActivity: 1,
    FinancialStatement: 2,
    FundPortfolio: 3,
} as const;

export type PortfolioSourceType = (typeof PortfolioSourceType)[keyof typeof PortfolioSourceType];

export const PortfolioAuditStatus = {
    None: 0,
    Unaudited: 1,
    Audited: 2,
} as const;

export type PortfolioAuditStatus =
    (typeof PortfolioAuditStatus)[keyof typeof PortfolioAuditStatus];

export type PortfolioNavigationTarget = {
    sourceType: PortfolioSourceType;
    auditStatus: PortfolioAuditStatus;
    disclosureId: string;
    periodEndDate: string;
};
export type RelatedPortfolio = {
    companyId: number;
    symbol: string;
    companyName: string;
};
export type PortfolioReport = {
    disclosureId: string;
    tracingNo: number;
    parentCompanyId: number;
    periodEndDate: string;
    publishDateTime: string | null;
    currentSharePrice: number | null;
    currentSharePriceTradeDate: string | null;

    sourceType: PortfolioSourceType;
    auditStatus: PortfolioAuditStatus;

    previousDisclosureId: string | null;
    nextDisclosureId: string | null;

    navigationTargets: PortfolioNavigationTarget[];

    listedReportedMarketValue: number | null;
    unlistedReportedValue: number | null;

    isLatestPortfolio: boolean;    
    relatedPortfolios: RelatedPortfolio[];    
    currentListedValue: number | null;
    currentPortfolioValue: number | null;
    registeredCapital: number | null;
    currentPortfolioValuePerShare: number | null;

    positions: PortfolioPosition[];
};
export type BackgroundJobStatus = {
    jobCode: string;
    jobName: string;
    lastStartAt: string | null;
    lastEndAt: string | null;
    lastStatus: string;
    lastSuccessAt: string | null;
    lastFailedAt: string | null;
    lastDurationMs: number | null;
    lastProcessed: number | null;
    lastInserted: number | null;
    lastUpdated: number | null;
    lastError: string | null;
    updatedAt: string;
};

export async function getBackgroundJobStatuses() {
    return apiFetch<BackgroundJobStatus[]>(
        "/api/v1/marketintelligence/jobs/status",
    );
}
export function searchDisclosures(
  params: SearchDisclosuresParams = {},
): Promise<PagedResponse<DisclosureDto>> {
  const query = new URLSearchParams();

  if (params.search) {
    query.set("search", params.search);
  }

    if (params.let !== undefined && params.let !== null) {
        query.set("let", String(params.let));
    }

    if (params.lets?.length) {
        params.lets.forEach((letCode) => {
            query.append("lets", String(letCode));
        });
    }

    if (params.includeNullLet) {
        query.set("includeNullLet", "true");
    }

    if (params.rt !== undefined && params.rt !== null) {
        query.set("rt", String(params.rt));
    }

  if (
    params.reportingTypeCode !== undefined &&
    params.reportingTypeCode !== null
  ) {
    query.set(
      "reportingTypeCode",
      String(params.reportingTypeCode),
    );
  }

  if (params.salesParseStatus) {
    query.set(
      "salesParseStatus",
      params.salesParseStatus,
    );
  }

  query.set(
    "pageNumber",
    String(params.pageNumber ?? 1),
  );

  query.set(
    "pageSize",
    String(params.pageSize ?? 20),
  );

  if (params.sortBy) {
    query.set("sortBy", params.sortBy);
  }

  if (params.sortDir) {
    query.set("sortDir", params.sortDir);
  }

  return apiFetch<PagedResponse<DisclosureDto>>(
    `/api/v1/marketintelligence/disclosures?${query.toString()}`,
    );

}
export function getCodalDataQuality(
    coverageYears = 5,
): Promise<CodalDataQualityReport> {
    return apiFetch<CodalDataQualityReport>(
        `/api/v1/marketintelligence/codal/data-quality?coverageYears=${coverageYears}`,
        {
            timeoutMs: 120_000,
        },

    );
}
export function getCodalIncrementalSchedule(): Promise<CodalIncrementalSchedule> {
    return apiFetch<CodalIncrementalSchedule>(
        "/api/v1/marketintelligence/codal/incremental-schedule",
    );
}
export type CreateUnlistedPortfolioCompanyInput = {
    rawCompanyName: string;
    fSortName: string;
};
export type CodalOperationResponse = {
    jobId: string;
    message: string;
}
export function collectNewCodalDisclosures(): 
    Promise<CodalOperationResponse> {
    return apiFetch<CodalOperationResponse>(
        "/api/v1/marketintelligence/codal/incremental/Disclosures",
        {
            method: "POST",
        },
    );
}
export function collectDailyPriceIncremental():
    Promise<CodalOperationResponse> {
    return apiFetch<CodalOperationResponse>(
        "/api/v1/marketintelligence/tsetmc/incremental/DailyPrice",
        {
            method: "POST",
        },
    );
}

export type CodalJobStatus =
    | "Enqueued"
    | "Scheduled"
    | "Processing"
    | "Succeeded"
    | "Failed"
    | "Deleted"
    | "Unknown";

export type CodalJobStatusResponse = {
    jobId: string;
    status: CodalJobStatus;
    reason?: string | null;
    createdAt: string;
};
export type CompanyProfile = {
    companyId: number;
    symbol: string;
    normalizedSymbol: string | null;
    companyName: string | null;
    normalizedName:string | null;
    instrumentId: number;
    insCode: string | null;
    isin: string | null;
    isic: string | null;
    yVal: number | null;
    isFund: boolean;
    tradeDate: string | null;
    firstDailyPriceDate: string | null;
    lastDailyPriceRunAt: string | null;
    monthlyPeriodEndDate: string | null;
    monthlyReportingType: number | null;
    monthlyReportCountSince1398: number;
    monthlyPublishDateTime: string | null;
};
export function getCompanyProfiles(): Promise<CompanyProfile[]> {
    return apiFetch<CompanyProfile[]>(
        "/api/v1/marketintelligence/company-profiles",
    );
}
export function getCodalJobStatus(
    jobId: string,
): Promise<CodalJobStatusResponse> {
    return apiFetch<CodalJobStatusResponse>(
        `/api/v1/marketintelligence/codal/jobs/${encodeURIComponent(jobId)}/status`,
    );
}

export function collectCodalBackfill(): Promise<CodalOperationResponse> {
    return apiFetch<CodalOperationResponse>(
        "/api/v1/marketintelligence/codal/backfill",
        {
            method: "POST",
        },
    );
}

export function parsePendingCodalDisclosures(): Promise<CodalOperationResponse> {
    return apiFetch<CodalOperationResponse>(
        "/api/v1/marketintelligence/codal/parse-pending",
        {
            method: "POST",
        },
    );
}
export type CodalSymbolBackfillRequest = {
    symbol: string;
    fromDate: string;
    toDate: string;
};

export type CodalSymbolBackfillResponse = {
    jobId: string;
    message: string;
};

export function queueCodalSymbolBackfill(
    request: CodalSymbolBackfillRequest,
): Promise<CodalSymbolBackfillResponse> {
    return apiFetch<CodalSymbolBackfillResponse>(
        "/api/v1/marketintelligence/codal/symbol-backfill",
        {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
            },
            body: JSON.stringify(request),
        },
    );
}


export function collectCodalSymbolBackfill(
    request: CodalSymbolBackfillRequest,
): Promise<CodalOperationResponse> {
    return apiFetch<CodalOperationResponse>(
        "/api/v1/marketintelligence/codal/symbol-backfill",
        {
            method: "POST",
            body: JSON.stringify(request),
        },
    );
}
export type FiscalYearSalesRow = {
    periodEndDate: string;
    periodAmount: number | null;
    yearToDateAmount: number | null;
    previousYearToDateAmount: number | null;
    isMissing: boolean;
};


export type AssetIdentity = {
    companyId: number;
    portfolioHoldingAssetId: number | null;
    tsetmcInstrumentId: number | null;
    symbol: string;
    name: string | null;
    insCode: string | null;
    isin: string | null;
    isic: string | null;
    yVal: string | null;
};

export type DataQualityIssue = {
    symbol: string;
    yearEndDate: string | null;
    periodEndDate: string;
    publishDate: string | null;
    issueCode: string;
    previousValue: number | null;
    currentValue: number | null;
    asset?: AssetIdentity | null;
};

export type FiscalYearSales = {
    symbol: string;
    yearEndDate: string;
    previousYearEndDate: string | null;
    nextYearEndDate: string | null;
    rows: FiscalYearSalesRow[];
};
export type MatchedPortfolioCompany = {
    rawCompanyName: string;
    fSortName: string;
    isListed: boolean;
    companyId: number;
    symbol: string | null;
    companyName: string | null;
    occurrenceCount: number;
    parentSymbolCount: number;
    firstPeriod: string;
    lastPeriod: string;
    hasAlias: boolean;
};

export type UnmatchPortfolioCompanyInput = {
    fSortName: string;
    isListed: boolean;
    companyId: number;
};

export type DisclosureStats = {
    persianDate: string;
    dailyCount: number;
    monthlyCount: number;
    yearlyCount: number;
    totalCount: number;
    latestDisclosure: string | null;
};

export function getDisclosureStats(): Promise<DisclosureStats> {
    return apiFetch<DisclosureStats>(
        "/api/v1/marketintelligence/disclosure-stats",
    );
}
export function getDataQualityIssues(): Promise<DataQualityIssue[]> {
    return apiFetch<DataQualityIssue[]>(
        "/api/v1/marketintelligence/data-quality/issues",
    );
}

export type TsetmcPriceBackfillResponse = {
    instrumentId: number;
    inserted: number;
};

export function backfillTsetmcPrices(
    instrumentId: number,
): Promise<TsetmcPriceBackfillResponse> {
    return apiFetch<TsetmcPriceBackfillResponse>(
        `/api/v1/marketintelligence/tsetmc/prices/backfill/${instrumentId}`,
        {
            method: "POST",
        },
    );
}


export function getFiscalYearSales(
    symbol: string,
    yearEndDate?: string,
): Promise<FiscalYearSales> {
    const params = new URLSearchParams({
        symbol,        
    });


    if (yearEndDate) {
        params.set(
            "yearEndDate",
            yearEndDate,
        );
    }

    return apiFetch<FiscalYearSales>(
        `/api/v1/marketintelligence/fiscal-year-sales?${params.toString()}`,
    );

}
export type UnmatchedPortfolioCompany = {
    rawCompanyName: string;
    fSortName: string;
    isListed: boolean;
    occurrenceCount: number;
    parentSymbolCount: number;
};

export type PortfolioCompanyUsage = {
    symbol: string;
    companyName: string;
    occurrenceCount: number;
    firstPeriod: string;
    lastPeriod: string;
};
export type PortfolioCompanyTarget = {
    companyId: number;
    symbol: string | null;
    companyName: string;
    isListed: boolean;
};


export function getUnmatchedPortfolioCompanies():
    Promise<UnmatchedPortfolioCompany[]> {
    return apiFetch<UnmatchedPortfolioCompany[]>(
        "/api/v1/marketintelligence/portfolio-matching/unmatched",
    );
}

export function getMatchedPortfolioCompanies():
    Promise<MatchedPortfolioCompany[]> {
    return apiFetch<MatchedPortfolioCompany[]>(
        "/api/v1/marketintelligence/portfolio-matching/matched",
    );
}
export function getPortfolioCompanyUsage(
    fSortName: string,
    isListed: boolean,
): Promise<PortfolioCompanyUsage[]> {
    const params = new URLSearchParams({
        fSortName,
        isListed: String(isListed),
    });

    return apiFetch<PortfolioCompanyUsage[]>(
        `/api/v1/marketintelligence/portfolio-matching/unmatched/usage?${params.toString()}`,
    );
}
export function searchPortfolioCompanies(
    searchText: string,
    isListed: boolean,
): Promise<PortfolioCompanyTarget[]> {
    const params = new URLSearchParams({
        searchText,
        isListed: String(isListed),
    });

    return apiFetch<PortfolioCompanyTarget[]>(
        `/api/v1/marketintelligence/portfolio-matching/companies?${params.toString()}`,
    );
}
export function createUnlistedPortfolioCompany(
    input: CreateUnlistedPortfolioCompanyInput,
): Promise<PortfolioCompanyTarget> {
    return apiFetch<PortfolioCompanyTarget>(
        "/api/v1/marketintelligence/portfolio-matching/unlisted-companies",
        {
            method: "POST",
            body: JSON.stringify(input),
        },
    );
}

export function matchPortfolioCompany(
    input: MatchPortfolioCompanyInput,
): Promise<number> {
    return apiFetch<number>(
        "/api/v1/marketintelligence/portfolio-matching/match",
        {
            method: "POST",
            body: JSON.stringify(input),
        },
    );
}
export function unmatchPortfolioCompany(
    input: UnmatchPortfolioCompanyInput,
): Promise<number> {
    return apiFetch<number>(
        "/api/v1/marketintelligence/portfolio-matching/unmatch",
        {
            method: "POST",
            body: JSON.stringify(input),
        },
    );
}
export function getPortfolioByDisclosureId(
    disclosureId: string,
    latest = false,
    companyId?: number,
): Promise<PortfolioReport | null> {
    const params = new URLSearchParams();

    if (latest) {
        params.set("latest", "true");
    }

    if (companyId !== undefined && companyId !== null) {
        params.set("companyId", String(companyId));
    }

    const query = params.size > 0
        ? `?${params.toString()}`
        : "";

    return apiFetch<PortfolioReport | null>(
        `/api/v1/marketintelligence/portfolio-viewer/${encodeURIComponent(disclosureId)}${query}`,
    );
}
export function updateCodalIncrementalSchedule(
    request: CodalIncrementalSchedule,
): Promise<CodalIncrementalSchedule> {
    return apiFetch<CodalIncrementalSchedule>(
        "/api/v1/marketintelligence/codal/incremental-schedule",
        {
            method: "PUT",
            headers: {
                "Content-Type": "application/json",
            },
            body: JSON.stringify(request),
        },
    );
}

export type CompanySalesPerformanceRebuildResponse = {
    companyId: number;
    totalPeriods: number;
    rebuilt: number;
    skipped: number;
};

export function rebuildCompanySalesPerformanceSnapshots(
    companyId: number,
): Promise<CompanySalesPerformanceRebuildResponse> {
    return apiFetch<CompanySalesPerformanceRebuildResponse>(
        `/api/v1/marketintelligence/insights/sales-performance/rebuild/${companyId}`,
        {
            method: "POST",
            timeoutMs: 300_000,
        },
    );
}
export function rebuildMissingSalesPerformanceSnapshots():
    Promise<CodalOperationResponse> {
    return apiFetch<CodalOperationResponse>(
        "/api/v1/marketintelligence/insights/sales-performance/rebuild-missing",
        {
            method: "POST",
        },
    );
}
export type SalesPerformanceRebuildStatus = {
    total: number;
    completed: number;
    remaining: number;
    progressPercent: number;
    isComplete: boolean;
};

export function getSalesPerformanceRebuildStatus():
    Promise<SalesPerformanceRebuildStatus> {
    return apiFetch<SalesPerformanceRebuildStatus>(
        "/api/v1/marketintelligence/insights/sales-performance/rebuild-status",
    );
}

export type MyMarketSubscription = {
    planKey: string;
    maxSelectedSymbols: number;
    maxSymbolsPerIndustry: number;
    selectedSymbolsCount: number;
    startUtc: string | null;
    endUtc: string | null;
    isFree: boolean;
};

export function getMyMarketSubscription() {
    return apiFetch<MyMarketSubscription>(
        "/api/v1/marketintelligence/subscriptions/me"
    );
}

export type SubscriptionTerm = {
    durationMonths: number;
    discountPercent: number;
    finalPrice: number;
};

export type SubscriptionPlan = {
    planKey: string;
    currency: string;
    monthlyBasePrice: number;
    terms: SubscriptionTerm[];
};

export function getSubscriptionPlans() {
    return apiFetch<SubscriptionPlan[]>(
        "/api/v1/marketintelligence/subscriptions/plans"
    );
}
export type MyPendingPaymentRequest = {
    id: string;
    planKey: string;
    durationMonths: number;
    originalPrice: number;
    discountPercent: number;
    amount: number;
    currency: string;
    hasReceipt: boolean;
    createdAtUtc: string;
};

export async function getMyPendingPaymentRequest():
    Promise<MyPendingPaymentRequest | null> {

    const response = await apiFetch<MyPendingPaymentRequest | null>(
        "/api/v1/marketintelligence/subscriptions/payment-requests/pending"
    );

    return response ?? null;
}
export type AttachPaymentReceiptInput = {
    receiptFileId: string;
    bankReferenceNumber: string | null;
};

export function attachPaymentReceipt(
    paymentRequestId: string,
    input: AttachPaymentReceiptInput
): Promise<void> {
    return apiFetch<void>(
        `/api/v1/marketintelligence/subscriptions/payment-requests/${paymentRequestId}/receipt`,
        {
            method: "POST",
            body: JSON.stringify(input),
        }
    );
}
export function cancelUserPaymentRequest(
    paymentRequestId: string,
    confirmedNoPayment: boolean
): Promise<void> {
    return apiFetch<void>(
        `/api/v1/marketintelligence/subscriptions/payment-requests/${paymentRequestId}/cancel`,
        {
            method: "POST",
            body: JSON.stringify({ confirmedNoPayment }),
        }
    );
}
export type PaymentRequestStatus =
    | "Pending"
    | "Approved"
    | "Rejected"
    | "Cancelled";

export type AdminPaymentRequest = {
    id: string;
    userId: string;
    planKey: string;
    durationMonths: number;
    amount: number;
    currency: string;
    status: PaymentRequestStatus;
    receiptFileId: string | null;
    bankReferenceNumber: string | null;
    createdAtUtc: string;
    reviewedByUserId: string | null;
    reviewedAtUtc: string | null;
    reviewNote: string | null;
};

export type AdminPaymentRequestsResponse = {
    items: AdminPaymentRequest[];
    totalCount: number;
    pageNumber: number;
    pageSize: number;
};

export function getAdminPaymentRequests(
    status?: PaymentRequestStatus,
    pageNumber = 1,
    pageSize = 20
): Promise<AdminPaymentRequestsResponse> {
    const params = new URLSearchParams({
        pageNumber: String(pageNumber),
        pageSize: String(pageSize),
    });

    if (status) {
        params.set("status", status);
    }

    return apiFetch<AdminPaymentRequestsResponse>(
        `/api/v1/marketintelligence/subscriptions/payment-requests?${params.toString()}`
    );
}

export type FileDownloadUrlResponse = {
    url: string;
    expiresAt: string;
};

export function getPaymentReceiptUrl(
    receiptFileId: string
): Promise<FileDownloadUrlResponse> {
    return apiFetch<FileDownloadUrlResponse>(
        `/api/v1/files/${encodeURIComponent(receiptFileId)}/url?inline=true`
    );
}

export type ApproveUserPaymentInput = {
    paymentRequestId: string;
    paidAmount: number;
};

export function approveUserPayment(
    input: string | ApproveUserPaymentInput
): Promise<void> {
    const paymentRequestId =
        typeof input === "string"
            ? input
            : input.paymentRequestId;

    const paidAmount =
        typeof input === "string"
            ? undefined
            : input.paidAmount;

    return apiFetch<void>(
        `/api/v1/marketintelligence/subscriptions/payment-requests/${encodeURIComponent(paymentRequestId)}/approve`,
        {
            method: "POST",
            ...(paidAmount !== undefined
                ? {
                    headers: {
                        "Content-Type": "application/json",
                    },
                    body: JSON.stringify({ paidAmount }),
                }
                : {}),
        }
    );
}
export type CreateUserPaymentRequestInput = {
    planKey: string;
    durationMonths: number;
    requestType?: 0 | 1 | 2;
};

export function createUserPaymentRequest(
    input: CreateUserPaymentRequestInput
): Promise<string> {
    return apiFetch<string>(
        "/api/v1/marketintelligence/subscriptions/payment-requests",
        {
            method: "POST",
            body: JSON.stringify(input),
        }
    );
}

export type PortfolioValuationItem = {
    companyId: number;
    symbol: string | null;
    companyName: string | null;
    disclosureId: string;
    periodEndDate: string;
    registeredCapital: number | null;
    currentListedValue: number | null;
    unlistedReportedValue: number | null;
    currentPortfolioValue: number | null;
    currentPortfolioValuePerShare: number | null;
    currentSharePrice: number | null;
    currentSharePriceTradeDate: string | null;
    discountToPortfolioValuePercent: number | null;
    listedPositionCount: number | null;
    pricedListedPositionCount: number | null;
    isHistorical: boolean;    
    isLocked: boolean;    
    calculatedAt?: string | null;
};
export type PortfolioValuationResponse = {
    items: PortfolioValuationItem[];
    totalCount: number;
    pageNumber: number;
    pageSize: number;
};

export type PortfolioValuationParams = {
    mode?: "portfolio" | "fund";
    search?: string;
    pageNumber?: number;
    pageSize?: number;
    sortBy?: string;
    sortDir?: "asc" | "desc";
};
export function getPortfolioValuationSnapshots(
    params: PortfolioValuationParams = {},
): Promise<PortfolioValuationResponse> {
    const query = new URLSearchParams();

    query.set("mode", params.mode ?? "portfolio");

    if (params.search?.trim()) {
        query.set("search", params.search.trim());
    }

    query.set("pageNumber", String(params.pageNumber ?? 1));
    query.set("pageSize", String(params.pageSize ?? 20));

    if (params.sortBy) {
        query.set("sortBy", params.sortBy);
    }

    if (params.sortDir) {
        query.set("sortDir", params.sortDir);
    }

    return apiFetch<PortfolioValuationResponse>(
        `/api/v1/marketintelligence/portfolio-valuations?${query.toString()}`,
        {
            timeoutMs: 30_000,
        },
    );
}
export type SubscriptionSelectedSymbolDto = {
    companyId: number;
    symbol: string | null;
    companyName: string | null;
};

export type MySubscriptionSelectionsResponse = {
    planKey: string;
    maxSelectedSymbols: number;
    maxPortfolioValuationSymbols: number;
    selectedCompanyIds: SubscriptionSelectedSymbolDto[];
    selectedPortfolioValuationCompanyIds: SubscriptionSelectedSymbolDto[];
    defaultPortfolioValuationCompanyIds?: SubscriptionSelectedSymbolDto[];
};

export function getMySubscriptionSelections():
    Promise<MySubscriptionSelectionsResponse> {
    return apiFetch<MySubscriptionSelectionsResponse>(
        "/api/v1/marketintelligence/subscriptions/me/selections"
    );
}
export type SubscriptionSymbolPurpose = 1 | 2;

export type SelectSubscriptionSymbolInput = {
    companyId: number;
    purpose: SubscriptionSymbolPurpose;
};
export function selectSubscriptionSymbol(
    input: SelectSubscriptionSymbolInput
): Promise<{ companyId: number }> {
    return apiFetch<{ companyId: number }>(
        "/api/v1/marketintelligence/subscriptions/me/selections",
        {
            method: "POST",
            body: JSON.stringify(input),
        }
    );
}

export type SubscriptionCompany = {
    companyId: number;
    symbol: string;
    companyName: string | null;
};

export function searchSubscriptionCompanies(
    search: string,
    purpose: SubscriptionSymbolPurpose
): Promise<SubscriptionCompany[]> {
    const params = new URLSearchParams({
        search,
        purpose: String(purpose),
    });

    return apiFetch<SubscriptionCompany[]>(
        `/api/v1/marketintelligence/subscriptions/companies?${params}`
    );
}

export type RealMoneyFlowReportParams = {
    tradeDate?: string;
    lookbackDays?: number;
    minZScore?: number;
    minFlowMultiple?: number;
    minTradeValueMultiple?: number;
    companyId?: number;
    pageNumber?: number;
    pageSize?: number;
    direction?: "Inflow" | "Outflow";

};

export type RealMoneyFlowReportItem = {
    companyId: number;
    symbol: string;
    startDate: string;
    endDate: string;
    netFlow: number;
    zScore: number;
    flowMultiple: number;
    tradeValueMultiple: number;
    isUnusual: boolean;
    startPrice: number;
    endPrice: number;
    rawPriceChangePercent: number;
    adjustedPriceChangePercent: number | null;
    adjustmentFactor: number;
    adjustmentStatus: string;
};

export type RealMoneyFlowReportResponse =
    PagedResponse<RealMoneyFlowReportItem>;

export function getRealMoneyFlowReport(
    params: RealMoneyFlowReportParams = {},
): Promise<RealMoneyFlowReportResponse> {
    const query = new URLSearchParams();

    if (params.tradeDate) {
        query.set("tradeDate", params.tradeDate);
    }

    query.set("lookbackDays", String(params.lookbackDays ?? 20));
    query.set("minZScore", String(params.minZScore ?? 1.5));
    query.set("minFlowMultiple", String(params.minFlowMultiple ?? 2));
    query.set("minTradeValueMultiple", String(params.minTradeValueMultiple ?? 1.5));
    query.set("direction", params.direction ?? "Inflow");
    if (params.companyId != null) {
        query.set("companyId", String(params.companyId));
    }

    query.set("pageNumber", String(params.pageNumber ?? 1));
    query.set("pageSize", String(params.pageSize ?? 20));

    return apiFetch<RealMoneyFlowReportResponse>(
        `/api/v1/marketintelligence/real-money-flow?${query.toString()}`,
        {
            timeoutMs: 120_000,
        },
    );
}
export type PortfolioValuationBackfillResponse = {
    companyId: number;
    processed: number;
};

export function backfillPortfolioValuation(
    companyId: number,
): Promise<PortfolioValuationBackfillResponse> {
    return apiFetch<PortfolioValuationBackfillResponse>(
        `/api/v1/marketintelligence/portfolio-valuation/backfill-test/${companyId}`,
        {
            method: "POST",
            timeoutMs: 300_000,
        },
    );
}

export type HoldingHistoryRebuildResponse = {
    parentCompanyId: number;
    processedMonths: number;
    message: string;
};

export function rebuildHoldingHistory(
    parentCompanyId: number,
): Promise<HoldingHistoryRebuildResponse> {
    return apiFetch<HoldingHistoryRebuildResponse>(
        "/api/v1/marketintelligence/portfolio/holding-history/rebuild",
        {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
            },
            body: JSON.stringify({ parentCompanyId }),
            timeoutMs: 300_000,
        },
    );
}
// ==================================================
// Sales & Portfolio Performance
// ==================================================

export type PerformanceMode = "portfolio" | "sales" | "fund";

export type PerformanceHistoryWindow = {
    months: number;
    historicalChangePercent: number | null;
    averageValue: number | null;
    currentVsAveragePercent: number | null;
    highValue: number | null;
    highPeriod: string | null;
    currentVsHighPercent: number | null;
};

export type PerformanceSnapshot = {
    companyId: number;
    periodEndDate: string;
    fiscalYearEndDate: string | null;

    currentValue: number | null;
    previousYearValue: number | null;

    monthlyYoYGrowthPercent: number | null;

    threeMonthGrowthPercent: number | null;
    previousYearThreeMonthGrowthPercent: number | null;

    sixMonthGrowthPercent: number | null;
    previousYearSixMonthGrowthPercent: number | null;

    yearToDateGrowthPercent: number | null;
    previousYearToDateGrowthPercent: number | null;

    rollingThreeMonthAmount: number | null;
    previousYearRollingThreeMonthAmount: number | null;

    rollingSixMonthAmount: number | null;
    previousYearRollingSixMonthAmount: number | null;

    yearToDateAmount: number | null;
    previousYearToDateAmount: number | null;

    historyWindows: PerformanceHistoryWindow[];

    availableHistoryMonths: number;

    sourceValuationAsOfDate: string | null;
    calculatedAt: string;
};

export type PerformanceCompanyItem = {
    companyId: number;
    symbol: string | null;
    companyName: string | null;
    isLocked: boolean;
    hasLatestAccess: boolean;
    snapshot: PerformanceSnapshot | null;
};

export type PerformanceAggregateMetric = {
    currentValue: number | null;
    previousValue: number | null;
    growthPercent: number | null;
    companyCount: number;
};

export type PerformanceAggregate = {
    periodMonth: string;

    resultCompanyCount: number;
    valueCompanyCount: number;

    currentValue: number | null;

    monthlyYoY: PerformanceAggregateMetric | null;
    threeMonth: PerformanceAggregateMetric | null;
    sixMonth: PerformanceAggregateMetric | null;
};

export type PerformanceResponse =
    PagedResponse<PerformanceCompanyItem> & {
        aggregate: PerformanceAggregate | null;
    };

export type PerformanceHistoryResponse = {
    companyId: number;
    symbol: string | null;
    companyName: string | null;
    isLocked: boolean;
    hasLatestAccess: boolean;
    items: PerformanceSnapshot[];
    marketData: PerformanceMarketData | null;

};

export type PerformanceSortBy =
    | "SYMBOL"
    | "COMPANYNAME"
    | "CURRENTVALUE"
    | "MONTHLYYOY"
    | "THREEMONTH"
    | "SIXMONTH"
    | "YTD";

export type PerformanceQueryParams = {
    periodMonth?: string;
    search?: string;
    pageNumber?: number;
    pageSize?: number;
    sortBy?: PerformanceSortBy;
    sortDir?: "asc" | "desc";
    industryId?: string;
    industryGroupId?: string;
};

// ==================================================
// Performance snapshots
// ==================================================

export function getPerformanceSnapshots(
    mode: PerformanceMode,
    params: PerformanceQueryParams = {},
): Promise<PerformanceResponse> {
    const query = new URLSearchParams();

    if (params.search?.trim()) {
        query.set("search", params.search.trim());
    }

    query.set(
        "pageNumber",
        String(params.pageNumber ?? 1),
    );

    query.set(
        "pageSize",
        String(params.pageSize ?? 20),
    );

    if (params.sortBy) {
        query.set("sortBy", params.sortBy);
    }

    if (params.sortDir) {
        query.set("sortDir", params.sortDir);
    }
    if (params.industryId?.trim()) {
    query.set(
        "industryId",
        params.industryId.trim(),
    );
}
    if (params.industryGroupId?.trim()) {
    query.set(
        "industryGroupId",
        params.industryGroupId.trim(),
    );
}
    if (params.periodMonth?.trim()) {
        query.set("periodMonth", params.periodMonth.trim());
    }

    return apiFetch<PerformanceResponse>(
        `/api/v1/marketintelligence/performance/${mode}?${query.toString()}`,
        {
            timeoutMs: 30_000,
        },
    );
}

// ==================================================
// Company performance history
// ==================================================

export function getPerformanceHistory(
    mode: PerformanceMode,
    companyId: number,
): Promise<PerformanceHistoryResponse> {
    return apiFetch<PerformanceHistoryResponse>(
        `/api/v1/marketintelligence/performance/${mode}/${companyId}/history`,
        {
            timeoutMs: 30_000,
        },
    );
}
// ==================================================
// Industry Reference
// ==================================================

export type IndustryGroupReference = {
    industryGroupId: string;
    industryGroupName: string;
};

export type IndustryReference = {
    industryId: string;
    industryName: string;
    groups: IndustryGroupReference[];
};

export function getIndustries(
    mode?: PerformanceMode,
): Promise<IndustryReference[]> {
    const url = mode
        ? `/api/v1/marketintelligence/reference/industries?mode=${mode}`
        : "/api/v1/marketintelligence/reference/industries";

    return apiFetch<IndustryReference[]>(url);
};

export type PerformanceMarketData = {
    closingPrice: number | null;
    priceDate: string | null;
    eps: number | null;
    pe: number | null;
    sectorPe: number | null;
    valuationDate: string | null;
    navRedemption: number | null;
    navSubscription: number | null;
    navDate: string | null;
    navTime: string | null;
    navPremiumPercent: number | null;
};
export function rebuildOwnershipMonthly(
    parentCompanyId: number,
) {
    return apiFetch<{
        parentCompanyId: number;
        processedSnapshots: number;
        message: string;
    }>(
        `/api/v1/marketintelligence/portfolio/ownership-monthly/test?parentCompanyId=${parentCompanyId}`,
        {
            method: "POST",
            timeoutMs: 300_000,
        },
    );
}

export function reprocessCodalDisclosures(
    tracingNos: number[],
): Promise<CodalOperationResponse> {
    return apiFetch<CodalOperationResponse>(
        "/api/v1/marketintelligence/codal/reprocess-disclosures",
        {
            method: "POST",
            body: JSON.stringify(tracingNos),
        },
    );
}

export interface PortfolioNetworkData {
    companyId: number;
    symbol: string | null;
    companyName: string;
    periodEndDate: string;
    totalMarketValue: number | null;
    totalHoldingCount: number;
    valuedHoldingCount: number;
    holdings: PortfolioNetworkHolding[];
}

export function getPortfolioOwnershipNetwork(
    companyId: number,
    mode: "portfolio" | "fund" = "portfolio",
): Promise<PortfolioNetworkData> {
    return apiFetch<PortfolioNetworkData>(
        `/api/v1/marketintelligence/portfolio/ownership/network?companyId=${companyId}&mode=${mode}`,
    );
}

export interface PortfolioNetworkHolding {
    holdingAssetId: number;
    listedCompanyId: number | null;
    unlistedCompanyId: number | null;
    symbol: string | null;
    companyName: string;

    industryId: string | null;
    industryName: string | null;
    industryGroupId: string | null;
    industryGroupName: string | null;

    quantity: number;
    ownershipPercent: number | null;

    price: number | null;
    priceTradeDate: string | null;

    marketValue: number | null;
    weightPercent: number | null;

    monthlyChangePercent: number | null;
    annualChangePercent: number | null;

    movementType: number;
}



