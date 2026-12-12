import type { Metadata, Viewport } from "next";
import { Geist, Geist_Mono } from "next/font/google";
import "./globals.css";
import { AuthProvider } from "@/lib/auth";
import ServiceWorkerRegister from "@/components/ServiceWorkerRegister";

const geistSans = Geist({
  variable: "--font-geist-sans",
  subsets: ["latin"],
});

const geistMono = Geist_Mono({
  variable: "--font-geist-mono",
  subsets: ["latin"],
});

export const metadata: Metadata = {
  title: { default: "FinTrack", template: "%s · FinTrack" },
  description: "Personal finance tracker: accounts, transactions, transfers and a monthly dashboard.",
  applicationName: "FinTrack",
  appleWebApp: { capable: true, title: "FinTrack", statusBarStyle: "default" },
};

// Colours the phone's status bar / browser toolbar
export const viewport: Viewport = {
  themeColor: "#059669",
  viewportFit: "cover",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html
      lang="en"
      className={`${geistSans.variable} ${geistMono.variable} h-full antialiased`}
    >
        <body className="min-h-full flex flex-col">
          <AuthProvider>{children}</AuthProvider>
          <ServiceWorkerRegister />
        </body>
    </html>
  );
}
