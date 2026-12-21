# LIBRA

**Discover. Read. Connect.**

LIBRA is an ASP.NET Core MVC library for .NET 8. Razor views serve three workspaces. Identity handles accounts and password hashing. EF Core manages separate account and catalogue databases. No paid services or browser CDN requests are required.

## Run locally

Install the .NET 8 SDK and open a terminal at the repository root.

```powershell
dotnet restore
dotnet build -c Release
dotnet run
```

Open [the local app](http://localhost:5180). Windows users can also run `.\start.ps1`. Sign up with an email address, full name and password. New users are always Readers. The first startup creates the catalogue from the fixed sample data. There are no built-in passwords or automatic promotions based on email.

To grant the first administrator access, verify the account holder and use a terminal with access to the correct database. Replace the example with the registered email. Stop the Debug server before rebuilding it on Windows.

```powershell
.\make-admin.ps1 owner@example.org
.\make-staff.ps1 librarian@example.org
.\make-staff.ps1 librarian@example.org -Remove
```

Equivalent cross-platform commands are `dotnet run --no-launch-profile -- make-admin EMAIL`, `make-staff` and `make-reader` with the same prefix. Each replaces the account?s role. Role and activation changes invalidate existing sessions on their next request. The last enabled administrator cannot be disabled or demoted, including through the CLI. Sign back in after changing access.

## Permissions

| Workspace | What to do |
|---|---|
| Reader | Discover, search, borrow, request a renewal, reserve, review, track reading, view receipts and present a membership card. |
| Staff | Manage copies, categories, members, loans, returns, waiting lists and renewals. Scan identifiers and inspect the operational dashboard. |
| Admin | All staff actions plus user access, audit history, reports, exports and circulation settings. |

Every role can edit their own name, email and password in **My profile**. The current password is required. Existing passwords are never displayed. Email changes update the login name and linked member record. The app does not send verification emails. Staff manage borrower records separately from account access. Self-service borrowing is Reader-only.

## Demonstration

After a Release build, run `python scripts/demo.py` with Python 3.10+. Choose a temporary password at the prompt. Open the printed loopback URL in a private window. Use `admin@example.test`, `staff@example.test`, `reader@example.test` and `guest@example.test`. The script uses new temporary databases, sets up loans, a waiting reader, reviews and shelf progress, and removes those databases on exit. Uploaded cover files use the common web root.

### Phase 1 ? Identity and layout

- Inspect `Program.cs`, `Data/AccountAccess.cs`, the Profile and Users controllers and views, and `Views/Shared/_Layout.cshtml`.
- Sign in as Reader. Change the profile, sign in with the updated email, toggle the theme and sidebar, refresh, and check that /Users and /Members are denied.
- Sign in as Admin. Change another account to Staff. Test deactivation and reactivation, check the audit log and try disabling the only administrator.

### Phase 2 ? Circulation

- See `Data/Circulation.cs`, the migration folders, Loans, MyLoans, Reservations, Scan, Card and Inbox controllers, and `wwwroot/js/scan.js`.
- Each **Books** row is one physical copy. Add another row for an additional copy. Display B- identifiers on book details and M- identifiers on member details or the Reader card. QR codes contain only these identifiers. Verify the person separately.
- Use **Scan codes** on localhost or HTTPS. Scan both codes or type them, look them up, verify the member and confirm checkout. Scan an active copy to review its return. The reader can open a receipt from **My loans**.
- Borrow a copy, then join its queue from a second Reader account. Return the copy as Staff. Check **Reservations** and **Notifications** as the next reader. An expired or cancelled hold advances the queue. Initial loans last 14 days for self-service. Staff can grant one renewal on a current loan with no queue.
- The worker checks queues and due or overdue reminders at startup and every minute while the server runs. Pickup defaults to 48 hours and renewal to 7 days. Admin changes affect future allocations and approvals.

### Phase 3 ? Discovery and reporting

- See `Data/Discovery.cs`, Discover, Shelf and Reports controllers, `Views/Shared/_Rail.cshtml` and `wwwroot/js/reports.js`.
- Set a preferred category and annual target. Save a book at 0% for Want to read, 1?99% for Currently reading or 100% for Completed. Finish two books in the same month to complete the challenge. Each completed shelf entry counts for 100 XP. Moving it back or removing it changes the totals. Review text is public to signed-in readers and staff.
- Recommendations score matching categories, authors and themes using preferences, borrowing, favorites and ratings. Popularity and aggregate ratings support new accounts. Recent additions use copy IDs. Trending uses the last 30 days. Mood choices map to catalogue categories.
- Admin analytics filters by borrowing date. Active readers are distinct borrowers in the selected period. Inventory and utilization are current. Distinct titles use title and author. CSV and PDF contain reader activity, so handle downloads as private records.
- ML.NET could use implicit feedback from loans and ratings for matrix factorization, and monthly counts for forecasting. With the small initial catalogue and sparse history, the explainable scorer is more appropriate. Evaluate a trained model against this baseline on held-out later loans before deployment.

## Database and operational notes

- SQLite defaults to `App_Data/accounts.db` and `App_Data/library.db`. Stop the app and back up both databases, including any WAL files and `wwwroot/images/books`, before upgrading. To restore, stop the server and restore the matching backups together.
- Identity migrations live under `Migrations/Identity`. SQLite uses `SqliteLibrary` and `Migrations/Sqlite`. Startup upgrades legacy membership and cover fields before recording the existing catalogue baseline. Later migrations are additive. Never manually run the initial catalogue migration against a legacy database before its first upgraded startup.
- The optional SQL Server catalogue uses `ApplicationDbContext` and the root migrations. Select it using `Database__Provider=SqlServer` and configure `ConnectionStrings__SqlServerConnection`. Identity remains on SQLite. Use `dotnet tool restore` before scaffolding migrations and specify the context and provider explicitly.
- `Reading`, `Desk` and `Administration` policies protect MVC actions. The fallback requires Staff or Admin. Global antiforgery validation covers unsafe methods. Identity and catalogue writes use separate databases and do not share a distributed transaction. Audit history includes profile, role, settings and desk operations. The UI shows the latest 100 entries.
- Use HTTPS in production, set allowed hosts, persist protected Data Protection keys and restrict filesystem access. Development launch settings are for local use only.
- Client libraries in `wwwroot/vendor` include qrcode-generator 1.4.4, jsQR 1.4.0, Chart.js 4.4.9 and pdfmake 0.2.20 with Roboto. Their license notices ship with the sources.

## Tests

```powershell
dotnet build -c Release
python scripts/libra_test.py
$env:LIBRA_REGRESSION = '1'
python scripts/libra_test.py
```

The test harness starts its own loopback server and uses disposable databases. The regression option includes the earlier authentication, reader concurrency and catalogue CRUD suites. Test camera permissions and a physical card separately on the target device. Older diagrams in docs describe the original teaching project.
