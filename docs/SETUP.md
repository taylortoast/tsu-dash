# TSU Project Dashboard Setup

## SQL Server

Run the scripts in this order in SSMS against the SQL Server instance that will host the app:

1. `database/000_create_database.sql`
2. `database/001_create_schema.sql`
3. `database/002_seed_sections.sql`
4. `database/003_indexes.sql`
5. `database/004_bootstrap_admin_template.sql`

Before running `004_bootstrap_admin_template.sql`, replace `AREA52\tsu.chief` with the first TSU Chief Windows/CAC username.

`005_optional_seed_dev_data.sql` is only for local smoke testing. Do not run it in production unless sample data is wanted.

## Connection String

Update `Web.config` if the SQL Server instance is not the local default instance:

```xml
<add name="TSUDashboardDb"
     connectionString="Data Source=localhost;Initial Catalog=TSU_Project_Dashboard;Integrated Security=True;TrustServerCertificate=True"
     providerName="System.Data.SqlClient" />
```

The IIS application pool identity must have read/write permission to `TSU_Project_Dashboard`, or the connection string must be changed to use an approved SQL login.

## IIS Application

Create a new IIS application that points to this folder:

```text
C:\Users\Admin\Documents\Web\TSU_Dashboard
```

Recommended IIS settings:

- Application pool: .NET Framework 4.x, Integrated pipeline.
- Authentication: Windows Authentication enabled.
- Authentication: Anonymous Authentication disabled for operational/CAC use.
- ASP.NET Impersonation: disabled.
- WebSocket Protocol: installed/enabled in Windows Features and IIS.
- Default document: `index.html`.

The app uses IIS/CAC only for identity. Application authorization is controlled by the local `dbo.Users` table. ASP.NET impersonation should remain disabled; the app reads the authenticated user from `HttpContext.Current.User.Identity.Name`, not from the worker-process identity.

The public board uses `api/public-board/socket.ashx` for realtime update notifications. Post create, update, activate, and deactivate endpoints broadcast a lightweight change message; the board then reloads data from `api/public-board/active-posts.ashx`. The board performs an initial data load and then relies on WebSocket notifications for updates.

`public-board-v2.html` is a second public display layout. It shows only TSUI, TSUL, and TSUS columns and includes a rotating information ticker above the footer.

## First Admin

The first admin account must be bootstrapped in SQL because pending users cannot access `user-admin.html`.

1. Visit the app once with the TSU Chief account, or update the bootstrap script directly.
2. Run `database/004_bootstrap_admin_template.sql` with the correct Windows username.
3. Reopen the app. The active admin user should route to `section-dashboard.html` and see admin navigation.

## RUMP

RUMP integration is intentionally stubbed in v1:

- `api/rump/search.ashx`
- `api/rump/prefill.ashx`

These endpoints currently return an empty prefill response. When RUMP tables and fields are identified, add read-only lookup logic there. Do not change public board, CRUD dashboard, or command page reads to use RUMP directly.
