"use client";

import { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useAuth } from "@/lib/auth";
import { api } from "@/lib/api";
import { Spinner } from "@/components/ui";
import ServerWakeNotice from "@/components/ServerWakeNotice";

// Simple line icons (24x24, drawn with the current text colour)
const ICONS = {
    dashboard: "M3 11l9-8 9 8M5 9.5V20h5v-6h4v6h5V9.5",
    accounts: "M5 6h14a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2zM3 10h18M16 14.5h2",
    transactions: "M9 6h12M9 12h12M9 18h12M4 6h.01M4 12h.01M4 18h.01",
    transfer: "M4 8h15l-4-4M20 16H5l4 4",
    ask: "M21 12a8 8 0 0 1-11.6 7.1L4 20l1-4.6A8 8 0 1 1 21 12zM8.5 12h.01M12 12h.01M15.5 12h.01",
    admin: "M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6l8-3zM9 12l2 2 4-4",
};

function Icon({ path }: { path: string }) {
    return (
        <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth={2}
            strokeLinecap="round" strokeLinejoin="round" aria-hidden>
            <path d={path} />
        </svg>
    );
}

interface NavLink {
    href: string;
    label: string;
    short?: string; // shorter label for the phone tab bar
    icon: string;
}

const NAV_LINKS: NavLink[] = [
    { href: "/dashboard", label: "Dashboard", short: "Home", icon: ICONS.dashboard },
    { href: "/accounts", label: "Accounts", icon: ICONS.accounts },
    { href: "/transactions", label: "Transactions", short: "Activity", icon: ICONS.transactions },
    { href: "/transfer", label: "Transfer", icon: ICONS.transfer },
    { href: "/ask", label: "Ask", icon: ICONS.ask },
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

    const links: NavLink[] = isAdmin ? [...NAV_LINKS, { href: "/admin", label: "Admin", icon: ICONS.admin }] : NAV_LINKS;

    function badge(href: string, className: string) {
        if (href !== "/admin" || pendingCount === 0) return null;
        return (
            <span className={`rounded-full bg-amber-500 font-semibold text-white ${className}`}
                aria-label={`${pendingCount} pending requests`}>
                {pendingCount}
            </span>
        );
    }

    return (
        <div className="flex flex-1 flex-col bg-zinc-50 dark:bg-zinc-950">
            <header className="sticky top-0 z-20 border-b border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-900">
                <div className="mx-auto flex max-w-5xl items-center gap-6 px-4 py-3">
                    <Link href="/dashboard" className="text-lg font-bold text-emerald-600">FinTrack</Link>

                    {/* Desktop / tablet: links in the header */}
                    <nav aria-label="Main" className="hidden gap-1 sm:flex">
                        {links.map((link) => {
                            const active = pathname.startsWith(link.href);
                            return (
                                <Link key={link.href} href={link.href}
                                    aria-current={active ? "page" : undefined}
                                    className={`flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-md px-3 py-1.5 text-sm ${active
                                        ? "bg-emerald-50 font-medium text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300"
                                        : "text-zinc-600 hover:bg-zinc-100 dark:text-zinc-400 dark:hover:bg-zinc-800"}`}>
                                    {link.label}
                                    {badge(link.href, "px-1.5 text-xs")}
                                </Link>
                            );
                        })}
                    </nav>

                    <div className="ml-auto flex shrink-0 items-center gap-3 text-sm">
                        <span className="hidden text-zinc-500 md:inline">{user.fullName}</span>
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

            {/* Extra bottom padding on phones so the tab bar never covers content */}
            <main className="mx-auto w-full max-w-5xl flex-1 overflow-x-clip px-4 pt-6 pb-[calc(5rem+env(safe-area-inset-bottom))] sm:pb-6">
                <ServerWakeNotice>{children}</ServerWakeNotice>
            </main>

            {/* Phones: bottom tab bar like a native app */}
            <nav aria-label="Main"
                className="fixed inset-x-0 bottom-0 z-20 border-t border-zinc-200 bg-white/95 pb-[env(safe-area-inset-bottom)] backdrop-blur sm:hidden dark:border-zinc-800 dark:bg-zinc-900/95">
                <div className="mx-auto flex max-w-md">
                    {links.map((link) => {
                        const active = pathname.startsWith(link.href);
                        return (
                            <Link key={link.href} href={link.href}
                                aria-current={active ? "page" : undefined}
                                className={`relative flex flex-1 flex-col items-center gap-0.5 py-2 text-[11px] ${active
                                    ? "font-medium text-emerald-600 dark:text-emerald-400"
                                    : "text-zinc-500 dark:text-zinc-400"}`}>
                                <Icon path={link.icon} />
                                {link.short ?? link.label}
                                {badge(link.href, "absolute left-1/2 top-1 ml-1.5 px-1 text-[10px] leading-4")}
                            </Link>
                        );
                    })}
                </div>
            </nav>
        </div>
    );
}