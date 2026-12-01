export type UserAccount = {
    userAccountId: number;
    employeeId: number;
    roleName: string;
    email: string;
    userName: string;
};

type AuthResponse = {
    id: number;
    email: string;
    userName: string;
    roleName: string;
    token: string;
};

async function saveAuthResponse(response: Response): Promise<void> {
    if (!response.ok) throw new Error(await response.text());

    const auth = await response.json() as AuthResponse;
    localStorage.setItem("absencePlanning_user", auth.userName);
    localStorage.setItem("absencePlanning_user_id", String(auth.id));
    localStorage.setItem("absencePlanning_role", auth.roleName);
    localStorage.setItem("absencePlanning_token", auth.token);
}

export async function login(username: string, password: string): Promise<void> {
    // TEMP: dev bypass, remove before deploying
    if (username === "test" && password === "test") {
        localStorage.setItem("absencePlanning_user", "test");
        localStorage.setItem("absencePlanning_user_id", "0");
        localStorage.setItem("absencePlanning_role", "Employee");
        localStorage.setItem("absencePlanning_token", "dev-token");
        return;
    }

    const res = await fetch("/api/auth/login", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ userName: username, password }),
    });

    await saveAuthResponse(res);
}

export async function register(
    firstName: string,
    lastName: string,
    email: string,
    username: string,
    password: string,
    roleName: string
): Promise<void> {
    const token = localStorage.getItem("absencePlanning_token");
    if (!token) throw new Error("Du skal være logget ind som SystemOwner.");

    const res = await fetch("/api/auth/register", {
        method: "POST",
        headers: {
            "Content-Type": "application/json",
            Authorization: `Bearer ${token}`,
        },
        body: JSON.stringify({ firstName, lastName, email, userName: username, password, roleName }),
    });

    if (!res.ok) throw new Error(await res.text());
}

async function userRequest<T>(url: string, options?: RequestInit): Promise<T> {
    const token = localStorage.getItem("absencePlanning_token");
    if (!token) throw new Error("Du skal være logget ind som SystemOwner.");

    const res = await fetch(url, {
        ...options,
        headers: {
            "Content-Type": "application/json",
            Authorization: `Bearer ${token}`,
            ...options?.headers,
        },
    });

    if (!res.ok) throw new Error(await res.text());
    if (res.status === 204) return undefined as T;
    return await res.json() as T;
}

export function getUsers(): Promise<UserAccount[]> {
    return userRequest<UserAccount[]>("/api/users");
}

export function changeUserPassword(id: number, password: string): Promise<void> {
    return userRequest<void>(`/api/users/${id}/password`, {
        method: "PUT",
        body: JSON.stringify({ password }),
    });
}