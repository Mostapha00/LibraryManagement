"""Launch a disposable demonstration. No writes to the normal library databases."""
from pathlib import Path
from tempfile import TemporaryDirectory
import getpass
import os
import socket
import subprocess
import time
import sqlite3
from auth_smoke_test import Browser, account_fields, logout

root = Path(__file__).resolve().parents[1]
app = ["dotnet", str(root / "bin/Release/net8.0/LibraryManagement.dll")]


def main():
    password = getpass.getpass("Choose a temporary demo password (10+ characters, upper/lowercase and digit): ")
    if not (10 <= len(password) <= 128 and any(c.islower() for c in password)
            and any(c.isupper() for c in password) and any(c.isdigit() for c in password)):
        raise ValueError("Password does not meet the requirements.")
    with TemporaryDirectory() as folder, socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        address = f"http://127.0.0.1:{sock.getsockname()[1]}"
        sock.close()
        library = Path(folder) / "catalogue.db"
        env = dict(os.environ, ASPNETCORE_ENVIRONMENT="Development", Database__Provider="Sqlite",
                   ConnectionStrings__AuthenticationConnection=f"Data Source={folder}/users.db",
                   ConnectionStrings__SqliteConnection=f"Data Source={library}")
        server = subprocess.Popen(app + ["--urls", address], env=env, cwd=root)
        try:
            for _ in range(40):
                if server.poll() is not None:
                    raise RuntimeError("Demo startup failed")
                try:
                    Browser(address).request("/Account/Login")
                    break
                except OSError:
                    time.sleep(.2)
            sessions = {}
            for name, role in [("Amina Ben Ali", "admin"), ("Omar Haddad", "staff"),
                               ("Nour Mansour", "reader"), ("Yasmine Khelifi", "guest")]:
                browser = sessions[role] = Browser(address)
                email = role + "@example.test"
                fields = dict(account_fields(email, password), FullName=name)
                result = browser.submit("/Account/Register", fields)
                if result.status != 200 or "/Account/Register" in result.url:
                    raise RuntimeError("Demo registration failed")
                if role in ("admin", "staff"):
                    logout(browser)
                    subprocess.run(app + ["make-" + role, email], env=env, cwd=root, check=True)
            db = sqlite3.connect(library)
            free = [row[0] for row in db.execute("SELECT Id FROM Books WHERE Id NOT IN (SELECT BookId FROM Loans WHERE ReturnedOn IS NULL)")]
            db.close()
            reader = sessions["reader"]
            for book in free[:2]:
                reader.submit("/MyLoans/Borrow", dict(bookId=book), f"/MyLoans/Borrow?bookId={book}")
            sessions["guest"].submit(f"/Reservations/Reserve/{free[0]}", {}, f"/Books/Details/{free[0]}")
            for book, progress in zip(free, [45, 0, 100, 100]):
                reader.submit(f"/Shelf/Save/{book}", dict(progress=progress, stars=5 if progress == 100 else 0,
                              favorite=True, review="Worth a second read." if progress == 100 else ""), f"/Books/Details/{book}")
            print(f"Demo ready at {address} ? admin, staff, reader or guest @example.test")
            input("Press Enter to close the temporary demo. ")
        finally:
            server.terminate()
            server.wait()


if __name__ == "__main__":
    main()
