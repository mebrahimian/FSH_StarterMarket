import { useTranslation } from "react-i18next";

export default function MonthlySalesPage() {
    const { t, i18n } = useTranslation("navigation");

    const isPersian = (
        i18n.resolvedLanguage ?? i18n.language
    ).toLowerCase().startsWith("fa");

    return (
        <div
            className="space-y-6 p-6"
            dir={isPersian ? "rtl" : "ltr"}
        >
            <h1 className="text-2xl font-bold">
                {t("items.monthlySales")}
            </h1>

            <div className="rounded-lg border bg-card p-6">
                <p className="text-muted-foreground">
                    {isPersian
                        ? "گزارش فروش ماهانه شرکت‌ها"
                        : "Monthly Company Sales"}
                </p>
            </div>
        </div>
    );
}