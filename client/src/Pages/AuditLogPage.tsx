import { useEffect, useState } from "react";
import { BE_COLOURS as COLOURS } from "@/Colours.tsx";
import { PageShell } from "@/Components/PageShell.tsx";
import "../index.css";

type AuditEntry = {
    employeeName: string;
    approvedByName: string | null;
    startDate: string | null;
    endDate: string | null;
    hours: number;
    status: string;
};

const fmtDate = (iso: string) =>
    new Date(iso).toLocaleDateString("da-DK", { day: "numeric", month: "short", year: "numeric" });

const fmtHours = (hours: number) =>
    `${hours.toLocaleString("da-DK", { minimumFractionDigits: 2, maximumFractionDigits: 2 })} t`;

async function authedFetch(url: string) {
    const token = localStorage.getItem("absencePlanning_token");
    return fetch(url, { headers: { Authorization: `Bearer ${token}` } });
}

export function AuditLogPage() {
    const accountantUserAccountId = Number(localStorage.getItem("absencePlanning_user_id"));

    const [entries, setEntries] = useState<AuditEntry[]>([]);
    const [loading, setLoading] = useState(true);
    const [loadError, setLoadError] = useState<string | null>(null);
    const [search, setSearch] = useState("");

    const c = COLOURS;
    const field = { background: c.surface, borderColor: c.border, color: c.text };
    const card = { background: c.surface, borderColor: c.border };

    useEffect(() => {
        setLoading(true);
        setLoadError(null);

        authedFetch(
            `/api/approvals?accountantUserAccountId=${accountantUserAccountId}&view=processed&kind=vacation`
        )
            .then(async (res) => {
                if (!res.ok) throw new Error(await res.text());
                return res.json();
            })
            .then((data: AuditEntry[]) => {
                setEntries(data.filter((item) => item.status === "Approved"));
            })
            .catch((err) => {
                setLoadError(err instanceof Error ? err.message : "Kunne ikke hente revisionsloggen.");
                setEntries([]);
            })
            .finally(() => setLoading(false));
        // eslint-disable-next-line react-hooks/exhaustive-deps
    }, []);

    const query = search.trim().toLowerCase();
    const visible = entries.filter((entry) => {
        if (query === "") return true;
        return (
            entry.employeeName.toLowerCase().includes(query) ||
            (entry.approvedByName ?? "").toLowerCase().includes(query)
        );
    });

    return (
        <PageShell
            title="Revisionslog"
            subtitle="Godkendte ferieanmodninger"
            intro="Oversigt over hvem der har fået godkendt ferie, og hvem der godkendte den."
            activeNav={null}
        >
            <main className="mp__grid">
                <section className="mp__card mp__card--wide" style={card}>
                    <label className="mp__field">
                        Søg
                        <input
                            type="text"
                            value={search}
                            onChange={(event) => setSearch(event.target.value)}
                            placeholder="Søg på medarbejder eller godkender"
                            style={field}
                        />
                    </label>
                </section>

                {loading && (
                    <section className="mp__card mp__card--wide" style={card}>
                        <p className="mp__note" style={{ color: c.muted }}>Henter revisionslog...</p>
                    </section>
                )}

                {!loading && loadError && (
                    <section className="mp__card mp__card--wide" style={card}>
                        <p role="alert" style={{ color: c.accent }}>{loadError}</p>
                    </section>
                )}

                {!loading && !loadError && visible.length === 0 && (
                    <section className="mp__card mp__card--wide" style={card}>
                        <p className="mp__note" style={{ color: c.muted }}>Ingen godkendte anmodninger at vise.</p>
                    </section>
                )}

                {!loading && !loadError && visible.length > 0 && (
                    <section className="mp__card mp__card--wide" style={card}>
                        <ul className="mp__list">
                            {visible.map((entry, index) => (
                                <li key={index} style={{ borderColor: c.border }}>
                                    <span>{entry.employeeName}</span>
                                    <span>{entry.startDate && entry.endDate ? `${fmtDate(entry.startDate)} – ${fmtDate(entry.endDate)}` : ""}</span>
                                    <span>{fmtHours(entry.hours)}</span>
                                    <span style={{ color: c.muted }}>Godkendt af {entry.approvedByName ?? "—"}</span>
                                </li>
                            ))}
                        </ul>
                    </section>
                )}
            </main>
        </PageShell>
    );
}

export default AuditLogPage;