import {useEffect, useMemo, useState, type FormEvent} from "react";
import {BE_COLOURS as COLOURS} from "@/Colours.tsx";
import {PageShell} from "@/Components/PageShell.tsx";
import {
    getApprovedVacationRequests,
    getVacationObstacleDays,
    registerVacationObstacle,
    type ApprovedVacationRequest,
    type VacationObstacleDay,
} from "../Api/vacationObstacle.ts";
import "../index.css";

type ObstacleSelection = {
    illness: boolean;
    parentalLeave: boolean;
    strike: boolean;
    other: boolean;
};

const EMPTY_SELECTION: ObstacleSelection = {
    illness: false,
    parentalLeave: false,
    strike: false,
    other: false,
};

const HOLIDAY_LABELS: Record<string, string> = {
    Weeks1to5: "Uge 1-5 (Ferieloven)",
    Week6: "6. ferieuge (KL-aftalen)",
};

const fmtDate = (iso: string) => {
    const [year, month, day] = iso.slice(0, 10).split("-").map(Number);
    return new Date(year ?? 1970, (month ?? 1) - 1, day ?? 1)
        .toLocaleDateString("da-DK", {day: "numeric", month: "short", year: "numeric"});
};

const fmtHours = (hours: number) =>
    `${hours.toLocaleString("da-DK", {minimumFractionDigits: 2, maximumFractionDigits: 2})} t`;

const errorMessage = (error: unknown, fallback: string) =>
    error instanceof Error ? error.message : fallback;

function obstacleLabels(day: VacationObstacleDay): string[] {
    const labels: string[] = [];
    if (day.illness) labels.push("Sygdom");
    if (day.parentalLeave) labels.push("Forældreorlov");
    if (day.strike) labels.push("Strejke");
    if (day.other) labels.push(`Andet${day.otherReason ? `: ${day.otherReason}` : ""}`);
    return labels;
}

