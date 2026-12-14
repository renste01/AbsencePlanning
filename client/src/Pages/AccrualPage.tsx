import { useEffect, useState, type ReactNode } from "react";
import { BE_COLOURS as COLOURS } from "@/Colours.tsx";
import { PageShell } from "../Components/PageShell.tsx";
import {
    getMyAccrual,
    previewAccrual,
    runAccrual,
    type AccrualHistoryItem,
    type AccrualRunResult,
} from "../Api/accrual.ts";

const ACCOUNTS = ["Weeks1to5", "Week6"];

const ACCOUNT_LABELS: Record<string, string> = {
    Weeks1to5: "Uge 1-5 (Ferieloven)",
    Week6: "6. ferieuge (KL-aftalen)",
};

const STATUS_LABELS: Record<string, string> = {
    WouldCredit: "Ville blive krediteret",
    Credited: "Krediteret",
    AlreadyCredited: "Allerede krediteret",
    NoRule: "Ingen regel",
    UnknownUnit: "Ukendt enhed",
    NoSchedule: "Ingen arbejdsuge",
    Failed: "Fejlede",
};

const parseIso = (value: string) => {
    const [year, month, day] = value.split("-").map(Number);
    return new Date(year ?? 1970, (month ?? 1) - 1, day ?? 1);
};

const fmtDate = (value: string) =>
    parseIso(value).toLocaleDateString("da-DK", { day: "numeric", month: "short", year: "numeric" });

const fmtMonth = (value: string) =>
    parseIso(value).toLocaleDateString("da-DK", { month: "long", year: "numeric" });

const fmtHours = (hours: number) =>
    `${hours.toLocaleString("da-DK", { minimumFractionDigits: 2, maximumFractionDigits: 2 })} t`;

