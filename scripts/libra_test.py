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
        auth = Path(d) / "accounts.db"
        library = Path(d) / "library.db"
        env = dict(os.environ, ASPNETCORE_ENVIRONMENT="Development",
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
        finally:
            server.terminate()
            server.wait()


if __name__ == "__main__":
    run()
