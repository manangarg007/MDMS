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
