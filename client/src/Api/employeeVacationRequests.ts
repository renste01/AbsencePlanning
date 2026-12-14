export type EmployeeVacationRequest = {
    vacationRequestId: number;
    holidayType: string;
    startDate: string;
    endDate: string;
    totalDays: number;
    requestedHours: number;
    requestStatus: string;
    requestedAt: string;
    processedAt: string | null;
    rejectionReason: string | null;
    cancellationStatus: string | null;
    cancellationRequestedAt: string | null;
    cancellationRejectionReason: string | null;
};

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

    if (!response.ok) {
        const text = await response.text();
        let body: { title?: string; errors?: Record<string, string[]> } | null = null;
        try {
            body = JSON.parse(text) as { title?: string; errors?: Record<string, string[]> };
        } catch {
            body = null;
        }

        const firstError = body?.errors ? Object.values(body.errors).flat()[0] : undefined;
        throw new Error(firstError ?? body?.title ?? (text || `Fejl ${response.status}`));
    }

    return response.status === 204 ? undefined as T : await response.json() as T;
}

export function getMyVacationRequests(): Promise<EmployeeVacationRequest[]> {
    return request<EmployeeVacationRequest[]>("/api/vacation-requests/mine");
}

export function requestVacationCancellation(vacationRequestId: number): Promise<void> {
    return request<void>(`/api/vacation-requests/${vacationRequestId}/cancellation`, {
        method: "POST",
    });
}
