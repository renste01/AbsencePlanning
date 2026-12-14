import { useEffect, useState, type ReactNode } from "react";
import { useLocation } from "react-router";
import { BE_COLOURS as COLOURS } from "@/Colours.tsx";
import "../index.css";

type PageShellProps = {
    title: string;
    subtitle: string;
    intro: string;
    activeNav?: "ferie" | "feriesaldo" | "optjening" | null; // bruges kun af medarbejder-siderne
    children: ReactNode;
};

type NavItem = {
    href: string;
    label: string;
    icon: ReactNode;
    navKey?: "ferie" | "feriesaldo" | "optjening";
};

function Icon({
    size = 20,
    stroke = 1.6,
    children,
}: {
    size?: number;
    stroke?: number;
    children: ReactNode;
}) {
    return (
        <svg
            width={size}
            height={size}
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            strokeWidth={stroke}
            strokeLinecap="round"
            strokeLinejoin="round"
            aria-hidden="true"
        >
            {children}
        </svg>
    );
}

const UserIcon = (p: { size?: number }) => (
    <Icon {...p}>
        <circle cx="12" cy="12" r="9" />
        <circle cx="12" cy="10" r="3" />
        <path d="M6.2 18.5c1.3-2 3.3-3 5.8-3s4.5 1 5.8 3" />
    </Icon>
);

const CalIcon = (p: { size?: number; stroke?: number }) => (
    <Icon {...p}>
        <rect x="3" y="4" width="18" height="18" rx="2" />
        <path d="M16 2v4M8 2v4M3 10h18" />
    </Icon>
);

const ClockIcon = (p: { size?: number; stroke?: number }) => (
    <Icon {...p}>
        <circle cx="12" cy="12" r="9" />
        <path d="M12 7v5l3 2" />
    </Icon>
);

const TrendIcon = (p: { size?: number }) => (
    <Icon {...p}>
        <path d="M3 17l6-6 4 4 8-8" />
        <path d="M15 7h6v6" />
    </Icon>
);

const CheckIcon = (p: { size?: number }) => (
    <Icon {...p}>
        <circle cx="12" cy="12" r="9" />
        <path d="M8 12.5l2.7 2.7L16 9.5" />
    </Icon>
);

const LogOutIcon = (p: { size?: number }) => (
    <Icon {...p}>
        <path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9" />
    </Icon>
);

function logout() {
    Object.keys(localStorage)
        .filter((key) => key.startsWith("absencePlanning_"))
        .forEach((key) => localStorage.removeItem(key));

    window.location.href = "/";
}

type Notification = {
    notificationId: number;
    content: string;
    type: string;
    createdAt: string;
    seen: boolean;
};

