import { useEffect, useState, type FormEvent } from "react";
import { BE_COLOURS as COLOURS } from "@/Colours.tsx";
import { PageShell } from "@/Components/PageShell.tsx";
import {
    getMyVacationBalance,
    getMyVacationTransfers,
    getVacationProjection,
    requestVacationTransfer,
    type VacationBalance,
    type VacationProjection,
    type VacationTransferRequest,
} from "@/Api/vacationBalance.ts";
import "../index.css";

const ACCOUNT_LABELS: Record<string, string> = {
    Weeks1to5: "Uge 1-5 (Ferieloven)",
    Week6: "6. ferieuge (KL-aftalen)",
};

const STATUS_LABELS: Record<string, string> = {
    Pending: "Afventer behandling",
    Approved: "Godkendt",
    Rejected: "Afvist",
};

const defaultTargetDate = () => {
    const now = new Date();
    const today = new Date(now.getFullYear(), now.getMonth(), now.getDate());
    const decemberEnd = new Date(now.getFullYear(), 11, 31);
    const target = decemberEnd < today ? new Date(now.getFullYear() + 1, 11, 31) : decemberEnd;
    return `${target.getFullYear()}-${String(target.getMonth() + 1).padStart(2, "0")}-${String(target.getDate()).padStart(2, "0")}`;
};

