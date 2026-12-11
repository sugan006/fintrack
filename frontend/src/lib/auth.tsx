"use client";

import { createContext, useCallback, useContext, useEffect, useState } from "react";
import { api, clearToken, getToken, setToken } from "@/lib/api";
import type { AuthResponse, LoginRequest, RegisterRequest, RegisterResponse, UserRole } from "@/types";

const USER_KEY = "fintrack_user";

export interface AuthUser {
    id: number;
    fullName: string;
    email: string;
    role: UserRole;
    isDemo: boolean;                 // the shared read-only "Quick look" account
    accessExpiresAt: string | null;  // null = no expiry (admin)
}

interface AuthContextValue {
    user: AuthUser | null;
    // true until we've checked localStorage in the browser
    loading: boolean;
    login: (data: LoginRequest) => Promise<void>;
    loginDemo: () => Promise<void>;
    // Returns the API's answer so the page can show "waiting for approval"
    register: (data: RegisterRequest) => Promise<RegisterResponse>;
    logout: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

function saveSession(response: AuthResponse, isDemo = false): AuthUser {
    const user: AuthUser = {
        id: response.userId,
        fullName: response.fullName,
        email: response.email,
        role: response.role,
        isDemo,
        accessExpiresAt: response.accessExpiresAt,
    };
    setToken(response.token);
    localStorage.setItem(USER_KEY, JSON.stringify(user));
    return user;
}

function readStoredUser(): AuthUser | null {
    if (!getToken()) return null;
    try {
        const raw = localStorage.getItem(USER_KEY);
        if (!raw) return null;
        const stored = JSON.parse(raw) as Partial<AuthUser>;
        // Sessions saved before roles existed don't have these fields
        return {
            id: stored.id ?? 0,
            fullName: stored.fullName ?? "",
            email: stored.email ?? "",
            role: stored.role ?? "User",
            isDemo: stored.isDemo ?? false,
            accessExpiresAt: stored.accessExpiresAt ?? null,
        };
    } catch {
        return null;
    }
}

export function AuthProvider({ children }: { children: React.ReactNode }) {
    const [user, setUser] = useState<AuthUser | null>(null);
    const [loading, setLoading] = useState(true);

    // localStorage only exists in the browser, so read the session after the first render
    useEffect(() => {
        // eslint-disable-next-line react-hooks/set-state-in-effect -- one-time sync from browser storage
        setUser(readStoredUser());
        setLoading(false);
    }, []);

    const login = useCallback(async (data: LoginRequest) => {
        setUser(saveSession(await api.login(data)));
    }, []);

    const loginDemo = useCallback(async () => {
        setUser(saveSession(await api.demoLogin(), true));
    }, []);

    const register = useCallback(async (data: RegisterRequest) => {
        const result = await api.register(data);
        // Only the admin is signed in straight away; everyone else waits for approval
        if (result.auth) setUser(saveSession(result.auth));
        return result;
    }, []);

    const logout = useCallback(() => {
        clearToken();
        localStorage.removeItem(USER_KEY);
        setUser(null);
    }, []);

    return (
        <AuthContext.Provider value={{ user, loading, login, loginDemo, register, logout }}>
            {children}
        </AuthContext.Provider>
    );
}

export function useAuth(): AuthContextValue {
    const context = useContext(AuthContext);
    if (!context) throw new Error("useAuth must be used inside AuthProvider.");
    return context;
}