const currentMonthValue = () => {
    const now = new Date();
    return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, "0")}`;
};

const errorMessage = (err: unknown, fallback: string) => (err instanceof Error ? err.message : fallback);

function Row({ label, children }: { label: string; children: ReactNode }) {
    return (
        <div>
            <span style={{ color: COLOURS.muted }}>{label}</span>
            <strong>{children}</strong>
        </div>
    );
}

export function AccrualPage() {
    const isSystemOwner = localStorage.getItem("absencePlanning_role") === "SystemOwner";
    const [history, setHistory] = useState<AccrualHistoryItem[]>([]);
    const [monthValue, setMonthValue] = useState(currentMonthValue());
    const [result, setResult] = useState<AccrualRunResult | null>(null);
    const [busy, setBusy] = useState<"preview" | "run" | null>(null);
    const [error, setError] = useState<string | null>(null);
    const [message, setMessage] = useState<string | null>(null);

    const c = COLOURS;
    const field = { background: c.surface, borderColor: c.border, color: c.text };
    const card = { background: c.surface, borderColor: c.border };
    const monthIsValid = monthValue !== "" && monthValue <= currentMonthValue();

    useEffect(() => {
        getMyAccrual()
            .then(setHistory)
            .catch((err: unknown) => setError(errorMessage(err, "Optjeningen kunne ikke hentes.")));
    }, []);

    const periodsFor = (account: string) => {
        const items = history.filter((item) => item.holidayType === account);
        const starts = [...new Set(items.map((item) => item.periodStart))].sort().reverse();

        return starts.map((start) => {
            const inPeriod = items.filter((item) => item.periodStart === start);
            return {
                start,
                end: inPeriod[0]?.periodEnd ?? start,
                items: inPeriod,
                total: inPeriod[inPeriod.length - 1]?.runningTotalHours ?? 0,
            };
        });
    };

    const parseMonth = () => {
        const [year, month] = monthValue.split("-").map(Number);
        return { year: year ?? 0, month: month ?? 0 };
    };

    const monthLabel = () => fmtMonth(`${monthValue}-01`);

    async function handlePreview() {
        setBusy("preview");
        setError(null);
        setMessage(null);

        try {
            const { year, month } = parseMonth();
            setResult(await previewAccrual(year, month));
        } catch (err) {
            setError(errorMessage(err, "Forhåndsvisningen kunne ikke hentes."));
        } finally {
            setBusy(null);
        }
    }

    async function handleRun() {
        if (!window.confirm(`Kør optjening for ${monthLabel()}?`)) return;

        setBusy("run");
        setError(null);
        setMessage(null);

        try {
            const { year, month } = parseMonth();
            setResult(await runAccrual(year, month));
            setMessage(`Optjeningen for ${monthLabel()} er kørt.`);
            setHistory(await getMyAccrual());
        } catch (err) {
            setError(errorMessage(err, "Optjeningen kunne ikke køres."));
        } finally {
            setBusy(null);
        }
    }

    return (
        <PageShell
            title="Optjening af ferie"
            subtitle="Månedlig optjening af ferietimer"
            intro="Se hvordan din ferie er optjent måned for måned. Systemejeren kan forhåndsvise og køre en måneds optjening."
            activeNav="optjening"
        >
            <main className="mp__grid">
                {error && (
                    <section className="mp__card mp__card--wide" style={card}>
                        <p className="mp__note" role="alert" style={{ color: c.accent }}>{error}</p>
                    </section>
                )}

                {ACCOUNTS.map((account) => {
                    const periods = periodsFor(account);

                    return (
                        <section key={account} className="mp__card" style={card}>
                            <h2>{ACCOUNT_LABELS[account]}</h2>

                            <div className="mp__stat">
                                <span style={{ color: c.muted }}>Optjent i nyeste periode</span>
                                <strong style={{ color: c.primary }}>{fmtHours(periods[0]?.total ?? 0)}</strong>
                            </div>

                            {periods.length === 0 && (
                                <p className="mp__empty" style={{ color: c.muted }}>Ingen optjening registreret endnu.</p>
                            )}

                            {periods.map((period) => (
                                <div key={period.start} className="mp__period" style={{ borderColor: c.border }}>
                                    <h3>Optjent {fmtDate(period.start)} – {fmtDate(period.end)}</h3>
                                    <ul className="mp__list mp__list--scroll">
                                        {[...period.items].reverse().map((item) => (
                                            <li key={item.month} style={{ borderColor: c.border }}>
                                                <span>{fmtMonth(item.month)}</span>
                                                <span>+{fmtHours(item.hours)} · i alt {fmtHours(item.runningTotalHours)}</span>
                                            </li>
                                        ))}
                                    </ul>
                                </div>
                            ))}
                        </section>
                    );
                })}

                {isSystemOwner && (
                    <section className="mp__card mp__card--wide" style={card}>
                        <h2>Kør månedlig optjening</h2>

                        <p className="mp__note" style={{ color: c.muted }}>
                            Optjeningen kører automatisk. Her kan du forhåndsvise eller køre en bestemt måned.
                            Det er sikkert at køre samme måned igen, da allerede krediterede måneder springes over.
                        </p>

                        <div className="mp__toolbar">
                            <label className="mp__field">
                                Måned
                                <input
                                    type="month"
                                    value={monthValue}
                                    max={currentMonthValue()}
                                    onChange={(event) => setMonthValue(event.target.value)}
                                    style={field}
                                />
                            </label>

                            <div className="mp__tabs">
                                <button type="button" className="mp__btn" disabled={busy !== null || !monthIsValid}
                                        onClick={handlePreview} style={{ background: c.accentSoft, color: c.accent }}>
                                    {busy === "preview" ? "Henter..." : "Forhåndsvis"}
                                </button>
                                <button type="button" className="mp__btn" disabled={busy !== null || !monthIsValid}
                                        onClick={handleRun} style={{ background: c.primary, color: c.surface }}>
                                    {busy === "run" ? "Kører..." : "Kør optjening"}
                                </button>
                            </div>
                        </div>

                        {message && <p className="mp__note" role="status" style={{ color: c.text }}>{message}</p>}

                        {result && (
                            <>
                                <div className="mp__totals">
                                    <Row label={result.dryRun ? "Ville blive krediteret" : "Krediteret"}>
                                        {result.dryRun ? result.wouldCredit : result.credited}
                                    </Row>
                                    <Row label="Allerede krediteret">{result.alreadyCredited}</Row>
                                    <Row label="Sprunget over">{result.skipped}</Row>
                                    <Row label="Fejlede">{result.failed}</Row>
                                    <Row label="Timer i alt">{fmtHours(result.totalHours)}</Row>
                                </div>

                                <ul className="mp__list mp__list--scroll">
                                    {result.lines.map((line) => (
                                        <li key={`${line.employeeId}-${line.holidayType}`} style={{ borderColor: c.border }}>
                                            <span>{line.employeeName} · {ACCOUNT_LABELS[line.holidayType] ?? line.holidayType}</span>
                                            <span style={{ color: line.status === "Failed" ? c.accent : c.text }}>
                                                {fmtHours(line.hours)} · {STATUS_LABELS[line.status] ?? line.status}
                                                {line.status === "Failed" && line.message ? ` (${line.message})` : ""}
                                            </span>
                                        </li>
                                    ))}
                                </ul>
                            </>
                        )}
                    </section>
                )}
            </main>
        </PageShell>
    );
}

export default AccrualPage;