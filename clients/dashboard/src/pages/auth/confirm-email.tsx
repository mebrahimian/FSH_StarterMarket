
import { useEffect, useRef, useState } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { useTranslation } from "react-i18next";
import {
    AlertCircle,
    ArrowLeft,
    CheckCircle2,
    Loader2,
} from "lucide-react";

import { AuthLayout } from "@/components/auth/auth-layout";
import { confirmEmail } from "@/api/identity";

type Status =
    | "loading"
    | "success"
    | "error"
    | "invalidLink";

export function ConfirmEmailPage() {
    const { t, i18n } = useTranslation("common");

    const [params] = useSearchParams();

    const userId = params.get("userId") ?? "";
    const code = params.get("code") ?? "";
    const tenant = params.get("tenant") ?? "";

    const [status, setStatus] =
        useState<Status>("loading");

    const requestRef = useRef<{
        key: string;
        promise: ReturnType<typeof confirmEmail>;
    } | null>(null);

    useEffect(() => {
        if (!userId || !code || !tenant) {
            setStatus("invalidLink");
            return;
        }

        let cancelled = false;

        setStatus("loading");

        const requestKey = JSON.stringify([
            userId,
            code,
            tenant,
        ]);

        if (requestRef.current?.key !== requestKey) {
            requestRef.current = {
                key: requestKey,
                promise: confirmEmail({
                    userId,
                    code,
                    tenant,
                }),
            };
        }

        void requestRef.current.promise
            .then(() => {
                if (!cancelled) {
                    setStatus("success");
                }
            })
            .catch(() => {
                if (!cancelled) {
                    setStatus("error");
                }
            });

        return () => {
            cancelled = true;
        };
    }, [userId, code, tenant]);

    return (
        <AuthLayout>
            <div className="w-full rounded-[26px] border border-white/90 bg-white/[0.985] p-6 shadow-[0_18px_55px_rgba(30,20,25,0.10)] backdrop-blur-md lg:px-7 lg:py-8">

                {/* Loading */}
                {status === "loading" && (
                    <div
                        role="status"
                        className="space-y-5 py-5 text-center"
                    >
                        <div className="mx-auto grid size-16 place-items-center rounded-full bg-[var(--color-primary-soft)]">
                            <Loader2 className="size-8 animate-spin text-[var(--color-primary)]" />
                        </div>

                        <h1 className="text-xl font-black text-slate-950">
                            {t("auth.confirmEmail.verifyingTitle")}
                        </h1>

                        <p className="text-[13px] leading-7 text-slate-600">
                            {t("auth.confirmEmail.verifyingDescription")}
                        </p>
                    </div>
                )}

                {/* Success */}
                {status === "success" && (
                    <div
                        role="status"
                        className="space-y-5 py-3 text-center"
                    >
                        <div className="mx-auto grid size-20 place-items-center rounded-full bg-emerald-50">
                            <CheckCircle2 className="size-11 text-emerald-600" />
                        </div>

                        <h1 className="text-[23px] font-black text-slate-950">
                            {t("auth.confirmEmail.successTitle")}
                        </h1>

                        <h2 className="text-[14px] font-bold leading-7 text-emerald-700">
                            {t("auth.confirmEmail.successSubtitle")}
                        </h2>

                        <p className="text-[13px] leading-7 text-slate-600">
                            {t("auth.confirmEmail.successDescription")}
                        </p>

                        <Link
                            to="/login"
                            className="group flex h-12 w-full items-center justify-center gap-2 rounded-xl bg-gradient-to-l from-[var(--color-primary)] to-[var(--color-primary-hover)] px-4 text-[13px] font-black text-white transition hover:-translate-y-0.5"
                        >
                            {t("auth.confirmEmail.continueToLogin")}

                            <ArrowLeft
                                className={`size-4 ${
                                    i18n.dir() === "ltr"
                                        ? "rotate-180"
                                        : ""
                                }`}
                            />
                        </Link>

                        <p className="border-t border-slate-100 pt-4 text-xs text-slate-500">
                            {t("auth.login.tagline")}
                        </p>
                    </div>
                )}

                {/* Error */}
                {(status === "error" ||
                    status === "invalidLink") && (
                    <div className="space-y-5 py-3 text-center">
                        <div className="mx-auto grid size-16 place-items-center rounded-full bg-red-50">
                            <AlertCircle className="size-9 text-red-600" />
                        </div>

                        <h1 className="text-xl font-black text-slate-950">
                            {t("auth.confirmEmail.errorTitle")}
                        </h1>

                        <p
                            role="alert"
                            className="text-[13px] leading-7 text-slate-600"
                        >
                            {status === "invalidLink"
                                ? t("auth.confirmEmail.invalidLink")
                                : t("auth.confirmEmail.errorDescription")}
                        </p>

                        <Link
                            to="/login"
                            className="flex h-11 w-full items-center justify-center rounded-xl border border-[var(--color-primary)] text-[13px] font-bold text-[var(--color-primary)] transition hover:bg-[var(--color-primary-soft)]"
                        >
                            {t("auth.confirmEmail.backToLogin")}
                        </Link>
                    </div>
                )}
            </div>
        </AuthLayout>
    );
}
