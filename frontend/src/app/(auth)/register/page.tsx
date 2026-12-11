"use client";

import { useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useAuth } from "@/lib/auth";
import { ApiError } from "@/lib/api";
import { Button, ErrorAlert, Field } from "@/components/ui";

interface FormErrors {
    fullName?: string;
    email?: string;
    requestReason?: string;
    password?: string;
    confirmPassword?: string;
}

// Same rules as the API's RegisterRequest, so most mistakes are caught before sending
function validate(fullName: string, email: string, requestReason: string, password: string, confirmPassword: string): FormErrors {
    const errors: FormErrors = {};
    if (!fullName.trim()) errors.fullName = "Enter your name.";
    else if (fullName.trim().length > 100) errors.fullName = "Name must be 100 characters or fewer.";
    if (!/^\S+@\S+\.\S+$/.test(email.trim())) errors.email = "Enter a valid email address.";
    if (requestReason.trim().length < 5) errors.requestReason = "Tell us briefly why you'd like access.";
    else if (requestReason.trim().length > 300) errors.requestReason = "Please keep it under 300 characters.";
    if (password.length < 8) errors.password = "Password must be at least 8 characters.";
    if (confirmPassword !== password) errors.confirmPassword = "Passwords do not match.";
    return errors;
}

export default function RegisterPage() {
    const { register } = useAuth();
    const router = useRouter();
    const [fullName, setFullName] = useState("");
    const [email, setEmail] = useState("");
    const [requestReason, setRequestReason] = useState("");
    const [password, setPassword] = useState("");
    const [confirmPassword, setConfirmPassword] = useState("");
    const [fieldErrors, setFieldErrors] = useState<FormErrors>({});
    const [error, setError] = useState<string | null>(null);
    const [submitting, setSubmitting] = useState(false);
    const [sentMessage, setSentMessage] = useState<string | null>(null);

    async function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
        event.preventDefault();
        setError(null);
        const errors = validate(fullName, email, requestReason, password, confirmPassword);
        setFieldErrors(errors);
        if (Object.keys(errors).length > 0) return;

        setSubmitting(true);
        try {
            const result = await register({
                fullName: fullName.trim(),
                email: email.trim(),
                password,
                requestReason: requestReason.trim(),
            });
            if (result.pendingApproval) {
                setSentMessage(result.message);
                setSubmitting(false);
            } else {
                router.replace("/dashboard");
            }
        } catch (err) {
            setError(err instanceof ApiError ? err.message : "Could not reach the server. Please try again.");
            setSubmitting(false);
        }
    }

    if (sentMessage) {
        return (
            <div className="flex flex-col gap-4 text-center">
                <p className="text-3xl" aria-hidden>📨</p>
                <h1 className="text-xl font-semibold">Request sent</h1>
                <p className="text-sm text-zinc-500">{sentMessage}</p>
                <p className="text-sm text-zinc-500">Meanwhile, you can explore the read-only demo.</p>
                <Link href="/login" className="font-medium text-emerald-600 hover:underline">Go to log in</Link>
            </div>
        );
    }

    return (
        <form onSubmit={handleSubmit} className="flex flex-col gap-4" noValidate>
            <div>
                <h1 className="text-xl font-semibold">Request access</h1>
                <p className="text-sm text-zinc-500">
                    FinTrack is a portfolio project. Accounts are approved by the owner and are valid for a limited time.
                </p>
            </div>
            <ErrorAlert message={error} />
            <Field label="Full name" name="fullName" autoComplete="name" required
                value={fullName} error={fieldErrors.fullName} onChange={(e) => setFullName(e.target.value)} />
            <Field label="Email" name="email" type="email" autoComplete="email" required
                value={email} error={fieldErrors.email} onChange={(e) => setEmail(e.target.value)} />
            <Field label="Why would you like access?" name="requestReason" required maxLength={300}
                placeholder="e.g. Recruiter at XYZ, reviewing the project"
                value={requestReason} error={fieldErrors.requestReason}
                onChange={(e) => setRequestReason(e.target.value)} />
            <Field label="Password" name="password" type="password" autoComplete="new-password" required
                value={password} error={fieldErrors.password} onChange={(e) => setPassword(e.target.value)} />
            <Field label="Confirm password" name="confirmPassword" type="password" autoComplete="new-password" required
                value={confirmPassword} error={fieldErrors.confirmPassword}
                onChange={(e) => setConfirmPassword(e.target.value)} />
            <Button type="submit" disabled={submitting}>
                {submitting ? "Sending request…" : "Request access"}
            </Button>
            <p className="text-center text-sm text-zinc-500">
                Already approved?{" "}
                <Link href="/login" className="font-medium text-emerald-600 hover:underline">Log in</Link>
            </p>
        </form>
    );
}