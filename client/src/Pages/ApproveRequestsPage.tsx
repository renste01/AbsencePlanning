import { useEffect, useState, type ReactNode } from "react";
import { BE_COLOURS as COLOURS } from "@/Colours.tsx";
import { PageShell } from "@/Components/PageShell.tsx";
import "../index.css";

type Kind = "vacation" | "cancellation" | "transfer";
type ViewMode = "pending" | "processed";

type WarningDto = {
    code: string;
    message: string;
    blocking: boolean;
};

type ApprovalItem = {
    kind: Kind;
    id: number;
    employeeId: number;
    employeeName: string;
    employeeEmail: string;
    holidayType: string;
    startDate: string | null;
    endDate: string | null;
    days: number;
    hours: number;
    balanceBeforeHours: number | null;
    balanceAfterHours: number | null;
    absentColleagues: number | null;
    submittedAt: string;
    status: string;
    rejectionReason: string | null;
    processedAt: string | null;
    warnings: WarningDto[];
};

const ACCOUNT_LABELS: Record<string, string> = {
    Weeks1to5: "Uge 1-5 (Ferieloven)",
    Week6: "6. ferieuge (KL-aftalen)",
};

const KIND_LABELS: Record<Kind, string> = {
    vacation: "Ferieanmodning",
    cancellation: "Annullering af ferie",
    transfer: "Overførsel af ferie",
};

const STATUS_LABELS: Record<string, string> = {
    Pending: "Afventer",
    Approved: "Godkendt",
    Rejected: "Afvist",
    CancellationRequested: "Afventer annullering",
    Cancelled: "Annulleret",
};

const fmtDate = (iso: string) =>
    new Date(iso).toLocaleDateString("da-DK", { day: "numeric", month: "short", year: "numeric" });

const fmtHours = (hours: number) =>
    `${hours.toLocaleString("da-DK", { minimumFractionDigits: 2, maximumFractionDigits: 2 })} t`;

function Row({ label, children }: { label: string; children: ReactNode }) {
    return (
        <div>
            <span style={{ color: COLOURS.muted }}>{label}</span>
            <strong>{children}</strong>
        </div>
    );
}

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

