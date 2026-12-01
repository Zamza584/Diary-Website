# PostgreSQL database

The application uses PostgreSQL through Npgsql. Configure
`ConnectionStrings:DefaultConnection` or the
`ConnectionStrings__DefaultConnection` environment variable. For example:

```text
Host=your-neon-host;Port=5432;Database=your-database;Username=your-user;Password=<your-password>;SSL Mode=Require
```

The application applies EF Core migrations at startup. Set the database
connection string securely in the hosting provider; do not commit credentials.

## Deploy with Docker on Render

Create a Render Web Service connected to this repository and select the Docker
runtime. Render builds the root `Dockerfile` and provides the `PORT` environment
variable. Configure `ConnectionStrings__DefaultConnection` with the Neon
PostgreSQL connection string, plus `DataProtection__Certificate__Password` and
either `DataProtection__Certificate__Base64` or
`DataProtection__Certificate__Path`. See
[RENDER-DOCKER-DEPLOYMENT.text](./RENDER-DOCKER-DEPLOYMENT.text) for exact
Render setup steps and certificate handling.

Production Data Protection keys are stored in the PostgreSQL
`DataProtectionKeys` table and wrapped with the configured RSA certificate.
Database migrations run before Data Protection keys are used. No Render
Persistent Disk is required. Startup fails if the Production certificate is
missing or invalid; the application does not create or replace it.

Keep the certificate and password outside Git and the Docker image. Preserve
the exact certificate for as long as data protected by its keys is retained.
Back up the Neon database and certificate separately and securely, and restore
them together. Losing the certificate or key table makes encrypted journal
content unreadable and invalidates protected cookies.

This deployment is intended for a fresh database and key ring. If the Neon
database still contains encrypted data protected by the deleted key ring, that
data cannot be decrypted with newly generated keys. Use an empty database for
the fresh deployment; the app does not automatically delete existing data.

## Import existing SQLite data

Back up the SQLite database before importing. Set the PostgreSQL connection
string, then run the importer once against the existing file:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=your-neon-host;Port=5432;Database=your-database;Username=your-user;Password=<your-password>;SSL Mode=Require"
dotnet run -- --import-sqlite "App_Data\NoteKeeping.db"
```

The importer applies PostgreSQL migrations, then copies users, notebooks, and
notes in a transaction while preserving their IDs. It refuses to import unless
the PostgreSQL tables are empty. The SQLite file is opened read-only and is not
modified. Imported plaintext journal content is encrypted using the configured
Data Protection key ring.

## Journal data encryption and key backups

Note text and notebook titles are protected with ASP.NET Core Data Protection
before EF Core writes them to PostgreSQL. The application name `NoteKeeping`
and the purposes `NoteKeeping.NoteText.v1` and
`NoteKeeping.NotebookTitle.v1` are part of the encryption contract and must
remain stable.

The Data Protection key ring also protects authentication cookies. Losing the
Production keys are stored in the `DataProtectionKeys` table; local development
keys are stored in the development key directory. Losing the applicable keys
makes existing encrypted journal content unreadable and invalidates protected
cookies. Back up the Production database and its certificate securely and
restore them together.

For local development, the key ring defaults to
`App_Data\DataProtection-Keys`. Set `DataProtection__KeysPath` to use a
different local directory. Production uses the PostgreSQL key repository and
does not read or write this local directory. The repository excludes local key
files and the Docker build context excludes `App_Data\DataProtection-Keys`.
Because Development and Production use different key repositories, use a
separate development database as well; do not point Development at the
Production database.
