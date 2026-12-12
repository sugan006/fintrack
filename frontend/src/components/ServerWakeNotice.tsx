"use client";

import { useEffect, useState } from "react";
import { Spinner } from "@/components/ui";

const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "";

type ServerState = "checking" | "waking" | "awake" | "ready" | "down";

interface Props {
    // When given, these are shown only once the server answers (used for logged-in pages)
    children?: React.ReactNode;
}

// Free hosting sleeps when idle. Ping the API as soon as the page opens, so it wakes up,
// and explain the wait if it takes a while.
export default function ServerWakeNotice({ children }: Props) {
    const [state, setState] = useState<ServerState>("checking");
    const [attempt, setAttempt] = useState(0);
    const gate = children !== undefined;

    useEffect(() => {
        let cancelled = false;
        const started = Date.now();
        const slowTimer = setTimeout(() => {
            if (!cancelled) setState((s) => (s === "checking" ? "waking" : s));
        }, 2500);

        async function ping() {
            // The Netlify proxy can time out during a cold start, so keep retrying for up to 2 minutes
            while (!cancelled && Date.now() - started < 120_000) {
                try {
                    const response = await fetch(`${API_URL}/api/health`, { cache: "no-store" });
                    if (response.ok) {
                        if (!cancelled) setState((s) => (s === "waking" ? "awake" : "ready"));
                        return;
                    }
                } catch {
                    // still sleeping: try again
                }
                await new Promise((resolve) => setTimeout(resolve, 3000));
            }
            if (!cancelled) setState("down");
        }

        ping();
        return () => {
            cancelled = true;
            clearTimeout(slowTimer);
        };
    }, [attempt]);

    // Hide the "ready" message after a few seconds
    useEffect(() => {
        if (state !== "awake") return;
        const timer = setTimeout(() => setState("ready"), 4000);
        return () => clearTimeout(timer);
    }, [state]);

    function retry() {
        setState("checking");
        setAttempt((a) => a + 1);
    }

    let notice: React.ReactNode = null;
    if (state === "waking") {
        notice = (
            <div role="status" className="mb-4 flex items-start gap-2 rounded-md border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-800 dark:border-amber-900 dark:bg-amber-950 dark:text-amber-200">
                <span className="mt-0.5 h-4 w-4 shrink-0 animate-spin rounded-full border-2 border-amber-300 border-t-amber-700" />
                <span>
                    <strong>Waking up the server…</strong> The free hosting sleeps when idle, so the first visit can take up to a minute.
                    {!gate && " You can start typing meanwhile."}
                </span>
            </div>
        );
    } else if (state === "awake") {
        notice = (
            <div role="status" className="mb-4 rounded-md border border-emerald-200 bg-emerald-50 px-3 py-2 text-sm text-emerald-800 dark:border-emerald-900 dark:bg-emerald-950 dark:text-emerald-200">
                ✅ Server is ready.
            </div>
        );
    } else if (state === "down") {
        notice = (
            <div role="alert" className="mb-4 rounded-md border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-700 dark:border-red-900 dark:bg-red-950 dark:text-red-300">
                The server isn&apos;t responding right now.
                <button onClick={retry} className="ml-2 font-semibold underline hover:no-underline">Try again</button>
            </div>
        );
    }

    // Login / register: just show the notice above the form
    if (!gate) return notice;

    // Logged-in pages: don't load the page (and its API calls) until the server answers
    if (state === "checking") return <Spinner label="Connecting…" />;
    if (state === "waking" || state === "down") return notice;
    return (
        <>
            {notice}
            {children}
        </>
    );
}