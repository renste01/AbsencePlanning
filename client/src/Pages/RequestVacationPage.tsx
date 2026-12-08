import { useEffect, useState, type FormEvent } from "react";
import { BE_COLOURS as COLOURS } from "@/Colours.tsx";
import { PageShell } from "@/Components/PageShell.tsx";
import "../index.css";

type HolidayType = "Weeks1to5" | "Week6";

type DayDto = {
    date: string;
    hours: number;
    skipReason: string | null;
};

type IssueDto = {
    code: string;
    field: string;
    message: string;
};

type PreviewDto = {
    holidayType: string;
    startDate: string;
    endDate: string;
    days: DayDto[];
    totalDays: number;
    totalHours: number;
    balanceBeforeHours: number;
    balanceAfterHours: number;
    maxDebtHours: number;
    isMainHoliday: boolean;
    noticeMonths: number;
    isValid: boolean;
    issues: IssueDto[];
};

const ACCOUNT_LABELS: Record<HolidayType, string> = {
    Weeks1to5: "Uge 1-5 (Ferieloven)",
    Week6: "6. ferieuge (KL-aftalen)",
};

const fmtDate = (iso: string) =>
    new Date(iso).toLocaleDateString("da-DK", { weekday: "short", day: "numeric", month: "short", year: "numeric" });

const fmtHours = (hours: number) =>
    `${hours.toLocaleString("da-DK", { minimumFractionDigits: 2, maximumFractionDigits: 2 })} t`;

async function authedFetch(url: string, options: RequestInit = {}) {
    const token = localStorage.getItem("absencePlanning_token");
    return fetch(url, {
        ...options,
        headers: {
            "Content-Type": "application/json",
            Authorization: `Bearer ${token}`,
            ...options.headers,
        },
    });
}