export function PageShell({
    title,
    subtitle,
    intro,
    activeNav = "ferie",
    children,
}: PageShellProps) {
    const company = "Din virksomhed";
    const [collapsed, setCollapsed] = useState(false);
    const { pathname } = useLocation();

    const role = localStorage.getItem("absencePlanning_role");
    const isEmployee = role !== "SystemOwner" && role !== "Accountant";

    const c = COLOURS;

    const chip = {
        background: c.bg,
        borderColor: c.border,
        color: c.text,
    };

    const [notifications, setNotifications] = useState<Notification[]>([]);
    const [notificationError, setNotificationError] = useState<string | null>(null);

    useEffect(() => {
        const token = localStorage.getItem("absencePlanning_token");

        fetch("/api/notifications", {
            headers: { Authorization: `Bearer ${token}` },
        })
            .then((res) => (res.ok ? res.json() : []))
            .then(setNotifications)
            .catch(() => setNotifications([]));
    }, []);

    async function markAllSeen() {
        const token = localStorage.getItem("absencePlanning_token");

        try {
            const response = await fetch("/api/notifications/seen-all", {
                method: "POST",
                headers: { Authorization: `Bearer ${token}` },
            });

            if (!response.ok) {
                setNotificationError("Notifikationerne kunne ikke markeres som læst.");
                return;
            }

            setNotifications((current) => current.map((n) => ({ ...n, seen: true })));
            setNotificationError(null);
        } catch {
            setNotificationError("Notifikationerne kunne ikke markeres som læst.");
        }
    }

    const hasUnseen = notifications.some((n) => !n.seen);

    // Hver rolle har sine egne menupunkter
    const items: NavItem[] =
        role === "SystemOwner"
            ? [
                {
                    href: "/admin/brugere",
                    label: "Brugeradministration",
                    icon: <UserIcon size={18} />,
                },
                {
                    href: "/optjening",
                    label: "Optjening",
                    icon: <TrendIcon size={18} />,
                },
            ]
            : role === "Accountant"
                ? [
                    {
                        href: "/",
                        label: "Godkend anmodninger",
                        icon: <CheckIcon size={18} />,
                    },
                    {
                        href: "/registrer-feriehindring",
                        label: "Registrer feriehindring",
                        icon: <CheckIcon size={18} />,
                    },
                    {
                        href: "/kalender",
                        label: "Fælles kalender",
                        icon: <CalIcon size={18} />,
                    },
                    {
                        href: "/revisionslog",
                        label: "Audit Log",
                        icon: <CalIcon size={18} />,
                    },
                
                ]
                : [
                    {
                        href: "/profil",
                        label: "Min konto",
                        icon: <UserIcon size={18} />,
                    },
                    {
                        href: "/ferie",
                        label: "Ferie",
                        icon: <CalIcon size={18} />,
                        navKey: "ferie",
                    },
                    {
                        href: "/feriesaldo",
                        label: "Feriesaldo",
                        icon: <ClockIcon size={18} />,
                        navKey: "feriesaldo",
                    },
                    {
                        href: "/optjening",
                        label: "Optjening",
                        icon: <TrendIcon size={18} />,
                        navKey: "optjening",
                    },
                ];

    const isActive = (item: NavItem) =>
        isEmployee
            ? item.navKey !== undefined && item.navKey === activeNav
            : item.href === pathname;

    const activeStyle = {
        background: c.accentSoft,
        color: c.accent,
    };

    return (
        <div className="mp" style={{ background: c.bg, color: c.text }}>
            <aside
                className={`mp__side${collapsed ? " mp__side--collapsed" : ""}`}
                style={{ background: c.surface, borderColor: c.border }}
            >
                <div>
                    <div className="mp__side-top">
                        <div
                            className="mp__logo"
                            style={{ background: c.accentSoft, color: c.accent }}
                        >
                            BE
                        </div>

                        <button
                            type="button"
                            className="mp__collapse"
                            style={{ background: c.bg, color: c.text }}
                            onClick={() => setCollapsed(!collapsed)}
                            aria-label={collapsed ? "Vis menu" : "Skjul menu"}
                        >
                            <Icon size={18}>
                                <path d="M15 6l-6 6 6 6" />
                            </Icon>
                        </button>
                    </div>

                    {items.map((item) => (
                        <a
                            key={item.href}
                            className="mp__sidelink"
                            href={item.href}
                            style={
                                isActive(item)
                                    ? activeStyle
                                    : { color: c.text }
                            }
                        >
                            {item.icon}
                            <span>{item.label}</span>
                        </a>
                    ))}
                </div>

                <button
                    type="button"
                    className="mp__sidelink"
                    onClick={logout}
                    style={{
                        color: c.text,
                        background: "transparent",
                        border: 0,
                        font: "inherit",
                        cursor: "pointer",
                        width: "100%",
                        textAlign: "left",
                    }}
                >
                    <LogOutIcon size={18} />
                    <span>Log ud</span>
                </button>
            </aside>

            <div className="mp__content">
                <header
                    className="mp__nav"
                    style={{ background: c.surface, borderColor: c.border }}
                >
                    <nav className="mp__links" aria-label="Hovedmenu">
                        {isEmployee ? (
                            <>
                                <a href="/" style={{ color: c.text }}>
                                    Overblik
                                </a>
                                <a href="/profil" style={{ color: c.text }}>
                                    Profil
                                </a>

                                <details className="mp__dd">
                                    <summary style={{ color: c.text }}>
                                        Registreringer{" "}
                                        <span aria-hidden="true">▾</span>
                                    </summary>

                                    <div
                                        style={{
                                            background: c.surface,
                                            borderColor: c.border,
                                        }}
                                    >
                                        <a href="/ferie" style={{ color: c.text }}>
                                            Ferie
                                        </a>
                                        <a href="/fravaer" style={{ color: c.text }}>
                                            Fravær
                                        </a>
                                    </div>
                                </details>
                            </>
                        ) : (
                            items.map((item) => (
                                <a
                                    key={item.href}
                                    href={item.href}
                                    style={
                                        isActive(item)
                                            ? activeStyle
                                            : { color: c.text }
                                    }
                                >
                                    {item.label}
                                </a>
                            ))
                        )}
                    </nav>

                    <div className="mp__right">
                        <details
                            className="mp__dd"
                            style={chip}
                            onToggle={(event) => {
                                if (event.currentTarget.open && hasUnseen) {
                                    void markAllSeen();
                                }
                            }}
                        >
                            <summary aria-label="Notifikationer" style={{ position: "relative" }}>
                                🔔
                                {hasUnseen && (
                                    <span
                                        aria-hidden="true"
                                        style={{
                                            position: "absolute",
                                            top: -2,
                                            right: -2,
                                            width: 8,
                                            height: 8,
                                            borderRadius: "50%",
                                            background: c.accent,
                                        }}
                                    />
                                )}
                            </summary>
                            <div style={{ background: c.surface, borderColor: c.border, color: c.text }}>
                                {notificationError && <p role="alert">{notificationError}</p>}
                                {notifications.length === 0 ? (
                                    <p>Ingen notifikationer</p>
                                ) : (
                                    notifications.map((n, index) => (
                                        <p
                                            key={n.notificationId}
                                            style={
                                                index < notifications.length - 1
                                                    ? { borderBottom: `1px solid ${c.border}`, paddingBottom: "0.5em", marginBottom: "0.5em" }
                                                    : undefined
                                            }
                                        >
                                            {n.content}
                                        </p>
                                    ))
                                )}
                            </div>
                        </details>
                        <span className="mp__chip" style={chip}>
                            {company}
                        </span>
                    </div>
                </header>

                <div
                    className="mp__head"
                    style={{ background: c.surface, borderColor: c.border }}
                >
                    <div className="mp__head-in">
                        <div className="mp__brand">
                            <span style={{ color: c.primary }}>
                                BUS<b style={{ color: c.accent }}>IN</b>ESS
                            </span>
                            <span style={{ color: c.primary }}>ESBJERG</span>
                        </div>

                        <div>
                            <h1>{title}</h1>
                            <p style={{ color: c.muted }}>{subtitle}</p>
                        </div>

                        <p className="mp__intro" style={{ color: c.muted }}>
                            {intro}
                        </p>
                    </div>
                </div>

                {children}
            </div>
        </div>
    );
}

export default PageShell;