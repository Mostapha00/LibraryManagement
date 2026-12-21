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
        finally:
            server.terminate()
            server.wait()


if __name__ == "__main__":
    run()
