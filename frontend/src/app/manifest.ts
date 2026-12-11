import type { MetadataRoute } from "next";

// Served at /manifest.webmanifest; makes FinTrack installable as an app
export default function manifest(): MetadataRoute.Manifest {
    return {
        name: "FinTrack: Personal Finance Tracker",
        short_name: "FinTrack",
        description: "Track accounts, income, expenses and transfers with a monthly dashboard.",
        id: "/",
        start_url: "/dashboard",
        scope: "/",
        display: "standalone",
        orientation: "portrait",
        background_color: "#fafafa",
        theme_color: "#059669",
        icons: [
            { src: "/icons/icon-192.png", sizes: "192x192", type: "image/png", purpose: "any" },
            { src: "/icons/icon-512.png", sizes: "512x512", type: "image/png", purpose: "any" },
            { src: "/icons/icon-maskable-512.png", sizes: "512x512", type: "image/png", purpose: "maskable" },
        ],
    };
}