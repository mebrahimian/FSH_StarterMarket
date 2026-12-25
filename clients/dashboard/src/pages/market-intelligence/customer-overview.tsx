import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { Link } from "react-router-dom";
import { useState } from "react";
import { SubscriptionSymbolPicker } from "@/components/subscriptions/SubscriptionSymbolPicker";
import type { SubscriptionSymbolPurpose } from "@/api/market-intelligence";

import {
    Calendar,
    CreditCard,
    Layers,
    Star,
    RefreshCw,
    type LucideIcon,
} from "lucide-react";

import {
    getMyMarketSubscription,
    getMySubscriptionSelections,
} from "@/api/market-intelligence";

import { SubscriptionSymbolSlots } from
    "@/components/subscriptions/SubscriptionSymbolSlots";

function SummaryCard({
    title,
    value,
    description,
    icon: Icon,
}: {
    title: string;
    value: string;
    description?: string;
    icon: LucideIcon;
}) {
    return (
        <div className="flex items-start gap-3 rounded-xl border border-border bg-card p-4 shadow-xs">
            <div className="grid size-10 shrink-0 place-items-center rounded-lg bg-primary/10 text-primary">
                <Icon className="size-5" />
            </div>

            <div className="min-w-0 flex-1">
                <p className="text-xs text-muted-foreground">
                    {title}
                </p>

                <p className="mt-2 text-lg font-bold text-foreground">
                    <bdi>{value}</bdi>
                </p>

                {description && (
                    <p className="mt-1 text-xs text-muted-foreground">
                        {description}
                    </p>
                )}
            </div>
        </div>
    );
}

