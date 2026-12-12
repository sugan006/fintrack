"use client";

import { useEffect } from "react";

// Registers /sw.js in production builds only (it would fight with hot reload in dev)
export default function ServiceWorkerRegister() {
    useEffect(() => {
        if (process.env.NODE_ENV !== "production" || !("serviceWorker" in navigator)) return;
        navigator.serviceWorker.register("/sw.js").catch(() => {
            // not critical: the app works without it
        });
    }, []);

    return null;
}