"use client";

import { useEffect, useRef, useState } from "react";
import { api, ApiError } from "@/lib/api";
import { formatMoney } from "@/lib/format";
import type { ChatRow, ChatUsage } from "@/types";
import { Button, ErrorAlert } from "@/components/ui";

const SUGGESTIONS = [
    "How much did I spend on food this month?",
    "Where did my money go last month?",
    "My 5 biggest expenses this month",
    "What's my total balance?",
    "Did I spend more this month than last month?",
];

interface Message {
    id: number;
    role: "user" | "assistant";
    text: string;
    rows?: ChatRow[];
    isError?: boolean;
}

export default function AskPage() {
    const [messages, setMessages] = useState<Message[]>([]);
    const [input, setInput] = useState("");
    const [sending, setSending] = useState(false);
    const [usage, setUsage] = useState<ChatUsage | null>(null);
    const [loadError, setLoadError] = useState<string | null>(null);
    const nextId = useRef(1);
    const bottomRef = useRef<HTMLDivElement>(null);

    useEffect(() => {
        api.getChatUsage()
            .then(setUsage)
            .catch((err) => setLoadError(err instanceof ApiError ? err.message : "Could not load the assistant."));
    }, []);

    // Keep the newest message in view
    useEffect(() => {
        bottomRef.current?.scrollIntoView({ behavior: "smooth", block: "end" });
    }, [messages, sending]);

    function add(message: Omit<Message, "id">) {
        const id = nextId.current++;
        setMessages((current) => [...current, { ...message, id }]);
    }

    async function ask(question: string) {
        const text = question.trim();
        if (text.length < 2 || sending) return;

        add({ role: "user", text });
        setInput("");
        setSending(true);
        try {
            const response = await api.askChat(text);
            add({ role: "assistant", text: response.text, rows: response.rows });
            setUsage((u) => (u ? { ...u, remaining: response.remaining, dailyLimit: response.dailyLimit } : u));
        } catch (err) {
            add({
                role: "assistant",
                text: err instanceof ApiError ? err.message : "Could not reach the server. Please try again.",
                isError: true,
            });
            // A daily limit may have been reached: refresh the counter
            if (err instanceof ApiError && err.status === 429) api.getChatUsage().then(setUsage).catch(() => { });
        } finally {
            setSending(false);
        }
    }

    const unavailable = usage !== null && !usage.available;
    const outOfQuestions = usage !== null && usage.available && usage.remaining <= 0;
    const disabled = sending || unavailable || outOfQuestions;

    return (
        <div className="flex flex-col gap-4">
            <div className="flex flex-wrap items-end justify-between gap-2">
                <div>
                    <h1 className="text-2xl font-semibold">Ask FinTrack</h1>
                    <p className="text-sm text-zinc-500">Questions about your own spending, income and balances.</p>
                </div>
                {usage?.available && (
                    <span className={`rounded-full px-3 py-1 text-xs font-medium ${outOfQuestions
                        ? "bg-red-50 text-red-700 dark:bg-red-950 dark:text-red-300"
                        : "bg-emerald-50 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300"}`}>
                        {usage.remaining} of {usage.dailyLimit} questions left today
                    </span>
                )}
            </div>

            <ErrorAlert message={loadError} />
            {unavailable && (
                <p className="rounded-md bg-amber-50 px-3 py-2 text-sm text-amber-800 dark:bg-amber-950 dark:text-amber-300">
                    The AI assistant isn&apos;t set up on this server yet.
                </p>
            )}

            {/* Conversation */}
            <div className="flex min-h-[45vh] flex-col gap-3 rounded-xl border border-zinc-200 bg-white p-4 dark:border-zinc-800 dark:bg-zinc-900">
                {messages.length === 0 ? (
                    <div className="flex flex-1 flex-col items-center justify-center gap-4 py-6 text-center">
                        <p className="text-3xl" aria-hidden>💬</p>
                        <p className="text-sm text-zinc-500">Ask in your own words, or try one of these:</p>
                        <div className="flex flex-wrap justify-center gap-2">
                            {SUGGESTIONS.map((suggestion) => (
                                <button key={suggestion} type="button" disabled={disabled} onClick={() => ask(suggestion)}
                                    className="rounded-full border border-zinc-300 px-3 py-1.5 text-sm text-zinc-700 hover:bg-zinc-100 disabled:opacity-50 dark:border-zinc-700 dark:text-zinc-200 dark:hover:bg-zinc-800">
                                    {suggestion}
                                </button>
                            ))}
                        </div>
                    </div>
                ) : (
                    messages.map((m) =>
                        m.role === "user" ? (
                            <div key={m.id} className="max-w-[85%] self-end rounded-2xl rounded-br-sm bg-emerald-600 px-4 py-2 text-sm text-white">
                                {m.text}
                            </div>
                        ) : (
                            <div key={m.id}
                                className={`w-full max-w-full self-start rounded-2xl rounded-bl-sm px-4 py-3 text-sm sm:max-w-[85%] ${m.isError
                                    ? "bg-red-50 text-red-700 dark:bg-red-950 dark:text-red-300"
                                    : "bg-zinc-100 text-zinc-800 dark:bg-zinc-800 dark:text-zinc-100"}`}>
                                <p className="whitespace-pre-line">{m.text}</p>
                                {m.rows && m.rows.length > 0 && (
                                    <ul className="mt-3 divide-y divide-zinc-200 overflow-hidden rounded-lg bg-white dark:divide-zinc-700 dark:bg-zinc-900">
                                        {m.rows.map((row, index) => (
                                            <li key={index} className="flex items-start justify-between gap-3 px-3 py-2">
                                                <div className="min-w-0">
                                                    <p className="truncate font-medium">{row.label}</p>
                                                    {row.detail && <p className="text-xs text-zinc-500">{row.detail}</p>}
                                                </div>
                                                <span className={`shrink-0 font-medium tabular-nums ${row.amount < 0 ? "text-red-600" : ""}`}>
                                                    {row.amount < 0 ? "−" : ""}{formatMoney(Math.abs(row.amount))}
                                                </span>
                                            </li>
                                        ))}
                                    </ul>
                                )}
                            </div>
                        ),
                    )
                )}
                {sending && (
                    <div className="self-start rounded-2xl rounded-bl-sm bg-zinc-100 px-4 py-2 text-sm text-zinc-500 dark:bg-zinc-800">
                        Thinking…
                    </div>
                )}
                <div ref={bottomRef} />
            </div>

            {/* Input */}
            <form onSubmit={(e) => { e.preventDefault(); ask(input); }} className="flex gap-2">
                <input aria-label="Your question" maxLength={300} value={input} disabled={disabled}
                    onChange={(e) => setInput(e.target.value)}
                    placeholder={outOfQuestions ? "No questions left today" : "e.g. How much did I spend on transport last week?"}
                    className="min-h-10 min-w-0 flex-1 rounded-md border border-zinc-300 bg-white px-3 py-2 text-sm outline-none focus:border-emerald-600 focus:ring-2 focus:ring-emerald-600/20 disabled:opacity-60 dark:border-zinc-700 dark:bg-zinc-900" />
                <Button type="submit" disabled={disabled || input.trim().length < 2}>
                    {sending ? "…" : "Ask"}
                </Button>
            </form>
            <p className="text-xs text-zinc-500">
                Only your question and your account and category names are sent to Google Gemini to understand it.
                Amounts and transactions stay in FinTrack, and every number is calculated from your own data.
                Please don&apos;t include personal details in questions.
            </p>
        </div>
    );
}