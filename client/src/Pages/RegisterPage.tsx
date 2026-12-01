import { useState, type FormEvent } from "react";
import { BE_COLOURS as COLOURS } from "@/Colours.tsx";
import "../index.css";

type RegisterPageProps = {
    onRegister: (firstName: string, lastName: string, email: string, username: string, password: string, roleName: string) => Promise<void>;
    existingRoles: string[];
};

const roles = ["Employee", "Accountant", "SystemOwner"];

export function RegisterPage({ onRegister, existingRoles }: RegisterPageProps) {
    const [firstName, setFirstName] = useState("");
    const [lastName, setLastName] = useState("");
    const [email, setEmail] = useState("");
    const [username, setUsername] = useState("");
    const [password, setPassword] = useState("");
    const [roleName, setRoleName] = useState("Employee");
    const [error, setError] = useState<string | null>(null);
    const [busy, setBusy] = useState(false);
    const c = COLOURS;
    const card = { background: c.surface, borderColor: c.border, color: c.text };

    async function handleSubmit(event: FormEvent) {
        event.preventDefault();
        setError(null);
        setBusy(true);

        try {
            await onRegister(firstName.trim(), lastName.trim(), email.trim(), username.trim(), password, roleName);
            setFirstName("");
            setLastName("");
            setEmail("");
            setUsername("");
            setPassword("");
            setRoleName("Employee");
        } catch (err) {
            setError(err instanceof Error ? err.message : "Registreringen mislykkedes.");
        } finally {
            setBusy(false);
        }
    }

    return (
        <section className="mp__card" style={card}>
            <h2>Opret bruger</h2>
            <form onSubmit={handleSubmit}>
                <label className="mp__field">
                    Fornavn
                    <input type="text" required value={firstName} onChange={(event) => setFirstName(event.target.value)} />
                </label>
                <label className="mp__field">
                    Efternavn
                    <input type="text" required value={lastName} onChange={(event) => setLastName(event.target.value)} />
                </label>
                <label className="mp__field">
                    Email
                    <input type="email" autoComplete="email" required value={email} onChange={(event) => setEmail(event.target.value)} />
                </label>
                <label className="mp__field">
                    Brugernavn
                    <input type="text" autoComplete="username" required value={username} onChange={(event) => setUsername(event.target.value)} />
                </label>
                <label className="mp__field">
                    Rolle
                    <select required value={roleName} onChange={(event) => setRoleName(event.target.value)}>
                        {roles.map((role) => (
                            <option
                                key={role}
                                value={role}
                                disabled={role !== "Employee" && existingRoles.includes(role)}
                            >
                                {role}
                            </option>
                        ))}
                    </select>
                </label>
                <label className="mp__field">
                    Adgangskode
                    <input
                        type="password"
                        autoComplete="new-password"
                        minLength={8}
                        required
                        value={password}
                        onChange={(event) => setPassword(event.target.value)}
                    />
                </label>
                {error && <p role="alert">{error}</p>}
                <button className="mp__btn" type="submit" disabled={busy} style={{ background: c.accent, color: c.surface }}>
                    {busy ? "Opretter..." : "Opret bruger"}
                </button>
            </form>
        </section>
    );
}
