export type AccrualHistoryItem = {
    month: string;
    holidayType: string;
    periodStart: string;
    periodEnd: string;
    hours: number;
    runningTotalHours: number;
};

export type AccrualLine = {
    employeeId: number;
    employeeName: string;
    holidayType: string;
    periodStart: string;
    periodEnd: string;
    hours: number;
    status: string;
    message: string | null;
};

export type AccrualRunResult = {
    year: number;
    month: number;
    dryRun: boolean;
    credited: number;
    wouldCredit: number;
    alreadyCredited: number;
    skipped: number;
    failed: number;
    totalHours: number;
    lines: AccrualLine[];
};

async function readError(res: Response): Promise<string> {
    if (res.status === 401) return "Du skal være logget ind.";
    if (res.status === 403) return "Du har ikke adgang til denne handling.";

    const text = await res.text();

    try {
        const body = JSON.parse(text) as { title?: string; errors?: Record<string, string[]> };
        const first = body.errors ? Object.values(body.errors).flat()[0] : undefined;
        return first ?? body.title ?? `Fejl ${res.status}`;
    } catch {
        return text || `Fejl ${res.status}`;
    }
}

async function accrualRequest<T>(url: string, options?: RequestInit): Promise<T> {
    const token = localStorage.getItem("absencePlanning_token");
    if (!token) throw new Error("Du skal være logget ind.");

    const res = await fetch(url, {
        ...options,
        headers: {
            "Content-Type": "application/json",
            Authorization: `Bearer ${token}`,
            ...options?.headers,
        },
    });

    if (!res.ok) throw new Error(await readError(res));
    return await res.json() as T;
}

export function getMyAccrual(): Promise<AccrualHistoryItem[]> {
    return accrualRequest<AccrualHistoryItem[]>("/api/accrual/mine");
}

export function previewAccrual(year: number, month: number): Promise<AccrualRunResult> {
    return accrualRequest<AccrualRunResult>("/api/accrual/preview", {
        method: "POST",
        body: JSON.stringify({ year, month }),
    });
}

export function runAccrual(year: number, month: number): Promise<AccrualRunResult> {
    return accrualRequest<AccrualRunResult>("/api/accrual/run", {
        method: "POST",
        body: JSON.stringify({ year, month }),
    });
}