/**
 * This file is the entry point for the React app, it sets up the root
 * element and renders the App component to the DOM.
 *
 * It is included in `src/index.html`.
 */

import { StrictMode, useState } from "react";
import { createRoot } from "react-dom/client";
import { BrowserRouter, Navigate, Route, Routes } from "react-router";

import { LogIn } from "./Pages/LogInPage.tsx";
import { MainPage } from "./Pages/MainPage.tsx";
import { AccountantHomePage } from "./Pages/AccountantHomePage.tsx";
import { AdminHomePage } from "./Pages/AdminHomePage.tsx";
import { RequestVacationPage } from "./Pages/RequestVacationPage.tsx";
import { VacationBalancePage } from "./Pages/VacationBalancePage.tsx";
import { UserManagementPage } from "./Pages/UserManagementPage.tsx";
import { ApproveRequestsPage } from "./Pages/ApproveRequestsPage.tsx";
import { CalendarPage } from "./Pages/CalendarPage.tsx";
import { AccrualPage } from "./Pages/AccrualPage.tsx";
import { RegisterVacationObstaclePage } from "./Pages/RegisterVacationObstaclePage.tsx";
import { login } from "./Api/auth.ts";
import { AuditLogPage } from "./Pages/AuditLogPage.tsx";

// Hver rolle har sin egen forside på "/" og sine egne undersider.
function RoleRoutes({ role }: { role: string | null }) {
    if (role === "SystemOwner") {
        return (
            <Routes>
                <Route path="/" element={<AdminHomePage />} />
                <Route path="/admin/brugere" element={<UserManagementPage />} />
                <Route path="/optjening" element={<AccrualPage />} />
                <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
        );
    }

    if (role === "Accountant") {
        return (
            <Routes>
                <Route path="/" element={<AccountantHomePage />} />
                <Route
                    path="/godkend-anmodninger"
                    element={<ApproveRequestsPage />}
                />
                <Route
                    path="/registrer-feriehindring"
                    element={<RegisterVacationObstaclePage />}
                />
                <Route path="/kalender" element={<CalendarPage />} />
                <Route path="/revisionslog" element={<AuditLogPage />} />
                <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
        );
    }

    // Employee
    return (
        <Routes>
            <Route path="/" element={<MainPage />} />
            <Route path="/anmod-ferie" element={<RequestVacationPage />} />
            <Route path="/feriesaldo" element={<VacationBalancePage />} />
            <Route path="/optjening" element={<AccrualPage />} />
            <Route path="/kalender" element={<CalendarPage />} />
            <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
    );
}

function Root() {
    const [loggedIn, setLoggedIn] = useState(
        () => localStorage.getItem("absencePlanning_token") !== null
    );

    async function handleLogin(username: string, password: string) {
        await login(username, password);
        setLoggedIn(true);
    }

    if (!loggedIn) {
        return <LogIn onLogin={handleLogin} />;
    }

    return (
        <BrowserRouter>
            <RoleRoutes
                role={localStorage.getItem("absencePlanning_role")}
            />
        </BrowserRouter>
    );
}

const elem = document.getElementById("root")!;

const app = (
    <StrictMode>
        <Root />
    </StrictMode>
);

// https://bun.com/docs/bundler/hot-reloading#import-meta-hot-data
(import.meta.hot.data.root ??= createRoot(elem)).render(app);