export function ApproveRequestsPage() {
    const accountantUserAccountId = Number(localStorage.getItem("absencePlanning_user_id"));

    const [requests, setRequests] = useState<ApprovalItem[]>([]);
    const [loading, setLoading] = useState(true);
    const [loadError, setLoadError] = useState<string | null>(null);
    const [typeFilter, setTypeFilter] = useState<"alle" | Kind>("alle");
    const [view, setView] = useState<ViewMode>("pending");
    const [rejectingKey, setRejectingKey] = useState<string | null>(null);
    const [reason, setReason] = useState("");
    const [reasonMissing, setReasonMissing] = useState(false);
    const [actionError, setActionError] = useState<string | null>(null);

    const c = COLOURS;
    const field = { background: c.surface, borderColor: c.border, color: c.text };
    const card = { background: c.surface, borderColor: c.border };

    const key = (item: ApprovalItem) => `${item.kind}:${item.id}`;

    const loadRequests = async (targetView: ViewMode) => {
        setLoading(true);
        setLoadError(null);

        try {
            const res = await authedFetch(
                `/api/approvals?accountantUserAccountId=${accountantUserAccountId}&view=${targetView}`
            );

            if (!res.ok) throw new Error(await res.text());

            const data = (await res.json()) as ApprovalItem[];
            setRequests(data);
        } catch (err) {
            setLoadError(err instanceof Error ? err.message : "Kunne ikke hente anmodninger.");
            setRequests([]);
        } finally {
            setLoading(false);
        }
    };

    useEffect(() => {
        loadRequests(view);
        // eslint-disable-next-line react-hooks/exhaustive-deps
    }, [view]);

    const pendingCountLabel = view === "pending" ? requests.length : null;

    const visible = requests
        .filter((request) => typeFilter === "alle" || request.kind === typeFilter)
        .sort((a, b) =>
            view === "pending"
                ? a.submittedAt.localeCompare(b.submittedAt)
                : (b.processedAt ?? "").localeCompare(a.processedAt ?? "")
        );

    const decide = async (item: ApprovalItem, action: "approve" | "reject", reasonText?: string) => {
        setActionError(null);

        try {
            const body =
                action === "approve"
                    ? { accountantUserAccountId }
                    : { accountantUserAccountId, reason: reasonText };

            const res = await authedFetch(`/api/approvals/${item.kind}/${item.id}/${action}`, {
                method: "POST",
                body: JSON.stringify(body),
            });

            if (!res.ok) {
                const bodyText = await res.text();
                throw new Error(bodyText || "Handlingen kunne ikke gennemføres.");
            }

            setRejectingKey(null);
            setReason("");
            setReasonMissing(false);
            await loadRequests(view);
        } catch (err) {
            setActionError(err instanceof Error ? err.message : "Handlingen kunne ikke gennemføres.");
        }
    };

    const startReject = (item: ApprovalItem) => {
        setRejectingKey(key(item));
        setReason("");
        setReasonMissing(false);
        setActionError(null);
    };

    const cancelReject = () => {
        setRejectingKey(null);
        setReason("");
        setReasonMissing(false);
    };

    const confirmReject = (item: ApprovalItem) => {
        if (reason.trim() === "") {
            setReasonMissing(true);
            return;
        }
        decide(item, "reject", reason.trim());
    };

    const badgeStyle = (status: string) => {
        if (status === "Approved" || status === "Cancelled") return { background: c.primary, color: c.surface };
        if (status === "Rejected") return { background: c.accent, color: c.surface };
        return { background: c.accentSoft, color: c.accent };
    };

    const tabStyle = (active: boolean) =>
        active ? { background: c.primary, color: c.surface } : { background: c.accentSoft, color: c.accent };

    return (
        <PageShell
            title="Godkend anmodninger"
            subtitle="Behandl anmodninger fra medarbejdere"
            intro="Godkend eller afvis ferieanmodninger, annulleringer og overførsler. En afvisning kræver en begrundelse."
            activeNav={null}
        >
            <main className="mp__grid">
                <section className="mp__card mp__card--wide" style={card}>
                    <div className="mp__toolbar">
                        <div className="mp__tabs">
                            <button type="button" className="mp__btn" style={tabStyle(view === "pending")}
                                    onClick={() => setView("pending")}>
                                Afventer{pendingCountLabel !== null ? ` (${pendingCountLabel})` : ""}
                            </button>
                            <button type="button" className="mp__btn" style={tabStyle(view === "processed")}
                                    onClick={() => setView("processed")}>
                                Behandlede
                            </button>
                        </div>

                        <label className="mp__field">
                            Type
                            <select value={typeFilter} onChange={(event) => setTypeFilter(event.target.value as "alle" | Kind)}
                                    style={field}>
                                <option value="alle">Alle typer</option>
                                <option value="vacation">{KIND_LABELS.vacation}</option>
                                <option value="cancellation">{KIND_LABELS.cancellation}</option>
                                <option value="transfer">{KIND_LABELS.transfer}</option>
                            </select>
                        </label>
                    </div>
                </section>

                {actionError && (
                    <section className="mp__card mp__card--wide" style={card}>
                        <p role="alert" style={{ color: c.accent }}>{actionError}</p>
                    </section>
                )}

                {loading && (
                    <section className="mp__card mp__card--wide" style={card}>
                        <p className="mp__note" style={{ color: c.muted }}>Henter anmodninger...</p>
                    </section>
                )}

                {!loading && loadError && (
                    <section className="mp__card mp__card--wide" style={card}>
                        <p role="alert" style={{ color: c.accent }}>{loadError}</p>
                    </section>
                )}

                {!loading && !loadError && visible.length === 0 && (
                    <section className="mp__card mp__card--wide" style={card}>
                        <p className="mp__note" style={{ color: c.muted }}>Ingen anmodninger at vise.</p>
                    </section>
                )}

                {!loading && !loadError && visible.map((request) => {
                    const rejecting = rejectingKey === key(request);
                    const isPending = request.status === "Pending" || request.status === "CancellationRequested";

                    return (
                        <section key={key(request)} className="mp__card" style={card}>
                            <div className="mp__req-head">
                                <div>
                                    <h2>{request.employeeName}</h2>
                                    <p className="mp__note" style={{ color: c.muted }}>{request.employeeEmail}</p>
                                </div>
                                <span className="mp__badge" style={badgeStyle(request.status)}>
                                    {STATUS_LABELS[request.status] ?? request.status}
                                </span>
                            </div>

                            <div className="mp__totals">
                                <Row label="Type">{KIND_LABELS[request.kind]}</Row>
                                <Row label="Feriekonto">{ACCOUNT_LABELS[request.holidayType] ?? request.holidayType}</Row>
                                {request.startDate && request.endDate && (
                                    <Row label="Periode">{fmtDate(request.startDate)} – {fmtDate(request.endDate)}</Row>
                                )}
                                <Row label="Antal dage">{request.days}</Row>
                                <Row label="Timer">{fmtHours(request.hours)}</Row>
                                {request.balanceBeforeHours !== null && (
                                    <Row label="Saldo nu">{fmtHours(request.balanceBeforeHours)}</Row>
                                )}
                                {request.balanceAfterHours !== null && (
                                    <Row label="Saldo efter godkendelse">
                                        <span style={{ color: request.balanceAfterHours < 0 ? c.accent : c.text }}>
                                            {fmtHours(request.balanceAfterHours)}
                                        </span>
                                    </Row>
                                )}
                                {request.absentColleagues !== null && (
                                    <Row label="Kolleger fraværende i perioden">{request.absentColleagues}</Row>
                                )}
                                <Row label="Indsendt">{fmtDate(request.submittedAt)}</Row>
                            </div>

                            {request.warnings.length > 0 && (
                                <ul className="mp__errors" role="alert">
                                    {request.warnings.map((warning) => (
                                        <li key={warning.code} style={{ color: c.accent }}>{warning.message}</li>
                                    ))}
                                </ul>
                            )}

                            {isPending && !rejecting && (
                                <div className="mp__actions">
                                    <button type="button" className="mp__btn" onClick={() => decide(request, "approve")}
                                            style={{ background: c.primary, color: c.surface }}>
                                        Godkend
                                    </button>
                                    <button type="button" className="mp__btn" onClick={() => startReject(request)}
                                            style={{ background: c.accentSoft, color: c.accent }}>
                                        Afvis
                                    </button>
                                </div>
                            )}

                            {isPending && rejecting && (
                                <>
                                    <label className="mp__field">
                                        Begrundelse for afvisning
                                        <textarea rows={3} value={reason} onChange={(event) => setReason(event.target.value)}
                                                  style={field} />
                                    </label>
                                    {reasonMissing && (
                                        <p className="mp__note" role="alert" style={{ color: c.accent }}>
                                            Skriv en begrundelse, før du afviser anmodningen.
                                        </p>
                                    )}
                                    <div className="mp__actions">
                                        <button type="button" className="mp__btn" onClick={() => confirmReject(request)}
                                                style={{ background: c.accent, color: c.surface }}>
                                            Bekræft afvisning
                                        </button>
                                        <button type="button" className="mp__btn" onClick={cancelReject}
                                                style={{ background: c.accentSoft, color: c.accent }}>
                                            Fortryd
                                        </button>
                                    </div>
                                </>
                            )}

                            {!isPending && (
                                <>
                                    <p className="mp__note" style={{ color: c.muted }}>
                                        {STATUS_LABELS[request.status] ?? request.status}
                                        {request.processedAt ? ` den ${fmtDate(request.processedAt)}` : ""}
                                    </p>
                                    {request.rejectionReason && (
                                        <p className="mp__note" style={{ color: c.text }}>Begrundelse: {request.rejectionReason}</p>
                                    )}
                                </>
                            )}
                        </section>
                    );
                })}
            </main>
        </PageShell>
    );
}

export default ApproveRequestsPage;