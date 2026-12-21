# Library management

Library Desk is a small ASP.NET Core MVC project for four people. Phase 1 manages books, categories, members, and loans. It includes catalogue search, availability filters, borrowing, returns, and loan history.

Reader accounts can browse the catalogue, borrow available copies, and see their own loans. Staff accounts can manage the library and confirm returns. Both roles sign up, log in, and log out through the account pages. ASP.NET Core Identity stores password hashes and handles authentication cookies.

The project uses .NET 8, Entity Framework Core 8, and Razor views. SQLite is the default local database. SQL Server is available for the Code First migration workflow used in the exercises.

## Project introduction and diagrams

Use the [simple introduction](docs/diagrams/project-introduction.txt) in your report. The diagrams explain the implemented first phase:

- [Project overview](docs/diagrams/01-project-overview.png)
- [UML class diagram](docs/diagrams/02-class-diagram.png)
- [Borrowing and return workflow](docs/diagrams/03-borrowing-workflow.png)

The same folder contains editable SVG artwork, Mermaid `.mmd` sources, and [diagram notes](docs/diagrams/diagram-notes.txt). The AI chatbot appears only as a planned second phase. Run `py scripts/create_diagrams.py` with ReportLab, pypdf, and Poppler installed to regenerate the PDF and images.

## Run the project

1. Install the [.NET 8 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0).
2. Open a terminal in the folder that contains `LibraryManagement.csproj`.
3. Restore the packages and start the application.

```powershell
dotnet restore
dotnet run
```

