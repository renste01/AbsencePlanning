import {useEffect, useState, type FormEvent} from "react";
import {BE_COLOURS as COLOURS} from "@/Colours.tsx";
import {changeUserPassword, deleteUser, getUsers, register, type UserAccount} from "../Api/userAccounts.ts";
import {PageShell} from "../Components/PageShell.tsx";
import {RegisterPage} from "./RegisterPage.tsx";

export function UserManagementPage() {
    const [users, setUsers] = useState<UserAccount[]>([]);
    const [passwords, setPasswords] = useState<Record<number, string>>({});
    const [error, setError] = useState<string | null>(null);
    const [message, setMessage] = useState<string | null>(null);
    const [busyUserId, setBusyUserId] = useState<number | null>(null);
    const c = COLOURS;
    const card = {background: c.surface, borderColor: c.border, color: c.text};
    const chip = {background: c.bg, borderColor: c.border, color: c.text};

    async function loadUsers() {
        setUsers(await getUsers());
    }

    useEffect(() => {
        loadUsers().catch((err: unknown) => {
            setError(err instanceof Error ? err.message : "Brugerne kunne ikke hentes.");
        });
    }, []);

    async function handleRegister(
        firstName: string,
        lastName: string,
        email: string,
        username: string,
        password: string,
        roleName: string
    ) {
        setError(null);
        setMessage(null);
        await register(firstName, lastName, email, username, password, roleName);
        await loadUsers();
        setMessage("Brugeren blev oprettet.");
    }

    async function handlePasswordChange(event: FormEvent, id: number) {
        event.preventDefault();
        const password = passwords[id] ?? "";
        setBusyUserId(id);
        setError(null);
        setMessage(null);

        try {
            await changeUserPassword(id, password);
            setPasswords((current) => ({...current, [id]: ""}));
            setMessage("Adgangskoden blev ændret.");
        } catch (err) {
            setError(err instanceof Error ? err.message : "Adgangskoden kunne ikke ændres.");
        } finally {
            setBusyUserId(null);
        }
    }

    async function handleDelete(id: number, userName: string) {
        if (!window.confirm(`Er du sikker på, at du vil slette brugeren "${userName}"?`))
            return;

        setBusyUserId(id);
        setError(null);
        setMessage(null);

        try {
            await deleteUser(id);
            await loadUsers();
            setMessage(`Brugeren "${userName}" blev slettet.`);
        } catch (err) {
            setError(err instanceof Error ? err.message : "Brugeren kunne ikke slettes.");
        } finally {
            setBusyUserId(null);
        }
    }

    return (
        <PageShell
            title="Brugeradministration"
            subtitle="Kun SystemOwner har adgang"
            intro="Opret brugerkonti og administrer adgangskoder for Accountant og SystemOwner."
        >
            <main className="mp__grid">
                <RegisterPage
                    onRegister={handleRegister}
                    existingRoles={users.map((user) => user.roleName)}
                />

                <section className="mp__card" style={card}>
                    <h2>Eksisterende brugere</h2>
                    {error && <p role="alert">{error}</p>}
                    {message && <p role="status">{message}</p>}
                    {users.length === 0 ? (
                        <p className="mp__empty">Ingen brugere at vise.</p>
                    ) : (
                        <ul className="mp__list mp__list--scroll mp__list--users">
                            {users.map((user) => (
                                <li key={user.userAccountId} style={{borderColor: c.border}}>
                                    <div>
                                        <strong>{user.userName}</strong> ({user.email})
                                        <br/>
                                        Medarbejder {user.employeeId} · {user.roleName}
                                        {user.roleName === "Accountant" || user.roleName === "SystemOwner" ? (
                                            <form onSubmit={(event) => handlePasswordChange(event, user.userAccountId)}>
                                                <label className="mp__field">
                                                    Ny adgangskode
                                                    <input
                                                        type="password"
                                                        minLength={8}
                                                        required
                                                        value={passwords[user.userAccountId] ?? ""}
                                                        onChange={(event) => setPasswords((current) => ({
                                                            ...current,
                                                            [user.userAccountId]: event.target.value,
                                                        }))}
                                                    />
                                                </label>
                                                <button className="mp__chip" type="submit"
                                                        disabled={busyUserId === user.userAccountId} style={chip}>
                                                    {busyUserId === user.userAccountId ? "Gemmer..." : "Skift adgangskode"}
                                                </button>
                                            </form>
                                        ) : null}
                                        {user.userName !== localStorage.getItem("absencePlanning_user") && (
                                            <button
                                                className="mp__chip"
                                                type="button"
                                                disabled={busyUserId === user.userAccountId}
                                                style={chip}
                                                onClick={() => handleDelete(user.userAccountId, user.userName)}
                                            >
                                                {busyUserId === user.userAccountId ? "Behandler..." : "Slet bruger"}
                                            </button>
                                        )}
                                    </div>
                                </li>
                            ))}
                        </ul>
                    )}
                </section>
            </main>
        </PageShell>
    );
}
