# RESQNET Disaster Rescue System

This repository contains two independent applications:

- **DisasterRescueSystem** — ASP.NET Core MVC incident coordination app using SQL Server for operations data, MongoDB for account identity, and SignalR.
- **resqnet-auth** — standalone React and Express authentication service using MongoDB. It has its own setup and is not connected to the ASP.NET application's identity database.

## DisasterRescueSystem

### Requirements

- .NET 10 SDK
- SQL Server LocalDB for the default development connection, or another SQL Server connection string
- MongoDB 7+ locally or a MongoDB connection string for account storage

### Run locally

From the repository root:

```powershell
Set-Location .\DisasterRescueSystem
dotnet restore
dotnet run --launch-profile http
```

Open [http://localhost:5133](http://localhost:5133). The app applies EF Core migrations at startup. The default connection uses LocalDB and is configured in `appsettings.json`; override it with the `ConnectionStrings__DefaultConnection` environment variable when using another SQL Server.

Account credentials and roles are stored in MongoDB. The default development configuration connects to `mongodb://127.0.0.1:27017` and uses the `DisasterRescueSystemIdentity` database. For another MongoDB deployment, set these server-side environment variables before starting the app:

```powershell
$env:MongoDB__ConnectionString = "your-mongodb-connection-string"
$env:MongoDB__DatabaseName = "DisasterRescueSystemIdentity"
```

Keep authenticated MongoDB connection strings in environment variables or a secret manager; never put them in frontend code or commit them.

Build the app with:

```powershell
dotnet build
```

### Railway deployment preparation

The ASP.NET app can be built by Railway from the `DisasterRescueSystem` directory using its `Dockerfile`. Keep the service private until the administrator account has a strong, rotated password. A private Railway service is not a public website link.

Before deploying, provide Railway variables using its private variable/secrets settings:

- `ConnectionStrings__DefaultConnection` — a network-accessible SQL Server connection string.
- `MongoDB__ConnectionString` — a network-accessible MongoDB connection string.
- `MongoDB__DatabaseName` — the Identity database name.
- `ASPNETCORE_ENVIRONMENT` — `Production`.

The checked-in development configuration points to local services (LocalDB and `127.0.0.1`); those endpoints cannot be used by a Railway container. Existing SQL Server records and MongoDB Identity accounts must be backed up and migrated to reachable hosted databases before switching the service over. Do not copy connection strings or passwords into source control. Setting `InitialAdmin__Password` only creates an administrator when that email is absent; it does not rotate an existing account's password.

This repository is prepared for a Railway Docker build, but deployment and data migration still require an authenticated Railway project and hosted database connection details. Do not enable public networking until the administrator password is rotated and external access has been tested.

### Accounts and roles

Public registrations are assigned the `RescueTeam` role. The app also uses `RescueAgency`, `EmergencyAuthority`, and `SuperAdmin` roles. Alert creation is available to signed-in users in these roles.

No default administrator password or sample alert/agency records are created. To provision an initial administrator on startup, set these environment variables before running the app:

```powershell
$env:InitialAdmin__Email = "admin@example.com"
$env:InitialAdmin__Password = "Use-a-strong-password"
```

The password is stored as an ASP.NET Identity hash in MongoDB. Keep real credentials out of source control.

### Google sign-in

Google sign-in is enabled when both values are configured:

```powershell
$env:Authentication__Google__ClientId = "your-google-client-id"
$env:Authentication__Google__ClientSecret = "your-google-client-secret"
```

For the HTTP development profile, add `http://localhost:5133/signin-google` as an authorized redirect URI for the Google OAuth web client. Do not commit the client secret.

Disaster alerts are persisted in SQL Server and published to connected clients through the `/hubs/rescue` SignalR hub.

## Standalone `resqnet-auth` service

Follow [resqnet-auth/README.md](./resqnet-auth/README.md) for its Node.js, MongoDB, Google OAuth, and SMTP configuration. The server tests can be run from `resqnet-auth/server` with `npm test`; build the React client from `resqnet-auth/client` with `npm run build`.

## Configuration and secrets

Local `.env` files, .NET build output, Node dependencies, and IDE state are ignored by Git. Start from the committed `.env.example` files where applicable, and provide real credentials through local environment variables or another secret manager.