const todayIso = () => {
    const now = new Date();
    return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, "0")}-${String(now.getDate()).padStart(2, "0")}`;
};

const fmtDate = (iso: string) =>
    new Date(`${iso.slice(0, 10)}T00:00:00`).toLocaleDateString("da-DK", {
        day: "numeric",
        month: "short",
        year: "numeric",
    });

const fmtHours = (hours: number) =>
    `${hours.toLocaleString("da-DK", { minimumFractionDigits: 2, maximumFractionDigits: 2 })} t`;

type PeriodOption = {
    id: number;
    holidayType: string;
    earnedFrom: string;
    earnedTo: string;
    remainingHours: number;
};

function periodLabel(period: PeriodOption) {
    return `${ACCOUNT_LABELS[period.holidayType] ?? period.holidayType} · ${fmtDate(period.earnedFrom)} – ${fmtDate(period.earnedTo)}`;
}

export function VacationBalancePage() {
    const [balance, setBalance] = useState<VacationBalance | null>(null);
    const [projection, setProjection] = useState<VacationProjection | null>(null);
    const [transfers, setTransfers] = useState<VacationTransferRequest[]>([]);
    const [targetDate, setTargetDate] = useState(defaultTargetDate);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const [projectionError, setProjectionError] = useState<string | null>(null);
    const [fromBalanceId, setFromBalanceId] = useState("");
    const [toBalanceId, setToBalanceId] = useState("");
    const [transferHours, setTransferHours] = useState("");
    const [transferBusy, setTransferBusy] = useState(false);
    const [transferError, setTransferError] = useState<string | null>(null);
    const [transferMessage, setTransferMessage] = useState<string | null>(null);

    useEffect(() => {
        let cancelled = false;
        setLoading(true);
        Promise.all([getMyVacationBalance(), getMyVacationTransfers()])
            .then(([nextBalance, nextTransfers]) => {
                if (!cancelled) {
                    setBalance(nextBalance);
                    setTransfers(nextTransfers);
                    setError(null);
                }
            })
            .catch((cause: unknown) => {
                if (!cancelled) {
                    setError(cause instanceof Error ? cause.message : "Feriesaldoet kunne ikke hentes.");
                }
            })
            .finally(() => {
                if (!cancelled) setLoading(false);
            });

        return () => {
            cancelled = true;
        };
    }, []);

    useEffect(() => {
        if (!targetDate) {
            setProjection(null);
            return;
        }

        let cancelled = false;
        getVacationProjection(targetDate)
            .then((result) => {
                if (!cancelled) {
                    setProjection(result);
                    setProjectionError(null);
                }
            })
            .catch((cause: unknown) => {
                if (!cancelled) {
                    setProjection(null);
                    setProjectionError(cause instanceof Error ? cause.message : "Prognosen kunne ikke hentes.");
                }
            });

        return () => {
            cancelled = true;
        };
    }, [targetDate]);

    const periods: PeriodOption[] = (balance?.accounts ?? []).flatMap((account) =>
        account.periods.map((period) => ({
            id: period.vacationBalanceId,
            holidayType: account.holidayType,
            earnedFrom: period.earnedFrom,
            earnedTo: period.earnedTo,
            remainingHours: period.remainingHours,
        }))
    );
    const from = periods.find((period) => String(period.id) === fromBalanceId);
    const eligibleSources = periods.filter((period) => period.remainingHours > 0);
    const eligibleTargets = from
        ? periods.filter((period) =>
            period.holidayType === from.holidayType && period.earnedFrom > from.earnedFrom)
        : [];
    const projections = new Map((projection?.accounts ?? []).map((account) => [account.holidayType, account]));

    const c = COLOURS;
    const field = { background: c.surface, borderColor: c.border, color: c.text };
    const card = { background: c.surface, borderColor: c.border };

    const submitTransfer = async (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();
        setTransferError(null);
        setTransferMessage(null);

        const hours = Number(transferHours);
        if (!fromBalanceId || !toBalanceId || !Number.isFinite(hours) || hours <= 0) {
            setTransferError("Vælg perioder og angiv et timetal større end 0.");
            return;
        }

        setTransferBusy(true);
        try {
            await requestVacationTransfer(Number(fromBalanceId), Number(toBalanceId), hours);
            const [nextBalance, nextTransfers] = await Promise.all([
                getMyVacationBalance(),
                getMyVacationTransfers(),
            ]);
            setBalance(nextBalance);
            setTransfers(nextTransfers);
            setFromBalanceId("");
            setToBalanceId("");
            setTransferHours("");
            setTransferMessage("Overførselsanmodningen er sendt til behandling.");
        } catch (cause) {
            setTransferError(cause instanceof Error ? cause.message : "Overførslen kunne ikke anmodes.");
        } finally {
            setTransferBusy(false);
        }
    };

    return (
        <PageShell
            title="Feriesaldo"
            subtitle="Overblik over dine feriekonti"
            intro="Se dine aktuelle feriesaldi og prognosen på en fremtidig dato."
            activeNav="feriesaldo"
        >
            {loading && <p className="mp__note" style={{ color: c.muted }}>Henter feriesaldo...</p>}
            {error && <p className="mp__note" role="alert" style={{ color: c.accent }}>{error}</p>}

            {balance && (
                <main className="mp__grid">
                    {balance.accounts.map((account) => (
                        <section key={account.holidayType} className="mp__card" style={card}>
                            <h2>{ACCOUNT_LABELS[account.holidayType] ?? account.holidayType}</h2>
                            <div className="mp__stat">
                                <span style={{ color: c.muted }}>Kan afholdes nu</span>
                                <strong style={{ color: account.availableHours < 0 ? c.accent : c.primary }}>
                                    {fmtHours(account.availableHours)}
                                </strong>
                            </div>

                            {account.periods.length === 0 && (
                                <p className="mp__note" style={{ color: c.muted }}>Ingen perioder registreret.</p>
                            )}

                            {account.periods.map((period) => (
                                <div key={period.vacationBalanceId} className="mp__period" style={{ borderColor: c.border }}>
                                    <h3>Optjent {fmtDate(period.earnedFrom)} – {fmtDate(period.earnedTo)}</h3>
                                    <p className="mp__note" style={{ color: c.muted }}>
                                        {period.isUsableNow
                                            ? `Kan afholdes til og med ${fmtDate(period.usableTo)}`
                                            : `Kan først afholdes fra ${fmtDate(period.usableFrom)}`}
                                    </p>
                                    {period.expiresSoon && (
                                        <p className="mp__note" style={{ color: c.accent }}>
                                            Saldoen udløber snart.
                                        </p>
                                    )}
                                    <div className="mp__totals">
                                        <div><span style={{ color: c.muted }}>Optjent</span><strong>{fmtHours(period.earnedHours)}</strong></div>
                                        <div><span style={{ color: c.muted }}>Overført</span><strong>{fmtHours(period.transferredHours)}</strong></div>
                                        <div><span style={{ color: c.muted }}>Afholdt</span><strong>{fmtHours(period.usedHours)}</strong></div>
                                        <div><span style={{ color: c.muted }}>Planlagt</span><strong>{fmtHours(period.plannedHours)}</strong></div>
                                        <div>
                                            <span style={{ color: c.muted }}>Tilbage</span>
                                            <strong style={{ color: period.remainingHours < 0 ? c.accent : c.text }}>
                                                {fmtHours(period.remainingHours)}
                                            </strong>
                                        </div>
                                    </div>
                                </div>
                            ))}
                        </section>
                    ))}

                    <section className="mp__card mp__card--wide" style={card}>
                        <h2>Saldo på en fremtidig dato</h2>
                        <label className="mp__field">
                            Vælg dato
                            <input
                                type="date"
                                value={targetDate}
                                min={todayIso()}
                                onChange={(event) => setTargetDate(event.target.value)}
                                style={field}
                            />
                        </label>
                        {projectionError && <p className="mp__note" role="alert" style={{ color: c.accent }}>{projectionError}</p>}
                        {projection && (
                            <div className="mp__projection">
                                {balance.accounts.map((account) => {
                                    const result = projections.get(account.holidayType);
                                    if (!result) return null;

                                    return (
                                        <div key={account.holidayType} className="mp__result" style={{ borderColor: c.border }}>
                                            <span style={{ color: c.muted }}>
                                                {ACCOUNT_LABELS[account.holidayType] ?? account.holidayType}
                                            </span>
                                            <strong style={{ color: result.projectedHours < 0 ? c.accent : c.primary }}>
                                                {fmtHours(result.projectedHours)}
                                            </strong>
                                            <span style={{ color: c.muted }}>
                                                Svarer til ca. {result.approximateWorkingDays} hele arbejdsdage
                                            </span>
                                            {result.expiringHours > 0 && (
                                                <p className="mp__note" style={{ color: c.accent }}>
                                                    {fmtHours(result.expiringHours)} udløber inden denne dato.
                                                </p>
                                            )}
                                        </div>
                                    );
                                })}
                            </div>
                        )}
                    </section>

                    <section className="mp__card mp__card--wide" style={card}>
                        <h2>Anmod om overførsel mellem perioder</h2>
                        {eligibleSources.length === 0 ? (
                            <p className="mp__note" style={{ color: c.muted }}>Der er ingen perioder med timer til overførsel.</p>
                        ) : (
                            <form className="mp__grid" onSubmit={submitTransfer}>
                                <label className="mp__field">
                                    Fra periode
                                    <select
                                        value={fromBalanceId}
                                        onChange={(event) => {
                                            setFromBalanceId(event.target.value);
                                            setToBalanceId("");
                                        }}
                                        style={field}
                                        required
                                    >
                                        <option value="">Vælg periode</option>
                                        {eligibleSources.map((period) => (
                                            <option key={period.id} value={period.id}>
                                                {periodLabel(period)} · {fmtHours(period.remainingHours)} tilbage
                                            </option>
                                        ))}
                                    </select>
                                </label>
                                <label className="mp__field">
                                    Til periode
                                    <select
                                        value={toBalanceId}
                                        onChange={(event) => setToBalanceId(event.target.value)}
                                        style={field}
                                        required
                                        disabled={!from}
                                    >
                                        <option value="">Vælg senere periode</option>
                                        {eligibleTargets.map((period) => (
                                            <option key={period.id} value={period.id}>{periodLabel(period)}</option>
                                        ))}
                                    </select>
                                </label>
                                {from && eligibleTargets.length === 0 && (
                                    <p className="mp__note" style={{ color: c.muted }}>
                                        Der er ingen senere periode på denne feriekonto at overføre til.
                                    </p>
                                )}
                                <label className="mp__field">
                                    Timer
                                    <input
                                        type="number"
                                        min="0.01"
                                        step="0.01"
                                        value={transferHours}
                                        onChange={(event) => setTransferHours(event.target.value)}
                                        style={field}
                                        required
                                    />
                                </label>
                                <button className="mp__btn" type="submit" disabled={transferBusy || eligibleTargets.length === 0}
                                        style={{ background: c.primary, color: c.surface }}>
                                    {transferBusy ? "Sender..." : "Send anmodning"}
                                </button>
                                {transferError && <p role="alert" style={{ color: c.accent }}>{transferError}</p>}
                                {transferMessage && <p role="status" style={{ color: c.text }}>{transferMessage}</p>}
                            </form>
                        )}
                    </section>

                    <section className="mp__card mp__card--wide" style={card}>
                        <h2>Dine overførselsanmodninger</h2>
                        {transfers.length === 0 ? (
                            <p className="mp__note" style={{ color: c.muted }}>Ingen overførselsanmodninger endnu.</p>
                        ) : (
                            <ul className="mp__list">
                                {transfers.map((transfer) => (
                                    <li key={transfer.vacationTransferRequestId} style={{ borderColor: c.border }}>
                                        <span>
                                            {ACCOUNT_LABELS[transfer.holidayType] ?? transfer.holidayType}: {fmtHours(transfer.hours)} fra {fmtDate(transfer.fromPeriodStart)} til {fmtDate(transfer.toPeriodStart)}
                                            {transfer.rejectionReason && <><br />Begrundelse: {transfer.rejectionReason}</>}
                                        </span>
                                        <span className="mp__status" style={{ background: c.accentSoft, color: c.accent }}>
                                            {STATUS_LABELS[transfer.status] ?? transfer.status}
                                        </span>
                                    </li>
                                ))}
                            </ul>
                        )}
                    </section>
                </main>
            )}
        </PageShell>
    );
}

export default VacationBalancePage;