export function RequestVacationPage() {
    const [account, setAccount] = useState<HolidayType>("Weeks1to5");
    const [startDate, setStartDate] = useState("");
    const [endDate, setEndDate] = useState("");
    const [preview, setPreview] = useState<PreviewDto | null>(null);
    const [loadingPreview, setLoadingPreview] = useState(false);
    const [submitting, setSubmitting] = useState(false);
    const [submitted, setSubmitted] = useState(false);
    const [submitError, setSubmitError] = useState<string | null>(null);

    const c = COLOURS;
    const field = { background: c.surface, borderColor: c.border, color: c.text };

    const employeeId = Number(localStorage.getItem("absencePlanning_employee_id"));

    useEffect(() => {
        if (!startDate || !endDate) {
            setPreview(null);
            return;
        }

        let cancelled = false;
        setLoadingPreview(true);

        authedFetch("/api/vacation-requests/preview", {
            method: "POST",
            body: JSON.stringify({
                employeeId,
                holidayType: account,
                startDate,
                endDate,
            }),
        })
            .then((res) => (res.ok ? res.json() : null))
            .then((data) => {
                if (!cancelled) setPreview(data);
            })
            .catch(() => {
                if (!cancelled) setPreview(null);
            })
            .finally(() => {
                if (!cancelled) setLoadingPreview(false);
            });

        return () => {
            cancelled = true;
        };
    }, [account, startDate, endDate, employeeId]);

    const canSubmit = preview !== null && preview.isValid && !submitting;

    const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();
        if (!canSubmit) return;

        setSubmitting(true);
        setSubmitError(null);

        try {
            const res = await authedFetch("/api/vacation-requests", {
                method: "POST",
                body: JSON.stringify({
                    employeeId,
                    holidayType: account,
                    startDate,
                    endDate,
                }),
            });

            if (!res.ok) {
                const body = await res.json().catch(() => null);
                const message = body?.errors
                    ? Object.values(body.errors).flat().join(" ")
                    : "Anmodningen kunne ikke oprettes.";
                throw new Error(message);
            }

            setSubmitted(true);
        } catch (err) {
            setSubmitError(err instanceof Error ? err.message : "Anmodningen kunne ikke oprettes.");
        } finally {
            setSubmitting(false);
        }
    };

    const handleReset = () => {
        setStartDate("");
        setEndDate("");
        setPreview(null);
        setSubmitted(false);
        setSubmitError(null);
    };

    return (
        <PageShell
            title="Anmod om ferie"
            subtitle="Send en ferieanmodning til godkendelse"
            intro="Vælg feriekonto og periode. Der anmodes om hele dage, og saldoen trækkes i timer."
        >
            <form className="mp__grid" noValidate onSubmit={handleSubmit}>
                <section className="mp__card" style={{ background: c.surface, borderColor: c.border }}>
                    <h2>Periode</h2>

                    <label className="mp__field">
                        Feriekonto
                        <select
                            value={account}
                            onChange={(event) => {
                                setAccount(event.target.value as HolidayType);
                                setSubmitted(false);
                            }}
                            style={field}
                        >
                            <option value="Weeks1to5">{ACCOUNT_LABELS.Weeks1to5}</option>
                            <option value="Week6">{ACCOUNT_LABELS.Week6}</option>
                        </select>
                    </label>

                    {preview && (
                        <div className="mp__balance" style={{ color: c.muted }}>
                            <span>Nuværende saldo</span>
                            <strong style={{ color: c.text }}>{fmtHours(preview.balanceBeforeHours)}</strong>
                        </div>
                    )}

                    <div className="mp__row">
                        <label className="mp__field">
                            Fra
                            <input
                                type="date"
                                value={startDate}
                                onChange={(event) => {
                                    setStartDate(event.target.value);
                                    setSubmitted(false);
                                }}
                                style={field}
                            />
                        </label>

                        <label className="mp__field">
                            Til
                            <input
                                type="date"
                                value={endDate}
                                min={startDate}
                                onChange={(event) => {
                                    setEndDate(event.target.value);
                                    setSubmitted(false);
                                }}
                                style={field}
                            />
                        </label>
                    </div>
                </section>

                <section className="mp__card" style={{ background: c.surface, borderColor: c.border }}>
                    <h2>Oversigt</h2>

                    {!startDate || !endDate ? (
                        <p className="mp__empty" style={{ color: c.muted }}>Vælg en periode for at se oversigten.</p>
                    ) : loadingPreview ? (
                        <p className="mp__empty" style={{ color: c.muted }}>Beregner...</p>
                    ) : preview ? (
                        <>
                            <ul className="mp__list mp__list--scroll">
                                {preview.days.map((day) => (
                                    <li key={day.date} style={{ borderColor: c.border, color: day.skipReason ? c.muted : c.text }}>
                                        <span>{fmtDate(day.date)}</span>
                                        <span>{day.skipReason ?? fmtHours(day.hours)}</span>
                                    </li>
                                ))}
                            </ul>

                            <div className="mp__totals">
                                <div>
                                    <span style={{ color: c.muted }}>Antal dage</span>
                                    <strong>{preview.totalDays}</strong>
                                </div>
                                <div>
                                    <span style={{ color: c.muted }}>Timer der trækkes</span>
                                    <strong>{fmtHours(preview.totalHours)}</strong>
                                </div>
                                <div>
                                    <span style={{ color: c.muted }}>Saldo efter godkendelse</span>
                                    <strong style={{ color: preview.balanceAfterHours < 0 ? c.accent : c.text }}>
                                        {fmtHours(preview.balanceAfterHours)}
                                    </strong>
                                </div>
                            </div>
                        </>
                    ) : (
                        <p className="mp__empty" style={{ color: c.muted }}>Kunne ikke hente oversigten.</p>
                    )}

                    {preview && preview.issues.length > 0 && (
                        <ul className="mp__errors" role="alert">
                            {preview.issues.map((issue) => (
                                <li key={issue.code} style={{ color: c.accent }}>{issue.message}</li>
                            ))}
                        </ul>
                    )}

                    {submitError && (
                        <p role="alert" style={{ color: c.accent }}>{submitError}</p>
                    )}

                    {submitted ? (
                        <div className="mp__confirm">
                            <p style={{ color: c.text }}>Din anmodning er sendt til godkendelse.</p>
                            <button type="button" className="mp__btn" onClick={handleReset}
                                    style={{ background: c.accentSoft, color: c.accent }}>
                                Ny anmodning
                            </button>
                        </div>
                    ) : (
                        <button type="submit" className="mp__btn" disabled={!canSubmit}
                                style={{ background: c.primary, color: c.surface }}>
                            {submitting ? "Sender..." : "Send anmodning"}
                        </button>
                    )}
                </section>
            </form>
        </PageShell>
    );
}

export default RequestVacationPage;