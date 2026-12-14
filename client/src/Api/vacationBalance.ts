export type VacationPeriod = {
    vacationBalanceId: number;
    earnedFrom: string;
    earnedTo: string;
    usableFrom: string;
    usableTo: string;
    earnedHours: number;
    transferredHours: number;
    usedHours: number;
    plannedHours: number;
    remainingHours: number;
    isUsableNow: boolean;
    expiresSoon: boolean;
};

export type VacationAccount = {
    holidayType: string;
    availableHours: number;
    periods: VacationPeriod[];
};

export type VacationBalance = {
    employeeId: number;
    asOfDate: string;
    accounts: VacationAccount[];
};

export type VacationProjectionAccount = {
    holidayType: string;
    projectedHours: number;
    approximateWorkingDays: number;
    expiringHours: number;
};

export type VacationProjection = {
    employeeId: number;
    date: string;
    accounts: VacationProjectionAccount[];
};

export type VacationTransferRequest = {
    vacationTransferRequestId: number;
    holidayType: string;
    fromVacationBalanceId: number;
    fromPeriodStart: string;
    toVacationBalanceId: number;
    toPeriodStart: string;
    hours: number;
    status: string;
    requestedAt: string;
    rejectionReason: string | null;
};

async function errorMessage(response: Response): Promise<string> {
    const text = await response.text();

    try {
        const body = JSON.parse(text) as { title?: string; errors?: Record<string, string[]> };
        const firstError = body.errors ? Object.values(body.errors).flat()[0] : undefined;
        return firstError ?? body.title ?? `Fejl ${response.status}`;
    } catch {
        return text || `Fejl ${response.status}`;
    }
}

async function request<T>(url: string, options: RequestInit = {}): Promise<T> {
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

    if (!response.ok) throw new Error(await errorMessage(response));
    return await response.json() as T;
}

export function getMyVacationBalance(): Promise<VacationBalance> {
    return request<VacationBalance>("/api/vacation-balance");
}

export function getVacationProjection(date: string): Promise<VacationProjection> {
    return request<VacationProjection>(`/api/vacation-balance/projection?date=${encodeURIComponent(date)}`);
}

export function getMyVacationTransfers(): Promise<VacationTransferRequest[]> {
    return request<VacationTransferRequest[]>("/api/vacation-balance/transfers");
}

export function requestVacationTransfer(
    fromVacationBalanceId: number,
    toVacationBalanceId: number,
    hours: number
): Promise<VacationTransferRequest> {
    return request<VacationTransferRequest>("/api/vacation-balance/transfers", {
        method: "POST",
        body: JSON.stringify({ fromVacationBalanceId, toVacationBalanceId, hours }),
    });
}
