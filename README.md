# AbsencePlanning

AbsencePlanning is a web-based absence and vacation planning system. It provides employees with tools to request vacation and follow their balances, while accountants review absence requests and SystemOwners manage user accounts and monthly accrual runs.

This repository contains a React client and an ASP.NET Core API backed by PostgreSQL.

> **Project status:** The main workflows are implemented, but this is an active exam project.

## Contents

- [Features](#features)
- [Architecture and technology](#architecture-and-technology)
- [Roles and authorization](#roles-and-authorization)
- [Current project state](#current-project-state)
- [Deployment](#deployment)
- [Getting started](#getting-started)
- [Configuration](#configuration)
- [Testing strategy](#testing-strategy)
- [Project progression](#project-progression)
- [Sustainability](#sustainability)
- [Further work](#further-work)
- [AI disclosure](#ai-disclosure)

## Features

### Employee

 - Submit vacation requests and preview the requests before submission.
 - View vacation balances and the projected balances for a future date.
 - View personal monthly accrual history.
- View the shared absence calendar.
- Receive notifications, including decisions on vacation requests and deadline reminders.
- See the status of submitted requests.

### Accountant

- View pending and previously processed approval items.
- Review vacation requests, cancellation requests, and vacation balance transfers.
- Approve or reject requests. A rejection requires a reason.
- Review validation warnings and relevant absence information.
- View the shared calendar.

### SystemOwner

- Create and manage user accounts.
- Assign the Employee, Accountant, and SystemOwner roles.
- Change supported account passwords.
- Preview and run monthly vacation accrual calculations.

### Vacation accrual

The accrual implementation calculates monthly hours based on the employee's employment dates, work schedule, and the active holiday rule. It handles partial months, changing rules, missing schedules, and the two vacation account types represented in the application:

- Weeks 1–5, using the September–August holiday year.
- Week 6, using the calendar year.

The API includes a preview operation and a run operation. The planner identifies already-credited periods to avoid crediting the same employee/account twice.

## Architecture and technology

| Area | Technology |
|---|---|
| Frontend | React 19, TypeScript, React Router |
| Frontend tooling/runtime | Bun |
| Backend | ASP.NET Core Web API, .NET 10 |
| API documentation | NSwag / Swagger UI |
| Database | PostgreSQL |
| Data access | LinqToDB, Npgsql |
| Authentication | JWT bearer tokens |
| Backend tests | xUnit |
| Deployment | Docker, Fly.io, GitHub Actions |

### Repository structure

```text
AbsencePlanning/
├── client/                 # React and TypeScript application
│   └── src/
│       ├── Components/     # Shared UI components
│       └── Pages/          # Employee, accountant and admin pages
├── server/
│   ├── API/                # HTTP controllers, endpoints and startup
│   ├── Infra/              # Database access, entities and DTOs
│   ├── Service/            # Business rules and calculations
│   └── Service.Tests/      # xUnit unit tests
├── .github/workflows/      # Fly.io deployment workflow
├── Dockerfile              # Multi-stage client/server build
├── fly.toml                # Fly.io application configuration
└── AbsencePlanning.slnx
```

The backend separates HTTP concerns, infrastructure/database access, and business logic. The client contains role-specific page routes and shared layout components.

## Roles and authorization



## Current project state

## Deployment

## Getting started

## Configuration

## Testing strategy

## Project progression

## Sustainability

## Further work

## AI disclosure
