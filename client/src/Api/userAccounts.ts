export type UserAccount = {
    userAccountId: number;
    employeeId: number;
    roleName: string;
    email: string;
    userName: string;
};

async function errorMessage(response: Response): Promise<string> {
    const text = await response.text();

    try {
        const body = JSON.parse(text) as {
            title?: string;
            errors?: Record<string, string[]>;
        } | string;

        if (typeof body === "string") return body;

        const firstError = body.errors ? Object.values(body.errors).flat()[0] : undefined;
        return firstError ?? body.title ?? `Fejl ${response.status}`;
    } catch {
        return text || `Fejl ${response.status}`;
    }
}

async function userAccountRequest(url: string, options: RequestInit = {}): Promise<Response> {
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
    return response;
}

export async function getUsers(): Promise<UserAccount[]> {
    const response = await userAccountRequest("/api/users");
    return await response.json() as UserAccount[];
}


export async function register(
    firstName: string,
    lastName: string,
    email: string,
    username: string,
    password: string,
    roleName: string,
): Promise<void> {
    await userAccountRequest("/api/auth/register", {
        method: "POST",
        body: JSON.stringify({ firstName, lastName, email, password, userName: username, roleName }),
    });
}

export async function changeUserPassword(id: number, password: string): Promise<void> {
    await userAccountRequest(`/api/users/${id}/password`, {
        method: "PUT",
        body: JSON.stringify({ password }),
    });
}

export async function deleteUser(id: number): Promise<void> {
    await userAccountRequest(`/api/users/${id}`, {
        method: "DELETE",
    });
}
