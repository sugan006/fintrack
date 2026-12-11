"use client";

import { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useAuth } from "@/lib/auth";
import { api } from "@/lib/api";
import { Spinner } from "@/components/ui";
import ServerWakeNotice from "@/components/ServerWakeNotice";

const NAV_LINKS = [
    { href: "/dashboard", label: "Dashboard" },
    { href: "/accounts", label: "Accounts" },
    { href: "/transactions", label: "Transactions" },
    { href: "/transfer", label: "Transfer" },
];

// Every page in this group needs a logged-in user
export default function AppLayout({ children }: { children: React.ReactNode }) {
    const { user, loading, logout } = useAuth();
    const router = useRouter();
    const pathname = usePathname();
    const [pendingCount, setPendingCount] = useState(0);
    const isAdmin = user?.role === "Admin";

    // Where to go once the user is logged out (normally the login page)
    const afterLogout = useRef("/login");

    useEffect(() => {
        if (!loading && !user) router.replace(afterLogout.current);
    }, [loading, user, router]);

    // The admin sees how many access requests are waiting (refreshed on every page change)
    useEffect(() => {
        if (!isAdmin) return;
        api.getPendingCount().then(setPendingCount).catch(() => setPendingCount(0));
    }, [isAdmin, pathname]);

    if (loading || !user) return <Spinner />;

    // The effect above does the redirect once the user is cleared
    function handleLogout() {
        afterLogout.current = "/login";
        logout();
    }

    function handleRequestAccess() {
        afterLogout.current = "/register";
        logout();
    }

    const links = isAdmin ? [...NAV_LINKS, { href: "/admin", label: "Admin" }] : NAV_LINKS;

    return (
        <div className="flex flex-1 flex-col bg-zinc-50 dark:bg-zinc-950">
            <header className="border-b border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-900">
                <div className="mx-auto flex max-w-5xl flex-wrap items-center gap-x-6 gap-y-2 px-4 py-3">
                    <Link href="/dashboard" className="text-lg font-bold text-emerald-600">FinTrack</Link>
                    <nav className="order-last flex w-full min-w-0 gap-1 overflow-x-auto sm:order-none sm:w-auto">
                        {links.map((link) => {
                            const active = pathname.startsWith(link.href);
                            return (
                                <Link key={link.href} href={link.href}
                                    aria-current={active ? "page" : undefined}
                                    className={`flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-md px-3 py-1.5 text-sm ${active
                                        ? "bg-emerald-50 font-medium text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300"
                                        : "text-zinc-600 hover:bg-zinc-100 dark:text-zinc-400 dark:hover:bg-zinc-800"}`}>
                                    {link.label}
                                    {link.href === "/admin" && pendingCount > 0 && (
                                        <span className="rounded-full bg-amber-500 px-1.5 text-xs font-semibold text-white"
                                            aria-label={`${pendingCount} pending requests`}>
                                            {pendingCount}
                                        </span>
                                    )}
                                </Link>
                            );
                        })}
                    </nav>
                    <div className="ml-auto flex shrink-0 items-center gap-3 text-sm">
                        <span className="hidden text-zinc-500 sm:inline">{user.fullName}</span>
                        <button onClick={handleLogout}
                            className="rounded-md border border-zinc-300 px-3 py-1.5 hover:bg-zinc-100 dark:border-zinc-700 dark:hover:bg-zinc-800">
                            Log out
                        </button>
                    </div>
                </div>
            </header>

            {user.isDemo && (
                <div className="border-b border-amber-200 bg-amber-50 text-amber-800 dark:border-amber-900 dark:bg-amber-950 dark:text-amber-200">
                    <div className="mx-auto flex max-w-5xl flex-wrap items-center gap-x-3 gap-y-1 px-4 py-2 text-sm">
                        <span>👀 You&apos;re viewing a <strong>read-only demo</strong> with sample data.</span>
                        <button onClick={handleRequestAccess} className="font-semibold underline hover:no-underline">
                            Request your own access
                        </button>
                    </div>
                </div>
            )}

            <main className="mx-auto w-full max-w-5xl flex-1 px-4 py-6">
                <ServerWakeNotice>{children}</ServerWakeNotice>
            </main>
        </div>
    );
}