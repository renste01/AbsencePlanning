import { useEffect, useRef, useState, type ReactNode } from "react";
import { BE_COLOURS as COLOURS } from "@/Colours.tsx";
import PageShell from "../Components/PageShell.tsx";
import "../index.css";
import { Link } from "react-router";
import {
    getMyVacationRequests,
    requestVacationCancellation,
    type EmployeeVacationRequest,
} from "../Api/employeeVacationRequests.ts";

const fmt = (iso: string) =>
    new Date(iso).toLocaleDateString("da-DK", { day: "numeric", month: "short", year: "numeric" });

const statusLabel = (request: EmployeeVacationRequest) => {
    if (request.requestStatus === "CancellationRequested") return "Afventer annullering";
    if (request.requestStatus === "Cancelled") return "Annulleret";
    if (request.requestStatus === "Pending") return "Afventer godkendelse";
    if (request.requestStatus === "Approved") return "Godkendt";
    if (request.requestStatus === "Rejected") return "Afvist";
    return request.requestStatus;
};

function Icon({ size = 20, stroke = 1.6, children }: { size?: number; stroke?: number; children: ReactNode }) {
    return (
        <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor"
             strokeWidth={stroke} strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
            {children}
        </svg>
    );
}


const CalIcon = (p: { size?: number; stroke?: number }) => <Icon {...p}><rect x="3" y="4" width="18" height="18" rx="2" /><path d="M16 2v4M8 2v4M3 10h18" /></Icon>;
const CalPlusIcon = (p: { size?: number; stroke?: number }) => <Icon {...p}><rect x="3" y="4" width="18" height="18" rx="2" /><path d="M16 2v4M8 2v4M3 10h18M12 14v4M10 16h4" /></Icon>;
const ListIcon = (p: { size?: number; stroke?: number }) => <Icon {...p}><path d="M8 6h13M8 12h13M8 18h13M3 6h.01M3 12h.01M3 18h.01" /></Icon>;


export function MainPage() {
    // TODO: hent fra backend
    const company = "Din virksomhed";

    const listDialog = useRef<HTMLDialogElement>(null);
    const [requests, setRequests] = useState<EmployeeVacationRequest[]>([]);
    const [loadingRequests, setLoadingRequests] = useState(true);
    const [requestError, setRequestError] = useState<string | null>(null);
    const [cancellingId, setCancellingId] = useState<number | null>(null);

    const loadRequests = async () => {
        setRequestError(null);
        try {
            setRequests(await getMyVacationRequests());
        } catch (error) {
            setRequestError(error instanceof Error ? error.message : "Anmodningerne kunne ikke hentes.");
        } finally {
            setLoadingRequests(false);
        }
    };

    useEffect(() => {
        void loadRequests();
    }, []);

    const cancelRequest = async (id: number) => {
        setCancellingId(id);
        setRequestError(null);
        try {
            await requestVacationCancellation(id);
            await loadRequests();
        } catch (error) {
            setRequestError(error instanceof Error ? error.message : "Annulleringen kunne ikke anmodes.");
        } finally {
            setCancellingId(null);
        }
    };

    const c = COLOURS;
    const tile = { background: c.surface, borderColor: c.border, color: c.text };
    const chip = { background: c.bg, borderColor: c.border, color: c.text };

    return (
        <PageShell
            title="Overblik"
            subtitle={company}
            intro="Fra overblikket kan du nemt navigere mellem de forskellige funktioner."
            activeNav={null}
        >
            <main className="mp__grid">
                <a href="/anmod-ferie" className="mp__tile" style={tile}>
                    <span style={{ color: c.accent }}><CalPlusIcon size={52} stroke={0.9} /></span>
                    <span className="mp__tile-title">Anmod om ferie</span>
                    <span className="mp__tile-sub" style={{ color: c.muted }}>Send en ferieanmodning til din leder</span>
                </a>

                <button type="button" className="mp__tile" style={tile} onClick={() => listDialog.current?.showModal()}>
                    <span style={{ color: c.primary }}><ListIcon size={52} stroke={0.9} /></span>
                    <span className="mp__tile-title">Mine anmodninger</span>
                    <span className="mp__tile-sub" style={{ color: c.muted }}>Se status på dine ferieanmodninger</span>
                </button>

                <Link to="/kalender" className="mp__tile" style={tile}>
                    <span style={{ color: c.primary }}><CalIcon size={52} stroke={0.9} /></span>
                    <span className="mp__tile-title">Fælles kalender</span>
                    <span className="mp__tile-sub" style={{ color: c.muted }}>Se hvem der har ferie og fravær</span>
                </Link>
            </main>

            <dialog ref={listDialog} className="mp__dialog" style={tile} aria-labelledby="list-title">
                <div className="mp__dialog-head">
                    <h2 id="list-title">Mine anmodninger</h2>
                    <button type="button" className="mp__chip" style={chip} onClick={() => listDialog.current?.close()}>Luk</button>
                </div>
                {requests.length === 0 ? (
                    <p style={{ color: c.muted }}>
                        {loadingRequests ? "Henter anmodninger..." : "Du har ingen anmodninger endnu."}
                    </p>
                ) : (
                    <ul className="mp__list">
                        {requests.map((request) => (
                            <li key={request.vacationRequestId} style={{ borderColor: c.border }}>
                                <span>
                                    {fmt(request.startDate)} – {fmt(request.endDate)} ({request.totalDays} {request.totalDays === 1 ? "dag" : "dage"})
                                    {request.rejectionReason && <><br />Begrundelse: {request.rejectionReason}</>}
                                    {request.cancellationStatus === "Rejected" && request.requestStatus === "Approved" && (
                                        <><br />Annullering afvist{request.cancellationRejectionReason ? `: ${request.cancellationRejectionReason}` : ""}</>
                                    )}
                                </span>
                                <span className="mp__status" style={{ background: c.accentSoft, color: c.accent }}>
                                    {statusLabel(request)}
                                </span>
                                {request.requestStatus === "Approved" && request.cancellationStatus !== "Pending" && (
                                    <button
                                        type="button"
                                        className="mp__btn"
                                        disabled={cancellingId === request.vacationRequestId}
                                        onClick={() => void cancelRequest(request.vacationRequestId)}
                                        style={{ background: c.bg, color: c.text }}
                                    >
                                        {cancellingId === request.vacationRequestId ? "Sender..." : "Anmod om annullering"}
                                    </button>
                                )}
                            </li>
                        ))}
                    </ul>
                )}
                {requestError && <p role="alert" style={{ color: c.accent }}>{requestError}</p>}
            </dialog>
        </PageShell>
    );
}

export default MainPage;