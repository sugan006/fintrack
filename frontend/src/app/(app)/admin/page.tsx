"use client";

import { useCallback, useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { api, ApiError } from "@/lib/api";
import { useAuth } from "@/lib/auth";
import { formatDate } from "@/lib/format";
import type { AccessStatus, AdminUser } from "@/types";
import { Button, ErrorAlert, Spinner } from "@/components/ui";

const FILTERS: { label: string; value?: AccessStatus }[] = [
    { label: "Pending", value: "Pending" },
    { label: "Approved", value: "Approved" },
    { label: "Rejected", value: "Rejected" },
    { label: "Revoked", value: "Revoked" },
    { label: "All" },
];

const STATUS_BADGES: Record<AccessStatus, string> = {
    Pending: "bg-amber-50 text-amber-700 dark:bg-amber-950 dark:text-amber-300",
    Approved: "bg-emerald-50 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300",
    Rejected: "bg-zinc-100 text-zinc-600 dark:bg-zinc-800 dark:text-zinc-300",
    Revoked: "bg-red-50 text-red-700 dark:bg-red-950 dark:text-red-300",
};

export default function AdminPage() {
    const { user } = useAuth();
    const router = useRouter();
    const isAdmin = user?.role === "Admin";
    const [filter, setFilter] = useState<AccessStatus | undefined>("Pending");
    const [users, setUsers] = useState<AdminUser[]>([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const [busyId, setBusyId] = useState<number | null>(null);

    // Only the admin may see this page (the API checks this too)
    useEffect(() => {
        if (user && !isAdmin) router.replace("/dashboard");
    }, [user, isAdmin, router]);

    const loadUsers = useCallback(async () => {
        try {
            setUsers(await api.getAdminUsers(filter));
            setError(null);
        } catch (err) {
            setError(err instanceof ApiError ? err.message : "Could not load users.");
        } finally {
            setLoading(false);
        }
    }, [filter]);

    useEffect(() => {
        if (!isAdmin) return;
        // eslint-disable-next-line react-hooks/set-state-in-effect -- load when the filter changes
        loadUsers();
    }, [isAdmin, loadUsers]);

    async function run(id: number, action: () => Promise<unknown>) {
        setBusyId(id);
        setError(null);
        try {
            await action();
            await loadUsers();
        } catch (err) {
            setError(err instanceof ApiError ? err.message : "The action failed. Please try again.");
        } finally {
            setBusyId(null);
        }
    }

    if (!isAdmin) return <Spinner />;

    return (
        <div className="flex flex-col gap-4">
            <div>
                <h1 className="text-2xl font-bold">Access requests</h1>
                <p className="text-sm text-zinc-500">Approve people for a limited time, extend or revoke their access.</p>
            </div>

            <div className="flex flex-wrap gap-2" role="tablist">
                {FILTERS.map((f) => (
                    <button key={f.label} role="tab" aria-selected={filter === f.value}
                        onClick={() => { setLoading(true); setFilter(f.value); }}
                        className={`rounded-full px-3 py-1 text-sm ${filter === f.value
                            ? "bg-emerald-600 text-white"
                            : "border border-zinc-300 text-zinc-600 hover:bg-zinc-100 dark:border-zinc-700 dark:text-zinc-300 dark:hover:bg-zinc-800"}`}>
                        {f.label}
                    </button>
                ))}
            </div>

            <ErrorAlert message={error} />

            {loading ? <Spinner /> : users.length === 0 ? (
                <p className="rounded-xl border border-zinc-200 bg-white p-6 text-center text-sm text-zinc-500 dark:border-zinc-800 dark:bg-zinc-900">
                    No users here.
                </p>
            ) : (
                <ul className="flex flex-col gap-3">
                    {users.map((u) => {
                        const busy = busyId === u.id;
                        const locked = u.role === "Admin" || u.isDemo;
                        return (
                            <li key={u.id} className="rounded-xl border border-zinc-200 bg-white p-4 dark:border-zinc-800 dark:bg-zinc-900">
                                <div className="flex flex-wrap items-start justify-between gap-2">
                                    <div className="min-w-0">
                                        <p className="font-semibold">
                                            {u.fullName}
                                            {u.role === "Admin" && <span className="ml-2 text-xs text-emerald-600">Admin</span>}
                                            {u.isDemo && <span className="ml-2 text-xs text-amber-600">Demo</span>}
                                        </p>
                                        <p className="truncate text-sm text-zinc-500">{u.email}</p>
                                    </div>
                                    <div className="flex items-center gap-2">
                                        {u.isExpired && <span className="rounded-full bg-red-50 px-2 py-0.5 text-xs text-red-700 dark:bg-red-950 dark:text-red-300">Expired</span>}
                                        <span className={`rounded-full px-2 py-0.5 text-xs font-medium ${STATUS_BADGES[u.status]}`}>{u.status}</span>
                                    </div>
                                </div>

                                {u.requestReason && (
                                    <p className="mt-2 text-sm text-zinc-700 dark:text-zinc-300">“{u.requestReason}”</p>
                                )}

                                <p className="mt-2 text-xs text-zinc-500">
                                    Requested {formatDate(u.createdAt)}
                                    {u.accessExpiresAt && ` · Access until ${formatDate(u.accessExpiresAt)}`}
                                </p>

                                {!locked && (
                                    <div className="mt-3 flex flex-wrap gap-2">
                                        {u.status === "Approved" ? (
                                            <>
                                                <Button variant="secondary" disabled={busy} onClick={() => run(u.id, () => api.extendUser(u.id, 7))}>Extend +7 days</Button>
                                                <Button variant="danger" disabled={busy} onClick={() => run(u.id, () => api.revokeUser(u.id))}>Revoke</Button>
                                            </>
                                        ) : (
                                            <>
                                                {[3, 7, 14].map((days) => (
                                                    <Button key={days} disabled={busy} onClick={() => run(u.id, () => api.approveUser(u.id, days))}>
                                                        Approve {days} days
                                                    </Button>
                                                ))}
                                                {u.status === "Pending" && (
                                                    <Button variant="danger" disabled={busy} onClick={() => run(u.id, () => api.rejectUser(u.id))}>Reject</Button>
                                                )}
                                            </>
                                        )}
                                    </div>
                                )}
                            </li>
                        );
                    })}
                </ul>
            )}
        </div>
    );
}