export function RegisterVacationObstaclePage() {
    const accountantUserAccountId = Number(localStorage.getItem("absencePlanning_user_id"));
    const [requests, setRequests] = useState<ApprovedVacationRequest[]>([]);
    const [selectedRequest, setSelectedRequest] = useState<ApprovedVacationRequest | null>(null);
    const [history, setHistory] = useState<VacationObstacleDay[]>([]);
    const [selection, setSelection] = useState<ObstacleSelection>(EMPTY_SELECTION);
    const [date, setDate] = useState("");
    const [otherReason, setOtherReason] = useState("");
    const [documentationShown, setDocumentationShown] = useState(false);
    const [weekSixSpecialCase, setWeekSixSpecialCase] = useState(false);
    const [doctorNoteRequested, setDoctorNoteRequested] = useState(false);
    const [loadingRequests, setLoadingRequests] = useState(true);
    const [loadingHistory, setLoadingHistory] = useState(false);
    const [submitting, setSubmitting] = useState(false);
    const [loadError, setLoadError] = useState<string | null>(null);
    const [historyError, setHistoryError] = useState<string | null>(null);
    const [submitError, setSubmitError] = useState<string | null>(null);
    const [success, setSuccess] = useState<string | null>(null);

    const c = COLOURS;
    const card = {background: c.surface, borderColor: c.border};
    const field = {background: c.surface, borderColor: c.border, color: c.text};
    const hasObstacle = Object.values(selection).some(Boolean);
    const isWeekSix = selectedRequest?.holidayType === "Week6";

    useEffect(() => {
        let cancelled = false;
        setLoadingRequests(true);
        setLoadError(null);

        getApprovedVacationRequests(accountantUserAccountId)
            .then((data) => {
                if (!cancelled) setRequests(data);
            })
            .catch((error: unknown) => {
                if (!cancelled) setLoadError(errorMessage(error, "Ferieanmodningerne kunne ikke hentes."));
            })
            .finally(() => {
                if (!cancelled) setLoadingRequests(false);
            });

        return () => {
            cancelled = true;
        };
    }, [accountantUserAccountId]);

    useEffect(() => {
        if (!selectedRequest) {
            setHistory([]);
            return;
        }

        let cancelled = false;
        setLoadingHistory(true);
        setHistory([]);
        setHistoryError(null);
        setSubmitError(null);
        setSuccess(null);

        getVacationObstacleDays(selectedRequest.id)
            .then((days) => {
                if (!cancelled) setHistory(days);
            })
            .catch((error: unknown) => {
                if (!cancelled) setHistoryError(errorMessage(error, "Historikken kunne ikke hentes."));
            })
            .finally(() => {
                if (!cancelled) setLoadingHistory(false);
            });

        return () => {
            cancelled = true;
        };
    }, [selectedRequest]);

    const employeeGroups = useMemo(() => {
        const groups = new Map<number, {
            employeeId: number;
            employeeName: string;
            employeeEmail: string;
            requests: ApprovedVacationRequest[];
        }>();

        for (const request of requests) {
            const group = groups.get(request.employeeId) ?? {
                employeeId: request.employeeId,
                employeeName: request.employeeName,
                employeeEmail: request.employeeEmail,
                requests: [],
            };
            group.requests.push(request);
            groups.set(request.employeeId, group);
        }

        return [...groups.values()].sort((a, b) => a.employeeName.localeCompare(b.employeeName, "da"));
    }, [requests]);

    const chooseRequest = (request: ApprovedVacationRequest) => {
        setSelectedRequest(request);
        setDate("");
        setSelection(EMPTY_SELECTION);
        setOtherReason("");
        setDocumentationShown(false);
        setWeekSixSpecialCase(false);
        setDoctorNoteRequested(false);
    };

    const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();
        if (!selectedRequest || !date || !hasObstacle) return;

        setSubmitting(true);
        setSubmitError(null);
        setSuccess(null);

        try {
            const days = await registerVacationObstacle({
                vacationRequestId: selectedRequest.id,
                dates: [date],
                ...selection,
                otherReason: selection.other ? otherReason.trim() : null,
                documentationShown: selection.illness && documentationShown,
                weekSixSpecialCase: isWeekSix && selection.illness && weekSixSpecialCase,
                doctorNoteRequested: isWeekSix && selection.illness && doctorNoteRequested,
            });
            setHistory(days);
            setDate("");
            setSelection(EMPTY_SELECTION);
            setOtherReason("");
            setDocumentationShown(false);
            setWeekSixSpecialCase(false);
            setDoctorNoteRequested(false);
            setSuccess("Feriehindringen er registreret.");
        } catch (error) {
            setSubmitError(errorMessage(error, "Feriehindringen kunne ikke registreres."));
        } finally {
            setSubmitting(false);
        }
    };

    return (
        <PageShell
            title="Registrer feriehindring"
            subtitle="Registrering for godkendt ferie"
            intro="Vælg en medarbejders godkendte ferieanmodning for at registrere sygdom eller en anden feriehindring."
            activeNav={null}
        >
            <main className="mp__grid">
                <section className="mp__card mp__card--wide" style={card}>
                    <h2>Medarbejdere med godkendt ferie</h2>
                    <p className="mp__note" style={{color: c.muted}}>
                        Vælg medarbejderen og derefter den ferieanmodning, registreringen hører til.
                    </p>

                    {loadingRequests && <p className="mp__note" style={{color: c.muted}}>Henter ferieanmodninger...</p>}
                    {!loadingRequests && loadError && <p role="alert" style={{color: c.accent}}>{loadError}</p>}
                    {!loadingRequests && !loadError && employeeGroups.length === 0 && (
                        <p className="mp__note" style={{color: c.muted}}>Der er ingen godkendte ferieanmodninger at
                            vise.</p>
                    )}

                    {!loadingRequests && !loadError && employeeGroups.map((employee) => (
                        <details key={employee.employeeId}
                                 style={{borderTop: `1px solid ${c.border}`, padding: "12px 0"}}>
                            <summary style={{cursor: "pointer", color: c.text}}>
                                <span>
                                    <strong>{employee.employeeName}</strong>
                                    {employee.employeeEmail && (
                                        <span style={{color: c.muted}}> · {employee.employeeEmail}</span>
                                    )}
                                    <span style={{color: c.muted}}>
                                        {" "}· {employee.requests.length} {employee.requests.length === 1 ? "ferieanmodning" : "ferieanmodninger"}
                                    </span>
                                </span>
                            </summary>
                            <div style={{display: "grid", gap: 8, padding: "12px 0 0 20px"}}>
                                {employee.requests.map((request) => {
                                    const isSelected = selectedRequest?.id === request.id;
                                    return (
                                        <button
                                            key={request.id}
                                            type="button"
                                            className="mp__btn"
                                            onClick={() => chooseRequest(request)}
                                            style={{
                                                background: isSelected ? c.primary : c.accentSoft,
                                                color: isSelected ? c.surface : c.accent,
                                                textAlign: "left",
                                            }}
                                        >
                                            {request.startDate && request.endDate
                                                ? `${fmtDate(request.startDate)} – ${fmtDate(request.endDate)}`
                                                : "Datoer mangler"}
                                            {" · "}{HOLIDAY_LABELS[request.holidayType] ?? request.holidayType}
                                        </button>
                                    );
                                })}
                            </div>
                        </details>
                    ))}
                </section>

                {selectedRequest && (
                    <>
                        <section className="mp__card mp__card--wide" style={card}>
                            <h2>{selectedRequest.employeeName}</h2>
                            <p className="mp__note" style={{color: c.muted}}>
                                {selectedRequest.startDate && selectedRequest.endDate
                                    ? `${fmtDate(selectedRequest.startDate)} – ${fmtDate(selectedRequest.endDate)}`
                                    : "Datoer mangler"}
                                {" · "}{HOLIDAY_LABELS[selectedRequest.holidayType] ?? selectedRequest.holidayType}
                                {" · "}{selectedRequest.days} {selectedRequest.days === 1 ? "feriedag" : "feriedage"}
                            </p>
                            <form onSubmit={handleSubmit} className="mp__card"
                                  style={{...card, padding: 0, border: 0, boxShadow: "none"}}>
                                <label className="mp__field">
                                    Dato for feriehindring
                                    <input
                                        type="date"
                                        required
                                        max={selectedRequest.endDate ?? undefined}
                                        value={date}
                                        onChange={(event) => setDate(event.target.value)}
                                        style={field}
                                    />
                                </label>
                                {date && selectedRequest.startDate && date < selectedRequest.startDate && (
                                    <p className="mp__note" style={{color: c.muted}}>
                                        Datoen ligger før ferien starter. Registreringen ændrer ikke ferieanmodningen.
                                    </p>
                                )}

                                <fieldset style={{border: `1px solid ${c.border}`, borderRadius: 8, padding: 12}}>
                                    <legend>Type feriehindring</legend>
                                    <div style={{display: "grid", gap: 8}}>
                                        <label><input type="checkbox" checked={selection.illness}
                                                      onChange={(event) => setSelection({
                                                          ...selection,
                                                          illness: event.target.checked
                                                      })}/> Sygdom</label>
                                        <label><input type="checkbox" checked={selection.parentalLeave}
                                                      onChange={(event) => setSelection({
                                                          ...selection,
                                                          parentalLeave: event.target.checked
                                                      })}/> Forældreorlov</label>
                                        <label><input type="checkbox" checked={selection.strike}
                                                      onChange={(event) => setSelection({
                                                          ...selection,
                                                          strike: event.target.checked
                                                      })}/> Strejke</label>
                                        <label><input type="checkbox" checked={selection.other}
                                                      onChange={(event) => setSelection({
                                                          ...selection,
                                                          other: event.target.checked
                                                      })}/> Andet</label>
                                    </div>
                                </fieldset>

                                {selection.illness && (
                                    <fieldset style={{border: `1px solid ${c.border}`, borderRadius: 8, padding: 12}}>
                                        <legend>Oplysninger om sygdom</legend>
                                        <div style={{display: "grid", gap: 8}}>
                                            <label>
                                                <input type="checkbox" checked={documentationShown}
                                                       onChange={(event) => setDocumentationShown(event.target.checked)}/>
                                                {" "}Dokumentation er vist
                                            </label>
                                            {isWeekSix && (
                                                <>
                                                    <label>
                                                        <input type="checkbox" checked={weekSixSpecialCase}
                                                               onChange={(event) => setWeekSixSpecialCase(event.target.checked)}/>
                                                        {" "}Særligt tilfælde i 6. ferieuge
                                                    </label>
                                                    <label>
                                                        <input type="checkbox" checked={doctorNoteRequested}
                                                               onChange={(event) => setDoctorNoteRequested(event.target.checked)}/>
                                                        {" "}Arbejdsgiveren har bedt om lægeerklæring
                                                    </label>
                                                </>
                                            )}
                                        </div>
                                    </fieldset>
                                )}

                                {selection.other && (
                                    <label className="mp__field">
                                        Beskrivelse af anden feriehindring
                                        <textarea rows={3} required maxLength={500} value={otherReason}
                                                  onChange={(event) => setOtherReason(event.target.value)}
                                                  style={field}/>
                                    </label>
                                )}

                                {submitError && <p role="alert" style={{color: c.accent}}>{submitError}</p>}
                                {success && <p role="status" style={{color: c.primary}}>{success}</p>}
                                <button
                                    type="submit"
                                    className="mp__btn"
                                    disabled={submitting || !date || !hasObstacle || (selection.other && !otherReason.trim())}
                                    style={{background: c.primary, color: c.surface}}
                                >
                                    {submitting ? "Registrerer..." : "Registrer feriehindring"}
                                </button>
                            </form>
                        </section>

                        <section className="mp__card mp__card--wide" style={card}>
                            <h2>Registreringshistorik</h2>
                            {loadingHistory && <p className="mp__note" style={{color: c.muted}}>Henter historik...</p>}
                            {historyError && <p role="alert" style={{color: c.accent}}>{historyError}</p>}
                            {!loadingHistory && !historyError && history.length === 0 && (
                                <p className="mp__note" style={{color: c.muted}}>Der er ikke registreret feriehindringer
                                    for denne anmodning.</p>
                            )}
                            {!loadingHistory && history.length > 0 && (
                                <ul className="mp__list">
                                    {history.map((day) => (
                                        <li key={day.vacationObstacleId} style={{borderColor: c.border}}>
                                            <span>
                                                <strong>{fmtDate(day.date)}</strong>
                                                <br/>
                                                {obstacleLabels(day).join(", ")}
                                                {day.documentationShown ? " · Dokumentation vist" : ""}
                                                {day.weekSixSpecialCase ? " · Særligt tilfælde" : ""}
                                                {day.doctorNoteRequested ? " · Lægeerklæring anmodet" : ""}
                                                <br/>
                                                <span style={{color: c.muted}}>
                                                    Registreret {new Date(day.registeredAt).toLocaleString("da-DK")}
                                                </span>
                                            </span>
                                            <span>{fmtHours(day.hoursReturned)} tilbageført</span>
                                        </li>
                                    ))}
                                </ul>
                            )}
                        </section>
                    </>
                )}
            </main>
        </PageShell>
    );
}
