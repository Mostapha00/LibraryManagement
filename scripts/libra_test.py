"""Run after dotnet build -c Release. Uses isolated databases and loopback HTTP."""
import os, subprocess, sqlite3, tempfile, time, socket, uuid
from pathlib import Path
from auth_smoke_test import Browser, account_fields, logout

root = Path(__file__).resolve().parents[1]
app = ["dotnet", str(root / "bin/Release/net8.0/LibraryManagement.dll")]


def run():
    with tempfile.TemporaryDirectory() as d, socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        url = f"http://127.0.0.1:{sock.getsockname()[1]}"
        sock.close()
        auth = Path(d) / "test-accounts.db"
        library = Path(d) / "test-library.db"
        env = dict(os.environ, ASPNETCORE_ENVIRONMENT="Development", Database__Provider="Sqlite",
                   ConnectionStrings__AuthenticationConnection=f"Data Source={auth}",
                   ConnectionStrings__SqliteConnection=f"Data Source={library}",
                   Authentication__RateLimitPermitLimit="500")
        server = subprocess.Popen(app + ["--urls", url], cwd=root, env=env)
        try:
            for _ in range(100):
                if server.poll() is not None:
                    raise RuntimeError("Startup failed")
                try:
                    Browser(url).request("/Account/Login")
                    break
                except OSError:
                    time.sleep(.15)
            pw = "Ab1" + uuid.uuid4().hex
            def actor(role):
                browser = Browser(url)
                email = role + "@example.org"
                assert browser.submit("/Account/Register", account_fields(email, pw)).status == 200
                if role != "reader":
                    logout(browser)
                    subprocess.run(app + ["make-" + role, email], cwd=root, env=env, check=True)
                    assert browser.submit("/Account/Login", dict(Email=email, Password=pw)).status == 200
                assert browser.request("/Profile").status == 200
                assert browser.request("/Users").status == (200 if role == "admin" else 403)
                assert browser.request("/Members").status == (403 if role == "reader" else 200)
                assert browser.request("/MyLoans").status == (200 if role == "reader" else 403)
                return browser

            reader, staff, admin = map(actor, ["reader", "staff", "admin"])
            with sqlite3.connect(auth) as db:
                def uid(role):
                    return db.execute("select Id from AspNetUsers where Email=?", (role+"@example.org",)).fetchone()[0]
                def change(role, target, enabled):
                    return admin.submit("/Users/Change", dict(id=uid(role), role=target, enabled=enabled), "/Users")
                assert "Keep at least" in change("admin", "Reader", True).html
                assert "Keep at least" in change("admin", "Admin", False).html
                assert change("staff", "Staff", False).status == 200
                assert "/Account/Login" in staff.request("/Members").url
                change("staff", "Staff", True)
            db.close()
            updated = dict(FullName="New Name", Email="new@example.org", CurrentPassword=pw,
                           NewPassword=pw+"2", ConfirmPassword=pw+"2")
            assert "Profile saved" in reader.submit("/Profile", updated).html
            logout(reader)
            assert "/Account/Login" not in reader.submit("/Account/Login", dict(Email=updated["Email"], Password=pw+"2")).url
            print("Access and profile tests passed")
            queue = Browser(url)
            queue.submit("/Account/Register", account_fields("queue@example.org", pw))
            assert "M-" in queue.submit("/Card/Issue", {}, "/Card").html
            with sqlite3.connect(library) as db:
                book = db.execute("SELECT Id FROM Books WHERE Id NOT IN (SELECT BookId FROM Loans)").fetchone()[0]
                detail = f"/Books/Details/{book}"
                borrow = f"/MyLoans/Borrow?bookId={book}"
                assert reader.submit("/MyLoans/Borrow", dict(bookId=book), borrow).status == 200
                loan, member = db.execute("SELECT Id,MemberId FROM Loans WHERE BookId=?", (book,)).fetchone()
                assert reader.request(f"/Card/Receipt/{loan}").status == 200
                assert queue.request(f"/Card/Receipt/{loan}").status == 404
                assert "Review return" in admin.request(f"/Scan?book=B-{book}&member=M-{member}").html
                assert reader.submit(f"/Reservations/Renew/{loan}", {}, "/MyLoans").status == 200
                assert "Approve" in admin.request("/Reservations").html
                assert admin.submit(f"/Reservations/Decide/{loan}", dict(approve=True), "/Reservations").status == 200
                assert db.execute("SELECT Renewed FROM Loans WHERE Id=?", (loan,)).fetchone()[0]
                loan_path = f"/Loans/Details/{loan}"
                assert "no overdue loans" in admin.submit(f"/Loans/Remind/{loan}", {}, loan_path).html
                db.execute("UPDATE Loans SET DueOn=DATE('now','-1 day') WHERE Id=?", (loan,))
                db.commit()
                assert reader.request(f"/Loans/Remind/{loan}", {}).status == 403
                assert admin.request(f"/Loans/Remind/{loan}", {}).status == 400
                assert "Return reminder sent" in admin.submit(f"/Loans/Remind/{loan}", {}, loan_path).html
                assert "already been sent" in admin.submit(f"/Loans/RemindMember/{member}", {}, f"/Members/Details/{member}").html
                assert "Return reminder:" in reader.request("/Inbox").html
                assert "Return reminder:" not in queue.request("/Inbox").html
                for _ in range(2):
                    assert queue.submit(f"/Reservations/Reserve/{book}", {}, detail).status == 200
                assert db.execute("SELECT COUNT(*) FROM Holds").fetchone()[0] == 1
                assert admin.submit(f"/Loans/Return/{loan}", dict(Id=loan)).status == 200
                assert "Ready until" in queue.request("/Reservations").html
                assert "is ready" in queue.request("/Inbox").html
                assert "reserved for another" in reader.submit("/MyLoans/Borrow", dict(bookId=book), borrow).html
                assert queue.submit("/MyLoans/Borrow", dict(bookId=book), borrow).status == 200
                assert db.execute("SELECT COUNT(*) FROM Holds").fetchone()[0] == 0
            db.close()
            print("Circulation tests passed")
            for path in ["/Discover", "/Shelf", "/Inbox", "/Card", "/Discover?mood=Bold", "/Discover/Surprise"]:
                assert reader.request(path).status == 200, path
            assert reader.request("/Reports").status == 403
            assert admin.request("/Shelf").status == 403
            assert "Inventory today" in admin.request("/Reports").html
            assert admin.request("/Reports?from=2026-02-01&to=2026-01-01").status == 400
            assert "settings saved" in admin.submit("/Reports/Settings", dict(pickupHours=24,renewalDays=5), "/Reports").html
            assert reader.submit("/Shelf/Goal", dict(target=20, category=1), "/Shelf").status == 200
            for bid in [1, 2]:
                assert reader.submit(f"/Shelf/Save/{bid}", dict(progress=100,favorite=True,stars=5,review="A fine read"),
                                     f"/Books/Details/{bid}").status == 200
            assert "200 XP" in reader.request("/Shelf").html
            assert "Monthly challenge complete" in reader.request("/Inbox").html
            assert "A fine read" in admin.request("/Books/Details/1").html
            assert reader.submit("/Shelf/Save/1",dict(progress=101),"/Shelf").status == 400
            print("Discovery, goals, reviews and reporting tests passed")
            if os.getenv("LIBRA_BROWSER_TEST"):
                subprocess.run(["node", os.environ["LIBRA_BROWSER_TEST"], url],
                               env=dict(os.environ, TEST_PW=pw), check=True)
            if os.getenv("LIBRA_REGRESSION"):
                import auth_smoke_test, reader_borrowing_test, smoke_test
                os.environ["LIBRA_BUILD"] = "Release"
                auth_smoke_test.run(url, auth)
                reader_borrowing_test.run(url, auth, library)
                smoke_test.run(url, False, auth_db=auth)
        finally:
            server.terminate()
            server.wait()


if __name__ == "__main__":
    run()
