
import { useState, type SyntheticEvent } from "react";
import { Link, Navigate } from "react-router-dom";
import { useTranslation } from "react-i18next";
import {
    AlertCircle,
    CheckCircle2,
    Eye,
    EyeOff,
    Loader2,
    Mail,
    Sparkles,
} from "lucide-react";

import { selfRegister } from "@/auth/api";
import { useAuth } from "@/auth/use-auth";
import { AuthLayout } from "@/components/auth/auth-layout";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ApiRequestError } from "@/lib/api-client";

export function RegisterPage() {
    const { t } = useTranslation("common");
    const { isAuthenticated } = useAuth();

    const [email, setEmail] = useState("");
    const [password, setPassword] = useState("");
    const [confirmPassword, setConfirmPassword] = useState("");

    const [showPassword, setShowPassword] = useState(false);
    const [showConfirmPassword, setShowConfirmPassword] =
        useState(false);

    const [submitting, setSubmitting] = useState(false);
    const [registered, setRegistered] = useState(false);
    const [error, setError] = useState<string | null>(null);

    const passwordMismatch =
        confirmPassword.length > 0 &&
        password !== confirmPassword;

    async function onSubmit(
        event: SyntheticEvent<HTMLFormElement>,
    ) {
        event.preventDefault();
        setError(null);

        if (password !== confirmPassword) {
            setError(t("auth.register.passwordMismatch"));
            return;
        }

        setSubmitting(true);

        try {
            await selfRegister({
                email: email.trim(),
                password,
            });

            setPassword("");
            setConfirmPassword("");
            setRegistered(true);
        } catch (err) {
            const message =
                err instanceof ApiRequestError
                    ? err.problem?.detail ??
                      err.problem?.title ??
                      err.message
                    : err instanceof Error
                        ? err.message
                        : t("auth.register.registrationFailed");

            setError(message);
        } finally {
            setSubmitting(false);
        }
    }

    if (isAuthenticated) {
        return <Navigate to="/" replace />;
    }

    return (
        <AuthLayout>
            <div className="w-full rounded-[26px] border border-white/90 bg-white/[0.985] p-6 shadow-[0_18px_55px_rgba(30,20,25,0.10)] backdrop-blur-md lg:px-7 lg:py-8">

                {/* Header */}
                <div className="mb-5">
                    <div className="mb-3 inline-flex items-center gap-2 rounded-full bg-[var(--color-primary-soft)] px-3 py-1 text-[11px] font-bold text-[var(--color-primary)]">
                        <Sparkles className="size-3.5" />
                        {t("auth.register.subtitle")}
                    </div>

                    <h1 className="text-[23px] font-black tracking-tight text-slate-950">
                        {t("auth.register.title")}
                    </h1>
                </div>

                {registered ? (
                    <div className="space-y-5 text-center">

                        <div className="mx-auto grid size-16 place-items-center rounded-full bg-emerald-50">
                            <CheckCircle2
                                className="size-9 text-emerald-600"
                            />
                        </div>

                        <h2 className="text-base font-bold text-emerald-700">
                            {t("auth.register.success")}
                        </h2>

                        <div className="flex items-center justify-center gap-2 rounded-xl border border-slate-200 bg-slate-50 p-3">
                            <Mail className="size-4 shrink-0 text-slate-500" />

                            <span
                                dir="ltr"
                                className="min-w-0 break-all text-[12px] font-semibold text-slate-700"
                            >
                                {email.trim()}
                            </span>
                        </div>

                        <p className="text-[13px] leading-7 text-slate-600">
                            {t("auth.register.successDescription")}
                        </p>

                        <Link
                            to="/login"
                            className="flex h-11 w-full items-center justify-center rounded-xl bg-primary px-4 text-[13px] font-bold text-primary-foreground"
                        >
                            {t("auth.register.backToLogin")}
                        </Link>
                    </div>
                ) : (
                    <form
                        onSubmit={onSubmit}
                        className="space-y-4"
                    >
                        {/* Email */}
                        <div className="space-y-1.5">
                            <Label
                                htmlFor="email"
                                className="text-[12px] font-bold text-slate-700"
                            >
                                {t("auth.register.email")}
                            </Label>

                            <Input
                                id="email"
                                type="email"
                                required
                                autoComplete="email"
                                placeholder="name@example.com"
                                dir="ltr"
                                value={email}
                                disabled={submitting}
                                onChange={(event) =>
                                    setEmail(event.target.value)
                                }
                                className="h-11 rounded-xl border-slate-200 bg-white text-left text-[13px] shadow-none"
                            />
                        </div>

                        {/* Password */}
                        <div className="space-y-1.5">
                            <Label
                                htmlFor="password"
                                className="text-[12px] font-bold text-slate-700"
                            >
                                {t("auth.register.password")}
                            </Label>

                            <div className="relative">
                                <Input
                                    id="password"
                                    type={showPassword ? "text" : "password"}
                                    required
                                    minLength={6}
                                    autoComplete="new-password"
                                    dir="ltr"
                                    value={password}
                                    disabled={submitting}
                                    onChange={(event) =>
                                        setPassword(event.target.value)
                                    }
                                    className="h-11 rounded-xl border-slate-200 bg-white pr-11 text-[13px] shadow-none"
                                />

                                <button
                                    type="button"
                                    onClick={() =>
                                        setShowPassword((value) => !value)
                                    }
                                    aria-label={
                                        showPassword
                                            ? t("auth.login.hidePassword")
                                            : t("auth.login.showPassword")
                                    }
                                    className="absolute right-2 top-1/2 grid size-8 -translate-y-1/2 place-items-center rounded-lg text-slate-400 transition hover:bg-slate-100 hover:text-slate-700"
                                >
                                    {showPassword ? (
                                        <EyeOff className="size-4" />
                                    ) : (
                                        <Eye className="size-4" />
                                    )}
                                </button>
                            </div>
                        </div>

                        {/* Confirm Password */}
                        <div className="space-y-1.5">
                            <Label
                                htmlFor="confirmPassword"
                                className="text-[12px] font-bold text-slate-700"
                            >
                                {t("auth.register.confirmPassword")}
                            </Label>

                            <div className="relative">
                                <Input
                                    id="confirmPassword"
                                    type={
                                        showConfirmPassword
                                            ? "text"
                                            : "password"
                                    }
                                    required
                                    autoComplete="new-password"
                                    dir="ltr"
                                    value={confirmPassword}
                                    disabled={submitting}
                                    aria-invalid={passwordMismatch}
                                    aria-describedby={
                                        passwordMismatch
                                            ? "password-mismatch"
                                            : undefined
                                    }
                                    onChange={(event) =>
                                        setConfirmPassword(event.target.value)
                                    }
                                    className={`h-11 rounded-xl bg-white pr-11 text-[13px] shadow-none ${
                                        passwordMismatch
                                            ? "border-red-400"
                                            : "border-slate-200"
                                    }`}
                                />

                                <button
                                    type="button"
                                    onClick={() =>
                                        setShowConfirmPassword(
                                            (value) => !value,
                                        )
                                    }
                                    aria-label={
                                        showConfirmPassword
                                            ? t("auth.login.hidePassword")
                                            : t("auth.login.showPassword")
                                    }
                                    className="absolute right-2 top-1/2 grid size-8 -translate-y-1/2 place-items-center rounded-lg text-slate-400 transition hover:bg-slate-100 hover:text-slate-700"
                                >
                                    {showConfirmPassword ? (
                                        <EyeOff className="size-4" />
                                    ) : (
                                        <Eye className="size-4" />
                                    )}
                                </button>
                            </div>

                            {passwordMismatch && (
                                <p
                                    id="password-mismatch"
                                    className="text-[11px] leading-5 text-red-600"
                                >
                                    {t("auth.register.passwordMismatch")}
                                </p>
                            )}
                        </div>

                        {/* Error */}
                        {error && (
                            <div
                                role="alert"
                                className="flex items-start gap-2 rounded-xl border border-red-200 bg-red-50 px-3 py-2.5 text-[11px] leading-5 text-red-700"
                            >
                                <AlertCircle className="mt-0.5 size-4 shrink-0" />
                                <span>{error}</span>
                            </div>
                        )}

                        {/* Submit */}
                        <button
                            type="submit"
                            disabled={
                                submitting ||
                                !email.trim() ||
                                !password ||
                                !confirmPassword ||
                                passwordMismatch
                            }
                            className="flex h-12 w-full items-center justify-center gap-2 rounded-xl bg-gradient-to-l from-[var(--color-primary)] to-[var(--color-primary-hover)] px-4 text-[13px] font-black text-white shadow-[0_12px_28px_oklch(from_var(--color-primary)_l_c_h_/_0.24)] transition hover:-translate-y-0.5 disabled:cursor-not-allowed disabled:opacity-50 disabled:hover:translate-y-0"
                        >
                            {submitting && (
                                <Loader2 className="size-4 animate-spin" />
                            )}

                            {submitting
                                ? t("auth.register.submitting")
                                : t("auth.register.submit")}
                        </button>

                        {/* Login Link */}
                        <div className="space-y-2 border-t border-slate-100 pt-4">
                            <p className="text-center text-xs text-slate-500">
                                {t("auth.register.alreadyRegistered")}
                            </p>

                            <Link
                                to="/login"
                                className="flex h-11 w-full items-center justify-center rounded-xl border border-[var(--color-primary)] text-[13px] font-bold text-[var(--color-primary)] transition hover:bg-[var(--color-primary-soft)]"
                            >
                                {t("auth.register.login")}
                            </Link>
                        </div>
                    </form>
                )}
            </div>
        </AuthLayout>
    );
}
