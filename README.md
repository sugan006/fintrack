# FinTrack – Personal Finance Tracker with an AI Assistant

[![CI](https://github.com/sugan006/fintrack/actions/workflows/ci.yml/badge.svg)](https://github.com/sugan006/fintrack/actions/workflows/ci.yml)

FinTrack is a full-stack personal finance tracker. You can manage accounts, record income and expenses, move money between accounts, see a monthly dashboard, and **ask questions about your money in plain English**, such as *"Where did my money go last month?"*

It is built with **ASP.NET Core (.NET 10)**, **EF Core 10** and **PostgreSQL** on the backend, and **Next.js**, **React**, **TypeScript** and **Tailwind CSS** on the frontend. It installs on a phone as a **Progressive Web App**.

**Live app:** [fintrack-suganjan.netlify.app](https://fintrack-suganjan.netlify.app). Tap **Quick look** on the login page to explore a read-only demo with sample data, no sign-up needed.

**Live API docs:** [fintrack-api-clcv.onrender.com/scalar/v1](https://fintrack-api-clcv.onrender.com/scalar/v1). Call `POST /api/auth/demo`, paste the token into the **Bearer** auth box, and try the endpoints.

> The API runs on a free hosting tier that sleeps when idle, so the first request can take up to a minute. The app shows a "Waking up the server…" notice while it starts.

## Screenshots

| Dashboard | Ask FinTrack (AI assistant) |
|---|---|
| ![Dashboard with monthly summary and spending chart](docs/screenshots/dashboard.png) | ![Asking questions about your money in plain English](docs/screenshots/ask.png) |

| Transactions | Admin: access requests |
|---|---|
| ![Transactions with filters and paging](docs/screenshots/transactions.png) | ![Approving access requests for a limited time](docs/screenshots/admin.png) |

| Log in with Quick look demo | API docs (Scalar) |
|---|---|
| ![Login page with the Quick look demo button](docs/screenshots/login.png) | ![Interactive API documentation with Bearer auth](docs/screenshots/api-docs.png) |

| Phone: Home | Phone: Activity | Phone: Ask |
|---|---|---|
| ![Mobile dashboard](docs/screenshots/mobile-home.png) | ![Mobile transactions as cards](docs/screenshots/mobile-activity.png) | ![Mobile AI assistant](docs/screenshots/mobile-ask.png) |

## Features

- **Accounts, transactions and transfers:** create accounts (cash, bank, savings), record income and expenses with categories, and transfer between your own accounts as one atomic operation. Balances update together with every change, and optimistic concurrency (PostgreSQL `xmin`) stops two updates from overwriting each other.
- **Dashboard:** total balance, monthly income, expenses and net, a spending-by-category chart, and month-by-month navigation.
- **Transactions:** filters for account, type, category, date range and description search, with paging. On phones they show as cards with collapsible filters.
- **AI assistant ("Ask"):** questions in plain English, answered from your own data (see [How the AI assistant works](#how-the-ai-assistant-works)).
- **Approval-based access:** new users request access with a reason. The owner gets a **Telegram alert** and approves them from the **Admin page** for a limited time (3, 7 or 14 days), and can extend, reject or revoke access. Revoking takes effect on the user's very next request.
- **Quick look demo:** a shared read-only account with generated sample data, so visitors can try everything without signing up. Changes are blocked on the server, not only hidden in the UI.
- **Installable app (PWA):** web app manifest, app icons, a service worker with an offline page, and a mobile bottom tab bar. API responses (financial data) are never cached on the device.
- **Consistent errors:** a global exception handler returns standard `ProblemDetails` responses with the right status codes (400, 401, 403, 404, 409, 429).

## How the AI assistant works

The language model never calculates anything. It only works out **what** you are asking; the API then calculates the answer from the database.

```mermaid
sequenceDiagram
    participant U as User
    participant API as FinTrack API
    participant AI as Google Gemini
    participant DB as PostgreSQL
    U->>API: "How much did I spend on food last month?"
    API->>API: Check daily limits
    API->>AI: Question + today's date + account and category names (no amounts)
    AI-->>API: {"intent":"spending_total","category":"Food","from":"2026-11-01","to":"2026-11-30"}
    API->>API: Validate the intent (known names, sensible dates)
    API->>DB: Query this user's transactions for that period
    API-->>U: "You spent LKR 18,400.00 on Food in November 2026 (12 transactions)."
```

- **No invented numbers:** every amount in an answer is calculated by C# code from the user's own data, then put into a sentence template. The model's reply is parsed as JSON and validated; anything unusable becomes a polite "I can answer questions like…" reply.
- **Privacy:** only the question, today's date and the user's account and category names are sent to the model. Amounts and transactions never leave the API.
- **Seven intents:** spending total, income total, spending by category, top expenses, balance, month-over-month comparison, and transaction lists. Questions outside these (or not about the user's money) get the help text.
- **Cost control:** 20 questions per user per day, 3 per demo session plus 30 per day across all demo sessions, 200 per day for the whole app, and 5 per minute per user. Counters reset at midnight Sri Lanka time.
- **Swappable providers:** Gemini is the main provider; a Groq provider is included as an optional fallback (off until a key is set), and a fake provider is used in tests.

## Architecture

```mermaid
flowchart LR
    U["Browser or installed PWA"] -->|HTTPS| N["Netlify: Next.js frontend"]
    N -->|"/api/* rewrite"| R["Render: ASP.NET Core API (.NET 10, Docker)"]
    R -->|"EF Core + Npgsql"| P[("Neon: PostgreSQL")]
    R -->|"question + names only"| G["Google Gemini"]
    R -->|"new access request"| T["Telegram bot"]
```

The browser only talks to the Netlify site. Requests to `/api/...` are forwarded server-side to the API by a Next.js rewrite, so there is no CORS setup for the browser and the API URL stays in configuration.

**Request pipeline in the API:** CORS → JWT authentication → access check (approved and not expired, checked on every request) → demo read-only guard → rate limiting → authorization → controllers → services.

## Tech Stack

| Area | Technology |
|---|---|
| Backend | C#, ASP.NET Core Web API (.NET 10), controllers + services behind interfaces |
| Data | Entity Framework Core 10, PostgreSQL (Npgsql), code-first migrations |
| Security | JWT Bearer auth, BCrypt password hashing, role-based authorization (Admin), per-request access checks, rate limiting |
| AI | Google Gemini API (free tier), structured JSON intents, optional Groq fallback |
| Notifications | Telegram Bot API |
| API docs | OpenAPI + Scalar, with a Bearer security scheme |
| Testing | xUnit, EF Core InMemory provider, fake HTTP handlers and AI providers |
| Frontend | Next.js 16 (App Router), React 19, TypeScript, Tailwind CSS 4, Recharts |
| PWA | Web app manifest, service worker, maskable icons |
| Hosting | Render (API, Docker), Neon (PostgreSQL), Netlify (frontend) |
| CI | GitHub Actions: backend build and tests, Docker image build, frontend lint and build |

## Project Structure

```
fintrack/
├── backend/
│   ├── FinTrack.Api/
│   │   ├── Controllers/     # Thin HTTP endpoints
│   │   ├── Services/        # Business logic behind interfaces
│   │   │   └── Chat/        # AI assistant: prompt, parser, providers, answer builder, limits
│   │   ├── Entities/        # EF Core entities
│   │   ├── DTOs/            # Request and response models
│   │   ├── Data/            # AppDbContext, migrations, demo data seeder
│   │   └── Common/          # Settings, middleware, exception handling, OpenAPI transformers
│   ├── FinTrack.Tests/      # xUnit tests
│   └── docker-compose.yml   # Local PostgreSQL + API
├── frontend/                # Next.js + TypeScript app (PWA)
├── docs/screenshots/
└── FinTrack.sln
```

## API Endpoints

Endpoints need a JWT in the `Authorization: Bearer <token>` header unless marked as public.

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/health` | Health check (public) |
| POST | `/api/auth/register` | Request access (public) |
| POST | `/api/auth/login` | Log in and get a JWT (public) |
| POST | `/api/auth/demo` | Start a read-only Quick look session (public, rate limited) |
| GET | `/api/auth/me` | Current user |
| GET/POST | `/api/accounts` | List or create accounts |
| GET/PUT/DELETE | `/api/accounts/{id}` | Get, rename or delete an account |
| GET | `/api/categories?type=` | List categories |
| GET/POST | `/api/transactions` | List (with filters and paging) or create transactions |
| GET/PUT/DELETE | `/api/transactions/{id}` | Get, update or delete a transaction |
| POST | `/api/transfers` | Transfer money between two of your accounts |
| GET | `/api/dashboard/summary` | Monthly dashboard summary |
| POST | `/api/chat` | Ask the AI assistant a question |
| GET | `/api/chat/usage` | Questions left today |
| GET | `/api/admin/users?status=` | List users by access status (Admin) |
| GET | `/api/admin/users/pending-count` | Number of waiting requests (Admin) |
| POST | `/api/admin/users/{id}/approve` | Approve for N days (Admin) |
| POST | `/api/admin/users/{id}/extend` | Extend access (Admin) |
| POST | `/api/admin/users/{id}/reject` | Reject a request (Admin) |
| POST | `/api/admin/users/{id}/revoke` | Revoke access immediately (Admin) |

**Transaction filters:** `accountId`, `type`, `categoryId`, `from`, `to`, `search`, `page` and `pageSize`.

## Running Locally

### Prerequisites

- .NET 10 SDK
- Docker (for PostgreSQL), or any PostgreSQL 15+ server
- Node.js 20+

### Backend

```bash
# Start PostgreSQL in Docker
cd backend
docker compose up -d db

# Settings kept out of source control
cd FinTrack.Api
dotnet user-secrets set "Jwt:Key" "replace-with-a-long-random-secret-of-32-plus-chars"
dotnet user-secrets set "Access:AdminEmail" "you@example.com"        # this email becomes Admin
dotnet user-secrets set "Ai:Gemini:ApiKey" "your-gemini-api-key"     # optional: enables the AI assistant
dotnet user-secrets set "Telegram:BotToken" "your-bot-token"         # optional: access request alerts
dotnet user-secrets set "Telegram:ChatId" "your-chat-id"

# Run the API (migrations and the demo data are applied on startup in development)
dotnet run
```

The API runs at `http://localhost:5249`, with the API docs at `http://localhost:5249/scalar/v1`. Without a Gemini key the app still works; the Ask page says the assistant isn't set up. A free key is available from [Google AI Studio](https://aistudio.google.com).

### Frontend

```bash
cd frontend
echo "API_URL=http://localhost:5249" > .env.local
npm install
npm run dev
```

The frontend runs at `http://localhost:3000`. The service worker is only registered in production builds (`npm run build` then `npm start`).

## Deployment

| Part | Service | Notes |
|---|---|---|
| Frontend | Netlify | Deployed from `main`; `API_URL` points the `/api` rewrite at the API |
| API | Render (Docker, Singapore) | Built from `backend/FinTrack.Api/Dockerfile`; migrations run on startup |
| Database | Neon PostgreSQL (Singapore) | Connection string set as an environment variable |
| AI | Google Gemini API | Free tier; only questions and names are sent |
| Alerts | Telegram bot | Notifies the owner about new access requests |

All secrets (database connection string, JWT key, admin email, Gemini key, Telegram token) are environment variables on Render, never stored in the repository. Locally they live in .NET user secrets.

**Continuous integration:** every push and pull request runs the backend build and tests, builds the Docker image, and lints and builds the frontend.

## Running the Tests

```bash
dotnet test
```

Run it from the repository root (where `FinTrack.sln` is). The suite has **83 xUnit tests**. Database tests run against a fresh EF Core InMemory database each time, and the AI and HTTP calls use fakes, so no network is needed. They cover:

- **Money logic:** transactions and transfers keep balances correct, insufficient balances are rejected, and users can never read or change each other's data.
- **Access control:** pending, rejected, revoked and expired users can't sign in; the admin is promoted from configuration; approval, extension, rejection and revoking follow the rules.
- **Demo data:** the sample data is generated consistently, with no future dates, and balances that match the transactions.
- **AI assistant:** parsing the model's JSON (including fenced or messy replies), the prompt content, every answer template, date-range clean-up, provider fallback, Gemini and Groq request formats, and all daily limits including the reset at midnight Sri Lanka time.

## Roadmap

- [x] Accounts, transactions, transfers and dashboard
- [x] CI with GitHub Actions
- [x] .NET 10 + PostgreSQL, hosted on Render, Neon and Netlify
- [x] Approval-based access with expiry, admin page and Telegram alerts
- [x] Read-only Quick look demo
- [x] Installable PWA with offline page and mobile navigation
- [x] AI assistant with templated answers and usage limits
- [ ] Refresh tokens in httpOnly cookies instead of local storage
- [ ] Budgets per category with alerts
- [ ] More assistant intents (for example recurring payments and averages)

## Author

**Suganjan Senthilkumaran**, Software Engineer
[LinkedIn](https://www.linkedin.com/in/suganjan-senthilkumaran-9163b31ab) · [GitHub](https://github.com/sugan006)