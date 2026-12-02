# MDMS Application

## Requirements

- Node.js 20 or later
- npm

## Environment Configuration

Copy `.env.example` to `.env` before running locally (`.env` is gitignored):

```bash
cp .env.example .env
```

Environment variables:

- `VITE_API_BASE_URL` — JSON Server / API base URL (default `http://localhost:3000`).
- `VITE_MAIL_MODE` — Mail delivery mode (`mailbox` writes preview emails to `db.json` `/mails`).
- `VITE_MAIL_FROM` — Sender address shown on outgoing emails (`noreply@mdms.in`).
- `VITE_APP_URL` — Frontend base URL used when building password reset links (`http://localhost:5173`).

## Install and Run

```bash
npm install
npm run seed
```

Start the mock JSON Server in one terminal:

```bash
npm run server
```

Start the React application in another terminal:

```bash
npm run dev
```

## Email Delivery & Password Reset (`/dev/mailbox`)

This workspace uses the **`/dev/mailbox` mail preview** approach backed by the `mails` and `passwordResetTokens` collections in `db.json`:

- **Credentials emails**: Automatically generated when a zone is created with an admin or when a customer is added, containing the recipient's login email, role, and temporary password.
- **Forgot password (`/forgot-password`)**: Always displays a generic *"Check your email"* confirmation without revealing whether the email exists. For active accounts, a single-use token with a 30-minute expiry is saved to `passwordResetTokens` and a reset link email is written to `mails`.
- **Reset password (`/reset-password/:token`)**: Validates token existence, 30-minute expiry, and single-use status, updates the user's PBKDF2-SHA256 password hash, marks the token as `used: true`, and redirects to `/login`.
- **Dev Mailbox (`/dev/mailbox`)**: Inspect all outgoing credentials and password-reset emails locally and click reset links directly.

## Frontend setup

The MVC frontend requires the .NET 10 SDK. Run the Backend Web API and frontend in separate PowerShell terminals from the repository root. The backend must be running before you use the frontend.

In the first terminal, start the Backend using its HTTP launch profile (`http://localhost:5000`):

```powershell
dotnet run --project Backend/MDMS.API --launch-profile http
```

In the second terminal, point the frontend at the Backend and start it:

```powershell
$env:ApiSettings__BaseUrl = "http://localhost:5000"
dotnet run --project Frontend/MDMS.Web
```

The `ApiSettings__BaseUrl` environment variable maps to the `ApiSettings:BaseUrl` setting. The checked-in appsettings files contain only a safe placeholder; set your local backend URL in the terminal rather than committing a local value. The variable applies to the frontend process started from that terminal.