export function CustomerOverviewPage() {
    const { t, i18n } = useTranslation("marketIntelligence");

    const queryClient = useQueryClient();

    const [pickerPurpose, setPickerPurpose] =
        useState<SubscriptionSymbolPurpose | null>(null);

    const isFa = i18n.language.startsWith("fa");

    const label = (fa: string, en: string) =>
        isFa ? fa : en;

    const numberFormatter = new Intl.NumberFormat(
        isFa ? "fa-IR" : "en-US"
    );

    const dateFormatter = new Intl.DateTimeFormat(
        isFa ? "fa-IR-u-ca-persian" : "en-US",
        {
            year: "numeric",
            month: "long",
            day: "numeric",
            timeZone: "Asia/Tehran",
        }
    );

    const subscription = useQuery({
        queryKey: [
            "market-intelligence",
            "subscription",
            "me",
        ],
        queryFn: getMyMarketSubscription,
    });

    const selections = useQuery({
        queryKey: [
            "market-intelligence",
            "subscription",
            "me",
            "selections",
        ],
        queryFn: getMySubscriptionSelections,
    });

    const plan = subscription.data;
    const selected = selections.data;

    const formatLimit = (limit: number) =>
        limit === -1
            ? t("subscription.unlimited")
            : numberFormatter.format(limit);

    const formatDate = (value: string | null) => {
        if (!value) {
            return "—";
        }

        const date = new Date(value);

        return Number.isNaN(date.getTime())
            ? "—"
            : dateFormatter.format(date);
    };

    const loadingText = t("subscription.loading");

    const isRefreshing =
        subscription.isFetching ||
        selections.isFetching;

    const endTime = plan?.endUtc
        ? Date.parse(plan.endUtc)
        : NaN;

    const remainingDays = Number.isFinite(endTime)
        ? Math.max(
            0,
            Math.ceil(
                (endTime - Date.now()) / 86_400_000
            )
        )
        : null;

    const validityText = !plan
        ? "—"
        : remainingDays === null
            ? label(
                "بدون تاریخ پایان مشخص",
                "No specified end date"
            )
            : endTime <= Date.now()
                ? label("پایان یافته", "Expired")
                : label(
                    `${numberFormatter.format(remainingDays)} روز`,
                    `${numberFormatter.format(remainingDays)} days`
                );

    return (
        <div
            dir={i18n.dir()}
            className="space-y-5"
        >
            {/* Welcome */}
            <header className="flex flex-wrap items-end justify-between gap-3">
                <div className="space-y-2">
                    <p className="text-xs text-muted-foreground">
                        {dateFormatter.format(new Date())}
                    </p>

                    <h1 className="text-2xl font-bold text-foreground">
                        {label(
                            "به صدف بورس خوش آمدید",
                            "Welcome to Sadaf Bourse"
                        )}
                    </h1>

                    <p className="text-sm text-muted-foreground">
                        {label(
                            "تحلیل، کشف، تصمیم بهتر",
                            "Analyze, Discover, Decide Better"
                        )}
                    </p>
                </div>

                <button
                    type="button"
                    disabled={isRefreshing}
                    onClick={() => {
                        void subscription.refetch();
                        void selections.refetch();
                    }}
                    className="flex items-center gap-2 rounded-lg border border-border bg-card px-3 py-2 text-xs disabled:opacity-50"
                >
                    <RefreshCw
                        className={`size-4 ${
                            isRefreshing ? "animate-spin" : ""
                        }`}
                    />

                    {label("بروزرسانی", "Refresh")}
                </button>
            </header>

            {/* Subscription summary */}
            {subscription.isLoading ? (
                <p className="text-sm text-muted-foreground">
                    {loadingText}
                </p>
            ) : subscription.isError || !plan ? (
                <p role="alert" className="text-sm text-destructive">
                    {t("subscription.loadError")}
                </p>
            ) : (
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 xl:grid-cols-4">
                    <SummaryCard
                        title={t("subscription.currentPlan")}
                        value={t(
                            `subscription.plans.${plan.planKey}`,
                            { defaultValue: plan.planKey }
                        )}
                        description={plan.startUtc
                            ? label(
                                `شروع: ${formatDate(plan.startUtc)}`,
                                `Started: ${formatDate(plan.startUtc)}`
                            )
                            : undefined
                        }
                        icon={CreditCard}
                    />

                    <SummaryCard
                        title={label(
                            "اعتبار اشتراک",
                            "Subscription validity"
                        )}
                        value={validityText}
                        description={plan.endUtc
                            ? label(
                                `تا ${formatDate(plan.endUtc)}`,
                                `Until ${formatDate(plan.endUtc)}`
                            )
                            : undefined
                        }
                        icon={Calendar}
                    />

                    <SummaryCard
                        title={label(
                            "سهام منتخب",
                            "Selected stocks"
                        )}
                        value={
                            selections.isError
                                ? "—"
                                : selected
                                    ? selected.maxSelectedSymbols === -1
                                        ? t("subscription.unlimited")
                                        : `${numberFormatter.format(
                                            selected.selectedCompanyIds.length
                                        )} / ${formatLimit(
                                            selected.maxSelectedSymbols
                                        )}`
                                    : loadingText
                        }
                        icon={Star}
                    />

                    <SummaryCard
                        title={label(
                            "سقف انتخاب در هر صنعت",
                            "Selection limit per industry"
                        )}
                        value={formatLimit(
                            plan.maxSymbolsPerIndustry
                        )}
                        icon={Layers}
                    />
                </div>
            )}

            {/* Subscription selections */}
            {selections.isLoading ? (
                <p className="text-sm text-muted-foreground">
                    {loadingText}
                </p>
            ) : selections.isError || !selected ? (
                <p role="alert" className="text-sm text-destructive">
                    {label(
                        "دریافت اطلاعات سهام منتخب ناموفق بود.",
                        "Could not load selected stocks."
                    )}
                </p>
            ) : (
                <div className="space-y-4">

                    <SubscriptionSymbolSlots
                        title={label(
                            "سهام منتخب من",
                            "My selected stocks"
                        )}
                        description={
                            selected.maxSelectedSymbols === -1
                                ? label(
                                    "در اشتراک شما، دسترسی به اطلاعات تمامی نمادها فراهم است.",
                                    "Your subscription provides access to all stocks."
                                )
                                : label(
                                    `در اشتراک ${
                                        t(`subscription.plans.${selected.planKey}`, {
                                            defaultValue: selected.planKey,
                                        })
                                    }، به اطلاعات ${formatLimit(selected.maxSelectedSymbols)} نماد به انتخاب خود دسترسی دارید. انتخاب هر نماد قطعی و غیرقابل تغییر است، حتی در زمان تمدید اشتراک.`,
                                    `Your subscription allows access to ${formatLimit(selected.maxSelectedSymbols)} stocks of your choice. Each selection is permanent and cannot be changed, even upon subscription renewal.`
                                )}
                        limit={selected.maxSelectedSymbols}
                        selected={
                            selected.selectedCompanyIds.map(x => ({
                                ...x,
                                symbol:
                                    x.symbol ??
                                    String(x.companyId),
                            }))
                        }
                        onAdd={() => setPickerPurpose(1)}
                    />

                    <SubscriptionSymbolSlots
                        title={
                            selected.planKey === "free"
                                ? label(
                                    "شرکت‌های سرمایه‌گذاری پیش‌فرض",
                                    "Default investment companies"
                                )
                                : label(
                                    "شرکت‌های سرمایه‌گذاری منتخب",
                                    "Selected investment companies"
                                )
                        }
                        description={label(
                            "دسترسی به ارزش‌گذاری روز پرتفوی",
                            "Access to daily portfolio valuations"
                        )}
                        limit={
                            selected.maxPortfolioValuationSymbols
                        }
                        selected={
                            selected
                                .selectedPortfolioValuationCompanyIds
                                .map(x => ({
                                    ...x,
                                    symbol:
                                        x.symbol ??
                                        String(x.companyId),
                                }))
                        }
                        systemFixed={
                            selected.planKey === "free"
                        }
                        unavailableMessage={                        
                            selected.planKey === "free" &&                            
                            selected.defaultPortfolioValuationCompanyIds?.length                            
                            ? t("subscription.symbolSlots.valuationUnavailable", {                            
                               symbols: selected.defaultPortfolioValuationCompanyIds                               
                               .map(x => `«${x.symbol}»`)                               
                               .join(isFa ? " و " : ", "),                               
                               })                               
                            : undefined}                             
                        onAdd={() => setPickerPurpose(2)}
                    />

                </div>
            )}

            {/* Subscription management */}
            <section className="flex flex-wrap items-center justify-between gap-4 rounded-xl border border-border bg-card p-4">
                <div className="flex items-center gap-3">
                    <CreditCard className="size-6 text-primary" />

                    <div>
                        <h2 className="text-sm font-bold">
                            {label(
                                "اشتراک من",
                                "My subscription"
                            )}
                        </h2>

                        <p className="mt-1 text-xs text-muted-foreground">
                            {label(
                                "مدیریت انتخاب‌ها، تمدید و ارتقای اشتراک",
                                "Manage selections, renew or upgrade your plan"
                            )}
                        </p>
                    </div>
                </div>

                <Link
                    to="/subscription"
                    className="rounded-lg bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground"
                >
                    {label(
                        "مدیریت اشتراک",
                        "Manage subscription"
                    )}
                </Link>
                        </section>

            {pickerPurpose !== null && selected && (
                <SubscriptionSymbolPicker
                    open
                    purpose={pickerPurpose}
                    selectedCompanyIds={
                        pickerPurpose === 1
                            ? selected.selectedCompanyIds.map(
                                x => x.companyId
                            )
                            : selected.selectedPortfolioValuationCompanyIds.map(
                                x => x.companyId
                            )
                    }
                    onClose={() => setPickerPurpose(null)}
                    onSelected={async () => {
                        setPickerPurpose(null);

                        await queryClient.invalidateQueries({
                            queryKey: [
                                "market-intelligence",
                                "subscription",
                                "me",
                            ],
                        });
                    }}
                />
            )}
        </div>
    );
}
