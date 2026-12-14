export type ApprovedVacationRequest = {
    kind: string;
    id: number;
    employeeId: number;
    employeeName: string;
    employeeEmail: string;
    holidayType: string;
    startDate: string | null;
    endDate: string | null;
    days: number;
    hours: number;
    status: string;
};

export type VacationObstacleDay = {
    vacationObstacleId: number;
    vacationRequestId: number;
    employeeId: number;
    date: string;
    illness: boolean;
    parentalLeave: boolean;
    strike: boolean;
    other: boolean;
    otherReason: string | null;
    documentationShown: boolean;
    weekSixSpecialCase: boolean;
    doctorNoteRequested: boolean;
    hoursReturned: number;
    registeredAt: string;
};

export type RegisterVacationObstacle = {
    vacationRequestId: number;
    dates: string[];
    illness: boolean;
    parentalLeave: boolean;
    strike: boolean;
    other: boolean;
    otherReason: string | null;
    documentationShown: boolean;
    weekSixSpecialCase: boolean;
    doctorNoteRequested: boolean;
};

async function readError(response: Response): Promise<string> {
    if (response.status === 401) return "Du skal være logget ind.";
    if (response.status === 403) return "Du har ikke adgang til denne handling.";

    const text = await response.text();

    try {
        const body = JSON.parse(text) as {
            title?: string;
            errors?: Record<string, string[]>;
        };
        const firstError = body.errors ? Object.values(body.errors).flat()[0] : undefined;
        return firstError ?? body.title ?? `Fejl ${response.status}`;
    } catch {
        return text || `Fejl ${response.status}`;
    }
}

async function obstacleRequest<T>(url: string, options: RequestInit = {}): Promise<T> {
    const token = localStorage.getItem("absencePlanning_token");
    if (!token) throw new Error("Du skal være logget ind.");

    const response = await fetch(url, {
        ...options,
        headers: {
            "Content-Type": "application/json",
            Authorization: `Bearer ${token}`,
            ...options.headers,
        },
    });

    if (!response.ok) throw new Error(await readError(response));
    return await response.json() as T;
}

export async function getApprovedVacationRequests(
    accountantUserAccountId: number,
): Promise<ApprovedVacationRequest[]> {
    const query = new URLSearchParams({
        accountantUserAccountId: String(accountantUserAccountId),
        view: "processed",
        kind: "vacation",
    });
    const requests = await obstacleRequest<ApprovedVacationRequest[]>(`/api/approvals?${query}`);
    return requests.filter((request) => request.kind === "vacation" && request.status === "Approved");
}

export function getVacationObstacleDays(vacationRequestId: number): Promise<VacationObstacleDay[]> {
    return obstacleRequest<VacationObstacleDay[]>(`/api/vacation-obstacles/${vacationRequestId}`);
}

export function registerVacationObstacle(request: RegisterVacationObstacle): Promise<VacationObstacleDay[]> {
    return obstacleRequest<VacationObstacleDay[]>("/api/vacation-obstacles", {
        method: "POST",
        body: JSON.stringify(request),
    });
}