4. Open [http://localhost:5180](http://localhost:5180).

The first launch creates `App_Data/library.db` and adds sample records. Accounts and roles use a separate SQLite file, `App_Data/accounts.db`, with their own migrations. Adding authentication does not recreate the library database or change its existing records. Later launches keep both sets of data.

On Windows, you can also run the launcher from PowerShell:

```powershell
.\start.ps1
```

The launcher uses an installed SDK or the local SDK prepared in this workspace. In Visual Studio 2022, install the **ASP.NET and web development** workload and open `LibraryManagement.csproj`.

## Create accounts and sign in

1. Open the app and select **Create an account**.
2. Enter your full name, email address, password, and password confirmation.
3. Select **Create account**. Every new account is a **Reader** account, and the app signs you in.
4. Use **Log out** to end the session, then **Log in** to return.

To give an account **Staff** access, the library owner runs this in the `LibraryManagement` folder, with the email the person signed up with:

```powershell
.\make-staff.ps1 someone@example.com
```

The person gets staff pages the next time they log in. To turn a staff account back into a reader account, add `-Remove`. The command uses the same SDK as `start.ps1` and works while the app is running.

Passwords must contain 10 to 128 characters, including an uppercase letter, a lowercase letter, and a number. The app rejects duplicate email addresses regardless of capitalization. **Keep me logged in on this device** keeps the authentication cookie after the browser closes. Without it, the cookie lasts for the browser session. Five failed password attempts lock the account for 15 minutes.

Readers can search books, filter availability, view book and category details, and borrow an available copy for 14 days. **My loans** shows their own active and returned loans. Readers cannot see other borrowers' records, change loan dates, manage the catalogue, or confirm physical returns. Staff have the existing management workflow. These rules apply to direct URLs and submitted forms, not only to visible buttons.

Account records and library `Member` records are separate. A reader's first successful borrowing creates a member and a `ReaderMembership` that links it to the signed-in account's ID. Later loans reuse that member. Existing accounts can borrow without signing up again. The app never connects an account to an existing member just because their email addresses match.

Sign-up can never create a staff account: only someone who can run commands on the computer that hosts the app can give staff access. No default staff password is included.

Email verification and password recovery are not implemented in this classroom version. Use HTTPS when hosting outside the local development environment.

## Borrow a book as a reader

1. Log in with your normal reader account.
2. Open **Books** and find an available copy.
3. Select **Borrow this book** and review the book and due date.
4. Confirm the loan. The app records today's date and a due date 14 days later.
5. Open **My loans** to see your current loans and returned history.
6. Bring the physical book back to the library. A staff account confirms the return.

The app assigns the loan to your account automatically. You do not choose a member or enter loan dates. If another person borrows that copy first, the app shows an availability message. Repeating the confirmation for your active loan does not create another loan.

## Lend and return books as staff

Log in with a staff account before following these steps.

1. Add a category, such as **Science**.
2. Add a book and select that category.
3. Add a member with a name and email address.
4. Open the book's details and choose **Lend this book**.
5. Select the member and enter the borrowing and due dates.
6. Open **Books** and filter for available books. The borrowed copy is absent.
7. Open the loan and confirm its return.
8. Open **Books** again. That copy is available for another loan.

Each book record represents one physical copy. A copy can have one active loan at a time. Returning a loan records today's date and preserves its history. Repeating the return does not change the first return date.

Only active loans can have their borrowing and due dates edited. To delete loan history, first return the loan. Books and members with loan history cannot be deleted until that history is deliberately removed. Categories containing books cannot be deleted.

## Run with SQL Server

Install SQL Server Express LocalDB, or provide a connection string for an existing SQL Server instance. The default connection in `appsettings.json` uses LocalDB and Windows authentication.

In PowerShell, select SQL Server and start the app:

```powershell
$env:Database__Provider = "SqlServer"
dotnet run
```

Startup applies the checked-in library migration. SQL Server and SQLite store separate library databases. Switching providers does not transfer library records. Authentication continues to use its separate SQLite `accounts.db` file, configured by `ConnectionStrings:AuthenticationConnection`.

For another SQL Server instance, set the connection string before starting the application:

```powershell
$env:ConnectionStrings__SqlServerConnection = "Server=localhost;Database=LibraryManagement;Trusted_Connection=True;TrustServerCertificate=True"
```

To return to SQLite in the same terminal:

```powershell
Remove-Item Env:Database__Provider -ErrorAction SilentlyContinue
Remove-Item Env:ConnectionStrings__SqlServerConnection -ErrorAction SilentlyContinue
dotnet run
```

## Change the database model

For SQL Server, restore the local EF tool, create a migration, and apply it:

```powershell
dotnet tool restore
dotnet ef migrations add DescribeYourChange --context ApplicationDbContext -- --Database:Provider=SqlServer
dotnet ef database update --context ApplicationDbContext -- --Database:Provider=SqlServer
```

Review the migration before applying it. Keep migration files in the project so every teammate uses the same schema.

SQLite quick-start mode uses `EnsureCreated`, so it does not apply SQL Server migrations. The reader borrowing upgrade adds its `ReaderMemberships` table to existing SQLite databases at startup and preserves existing records. Future model changes need an explicit SQLite upgrade too. Back up the database before changing its schema; do not delete a database that contains records you need.

`Data/seed-data.json` holds sample records. `ApplicationDbContext.OnModelCreating` registers them with `HasData`. SQL Server migrations freeze those values. SQLite adds them when creating a new database.

## Check the application

Build the project:

```powershell
dotnet build
```

To run the HTTP checks, install Python 3 and use disposable library and account databases. Start the application in a separate test terminal:

```powershell
$env:Database__Provider = "Sqlite"
$env:ConnectionStrings__SqliteConnection = "Data Source=App_Data/smoke-test.db"
$env:ConnectionStrings__AuthenticationConnection = "Data Source=App_Data/auth-smoke-accounts.db"
$env:Authentication__RateLimitPermitLimit = "200"
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --no-launch-profile --urls http://localhost:5181
```

Run the checks from a second terminal in the project folder:

```powershell
py scripts/auth_smoke_test.py --base-url http://localhost:5181 --auth-db App_Data/auth-smoke-accounts.db --disposable
py scripts/smoke_test.py --base-url http://localhost:5181 --auth-db App_Data/auth-smoke-accounts.db --disposable
py scripts/reader_borrowing_test.py --base-url http://localhost:5181 --auth-db App_Data/auth-smoke-accounts.db --library-db App_Data/smoke-test.db --disposable
```

The authentication script checks registration, login, logout, duplicate emails, role boundaries, the `make-staff` and `make-reader` commands, password hashing, lockout, cookies, safe return URLs, antiforgery protection, and private borrower data. It also submits two simultaneous registrations with the same email.

The library script signs in as a temporary staff account and submits real forms. It checks CRUD, catalogue filters, borrowing, availability, invalid dates, repeat returns, protected deletion, and antiforgery tokens. A successful run removes its own library records. Test accounts remain in the disposable authentication database. A failed run may leave its test records for inspection.

The reader borrowing script checks borrowing from an existing reader account, private loan history, fixed dates, identity tampering, duplicate submissions, antiforgery, staff-confirmed returns, and reborrowing. It also tests simultaneous first loans, competing readers, long email addresses, and isolation from existing members with matching emails. This script leaves its test records in the disposable databases for inspection.

The larger rate-limit setting is only for repeated automated test runs. Close the test terminal when finished. The normal limit remains 30 account submissions per five minutes per client address. The tests require `--disposable` so they are not accidentally run with the normal startup command.

The scripts sign up their staff account as a reader, then run the app's own `make-staff` command on the disposable authentication database. That command uses the build the test server is running, so start the server first. The scripts find `dotnet` through the `DOTNET_EXE` environment variable, the workspace SDK, or `PATH`.

To run `smoke_test.py` with an existing staff test account, pass `--email` instead of `--auth-db` and set its password in `LIBRARY_TEST_PASSWORD`. To check account persistence after a server restart, run `auth_smoke_test.py --base-url http://localhost:5181 --verify-existing-email your-test-email --disposable` with the same password environment variable.

For an automated persistent-cookie restart check, prepare an account before stopping the test server:

```powershell
py scripts/auth_restart_test.py prepare --base-url http://localhost:5181 --state-file App_Data/auth-restart-state.json --auth-db App_Data/auth-smoke-accounts.db --disposable
```

Restart the server with the same test configuration, then run the same command with `verify` instead of `prepare`. The state file contains only disposable test credentials and cookies. Keep it in the ignored `App_Data` folder. The helper never prints those values.

To check persistence, add `--keep-data`, restart the app with the same database, and open the details links printed by the script.

To generate SQL Server migration SQL without connecting to a database:

```powershell
dotnet tool restore
dotnet ef migrations script --context ApplicationDbContext -- --Database:Provider=SqlServer
```

Run that SQL workflow separately on a machine with a permitted .NET runtime and a SQL Server instance.

## Verification on this workspace

The staff-command update removed the staff invitation code. It passed the build with zero warnings and errors and all three HTTP suites, which now check that sign-up creates only readers, that `make-staff` grants staff access and refuses unknown emails, and that `make-reader` takes it away. In the running app, `make-staff.ps1` and `-Remove` changed a test account's role without stopping the server.

The reader borrowing update passed the Release build with zero warnings and errors, the reader borrowing HTTP suite, and both existing HTTP suites. Tests covered account ownership, 14-day dates, private loan history, staff-confirmed returns, repeat submissions, simultaneous borrowing, and long email addresses. The borrowing confirmation and saved My loans page were checked in Edge. The SQLite upgrade preserved all existing library and account rows.

The authentication Release build passed with zero warnings and errors. The full authentication HTTP suite and the existing library CRUD suite both passed against disposable SQLite databases. The checks covered reader and staff access, registration, login, logout, invitations, duplicate emails, password hashing, lockout, antiforgery, private borrower data, catalogue search, borrowing, returns, and protected deletion. Existing accounts and remembered login cookies survived a server restart. Account request limits returned HTTP 429 with retry guidance. The login and signup pages were inspected in Edge. SQL Server migration runtime checks remain unverified.

## Work as a team

Use [the four-person team plan](docs/team-plan.md) for module ownership, the data model, and a presentation order.

Use [the classroom demo guide](docs/demo-guide.txt) for a ten-minute demonstration, each person's speaking notes, sample data, and answers to likely questions.

This phase includes reader catalogue access, self-service borrowing, private loan history, and staff library management. The [phase plan](docs/phase-plan.md) records the future catalogue-based recommendation chatbot. Phase 1 contains no AI implementation or chatbot interface.
