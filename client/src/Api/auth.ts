type AuthResponse = {
    email: string;
    userName: string;
    roleName: string;
    token: string;
};

async function saveAuthResponse(response: Response): Promise<void> {
    if (!response.ok) throw new Error(await response.text());

    const auth = await response.json() as AuthResponse;
    localStorage.setItem("absencePlanning_user", auth.userName);
    localStorage.setItem("absencePlanning_role", auth.roleName);
    localStorage.setItem("absencePlanning_token", auth.token);
}

export async function login(username: string, password: string): Promise<void> {
    const res = await fetch("/api/auth/login", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ userName: username, password }),
    });

    await saveAuthResponse(res);
}