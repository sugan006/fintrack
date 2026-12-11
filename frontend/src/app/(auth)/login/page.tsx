"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useAuth } from "@/lib/auth";
import { ApiError } from "@/lib/api";
import { Button, ErrorAlert, Field } from "@/components/ui";

export default function LoginPage() {
    const { login, loginDemo } = useAuth();
    const router = useRouter();
    const [email, setEmail] = useState("");
    const [password, setPassword] = useState("");
    const [error, setError] = useState<string | null>(null);
    const [submitting, setSubmitting] = useState(false);

    // A reason left by the API client after a forced logout (e.g. access revoked)
    useEffect(() => {
        const notice = sessionStorage.getItem("fintrack_notice");
        if (!notice) return;
        sessionStorage.removeItem("fintrack_notice");
        // eslint-disable-next-line react-hooks/set-state-in-effect -- one-time read from browser storage
        setError(notice);
    }, []);

    async function run(action: () => Promise<void>) {
        setError(null);
        setSubmitting(true);
        try {
            await action();
            router.replace("/dashboard");
        } catch (err) {
            // 403 messages from the API explain pending / expired / revoked access
            setError(err instanceof ApiError ? err.message : "Could not reach the server. It may be waking up; please try again in a minute.");
            setSubmitting(false);
        }
    }

    function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
        event.preventDefault();
        run(() => login({ email: email.trim(), password }));
    }

    return (
        <div className="flex flex-col gap-4">
            <form onSubmit={handleSubmit} className="flex flex-col gap-4" noValidate>
                <div>
                    <h1 className="text-xl font-semibold">Log in</h1>
                    <p className="text-sm text-zinc-500">Welcome back. Enter your details to continue.</p>
                </div>
                <ErrorAlert message={error} />
                <Field label="Email" name="email" type="email" autoComplete="email" required
                    value={email} onChange={(e) => setEmail(e.target.value)} />
                <Field label="Password" name="password" type="password" autoComplete="current-password" required
                    value={password} onChange={(e) => setPassword(e.target.value)} />
                <Button type="submit" disabled={submitting || !email || !password}>
                    {submitting ? "Please wait…" : "Log in"}
                </Button>
            </form>

            <div className="flex items-center gap-3 text-xs text-zinc-400">
                <span className="h-px flex-1 bg-zinc-200 dark:bg-zinc-800" /> or <span className="h-px flex-1 bg-zinc-200 dark:bg-zinc-800" />
            </div>

            <Button type="button" variant="secondary" disabled={submitting} onClick={() => run(loginDemo)}>
                Quick look: try the demo
            </Button>
            <p className="-mt-2 text-center text-xs text-zinc-500">Read-only sample data, no sign-up needed.</p>

            <p className="text-center text-sm text-zinc-500">
                Want your own account?{" "}
                <Link href="/register" className="font-medium text-emerald-600 hover:underline">Request access</Link>
            </p>
        </div>
    );
}