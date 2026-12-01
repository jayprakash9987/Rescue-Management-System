# RESQNET Disaster Rescue System

This repository contains two independent applications:

- **DisasterRescueSystem** — ASP.NET Core MVC incident coordination app using MongoDB for operational data and account identity, and SignalR.
- **resqnet-auth** — standalone React and Express authentication service using MongoDB. It has its own setup and is not connected to the ASP.NET application's identity database.

## DisasterRescueSystem

### Requirements

- .NET 10 SDK
- MongoDB 7+ locally or a MongoDB connection string
- SQL Server only when importing existing operational data from a legacy SQL database

### Run locally

From the repository root:

```powershell
Set-Location .\DisasterRescueSystem
dotnet restore
dotnet run --launch-profile http
```

Open [http://localhost:5133](http://localhost:5133). Agencies, alerts, missions, resources, locations, reports, notifications, and email verification challenges are stored in MongoDB collections in the configured database. The app creates its MongoDB indexes and initial resource categories at startup.

Account credentials and roles are stored in MongoDB as well. The default development configuration connects to `mongodb://127.0.0.1:27017` and uses the `DisasterRescueSystemIdentity` database. For another MongoDB deployment, set these server-side environment variables before starting the app:

```powershell
$env:MongoDB__ConnectionString = "your-mongodb-connection-string"
$env:MongoDB__DatabaseName = "DisasterRescueSystemIdentity"
```

Keep authenticated MongoDB connection strings in environment variables or a secret manager; never put them in frontend code or commit them.

If the app has existing operational data in SQL Server, configure `ConnectionStrings__DefaultConnection` to that legacy database for the first startup. The app copies the operational collections into MongoDB once and records completion in MongoDB; it does not delete or modify the SQL source. The migration is retried on later startups if SQL Server is unavailable. After the completion marker exists, SQL Server is not needed for application operations.

Build the app with:

```powershell
dotnet build
```

### Railway deployment preparation

The ASP.NET app can be built by Railway from the `DisasterRescueSystem` directory using its `Dockerfile`. Keep the service private until the administrator account has a strong, rotated password. A private Railway service is not a public website link.

Before deploying, provide Railway variables using its private variable/secrets settings:

- `MongoDB__ConnectionString` — a network-accessible MongoDB connection string.
- `MongoDB__DatabaseName` — the app database name for both operational data and Identity.
- `ASPNETCORE_ENVIRONMENT` — `Production`.

`ConnectionStrings__DefaultConnection` is only needed temporarily when importing records from an existing SQL Server deployment. A Railway container cannot use the checked-in LocalDB endpoint; provide a reachable legacy SQL Server connection for that first import, or migrate those records separately. Do not copy connection strings or passwords into source control. Setting `InitialAdmin__Password` only creates an administrator when that email is absent; it does not rotate an existing account's password.

This repository is prepared for a Railway Docker build, but deployment and data migration still require an authenticated Railway project and hosted database connection details. Do not enable public networking until the administrator password is rotated and external access has been tested.

### Accounts and roles

Public registrations are assigned the `RescueTeam` role. The app also uses `RescueAgency`, `EmergencyAuthority`, and `SuperAdmin` roles. Alert creation is available to signed-in users in these roles.

No default administrator password or sample alert/agency records are created. To provision an initial administrator on startup, set these environment variables before running the app:

```powershell
$env:InitialAdmin__Email = "admin@example.com"
$env:InitialAdmin__Password = "Use-a-strong-password"
```

The password is stored as an ASP.NET Identity hash in MongoDB. Keep real credentials out of source control.

### Firebase sign-in

Firebase is the only sign-in and registration flow in the MVC app. Email/password registration requires Firebase email verification; the login page also sends password-reset emails through Firebase. The server verifies Firebase ID tokens with the Firebase Admin SDK before issuing the RESQNET authentication cookie. New users receive the `RescueTeam` role. A verified Firebase email matching an existing MongoDB account links to that account and preserves its existing roles. Existing users must create and verify a Firebase account with the same email; their previous RESQNET password is no longer accepted.

The configured `Firebase:AdminEmail` receives the `SuperAdmin` role after Firebase verifies that email during sign-in. Keep this value restricted to the intended administrator.

The public Firebase web-app configuration is in `appsettings.json`. Enable the **Email/Password** and **Google** providers under Firebase Authentication, and ensure `localhost` is an authorized domain for development. Configure the downloaded Firebase service-account JSON by setting `Firebase__ServiceAccountPath` to its full path in the process environment or a secret manager. Keep that JSON outside the repository; never paste its private key into `appsettings.json` or commit it. The Firebase web API key is client configuration, not the service-account credential.

Firebase CLI is only needed if you deploy to Firebase Hosting; it is not required for Firebase sign-in in this ASP.NET app.

Disaster alerts are persisted in MongoDB and published to connected clients through the `/hubs/rescue` SignalR hub.

## Standalone `resqnet-auth` service

Follow [resqnet-auth/README.md](./resqnet-auth/README.md) for its Node.js, MongoDB, Google OAuth, and SMTP configuration. The server tests can be run from `resqnet-auth/server` with `npm test`; build the React client from `resqnet-auth/client` with `npm run build`.

## Configuration and secrets

Local `.env` files, .NET build output, Node dependencies, and IDE state are ignored by Git. Start from the committed `.env.example` files where applicable, and provide real credentials through local environment variables or another secret manager.
