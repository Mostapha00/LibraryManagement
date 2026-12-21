"""Check account forms and role boundaries through real HTTP requests.

Run only against disposable library and account databases. The suite leaves its
test accounts in that disposable database and never prints passwords.
"""

import argparse
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
import datetime as dt
import http.cookiejar
import os
from pathlib import Path
import re
import sqlite3
import sys
import urllib.error
import urllib.parse
import urllib.request
import uuid

from smoke_test import PageParser, change_role, require, rejected_form, created_record, successful_save


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


@dataclass
class Response:
    status: int
    url: str
    html: str
    headers: object

    @property
    def parsed(self):
        return PageParser(self.html)


class Browser:
    def __init__(self, base_url):
        self.base_url = base_url.rstrip("/")
        self.cookies = http.cookiejar.CookieJar()
        self.opener = urllib.request.build_opener(
            NoRedirect(), urllib.request.HTTPCookieProcessor(self.cookies))

    def request(self, path, fields=None, follow=True):
        url = urllib.parse.urljoin(self.base_url + "/", path)
        require(urllib.parse.urlparse(url).netloc == urllib.parse.urlparse(self.base_url).netloc,
                "Refused to send a test request outside the configured server")
        data = None if fields is None else urllib.parse.urlencode(fields).encode()
        for _ in range(10):
            request = urllib.request.Request(url, data=data)
            try:
                result = self.opener.open(request, timeout=30)
            except urllib.error.HTTPError as error:
                result = error
            with result:
                page = Response(result.code, result.url, result.read().decode("utf-8"), result.headers)
            if not follow or page.status not in (301, 302, 303, 307, 308):
                return page
            target = urllib.parse.urljoin(url, page.headers.get("Location", ""))
            origin = urllib.parse.urlparse(self.base_url)
            destination = urllib.parse.urlparse(target)
            require((destination.scheme, destination.netloc) == (origin.scheme, origin.netloc),
                    "The app tried to redirect outside its own origin")
            url = target
            if page.status in (301, 302, 303):
                data = None
        raise AssertionError("Too many redirects")

    def token(self, path):
        page = self.request(path)
        require(page.status == 200, f"Token page {path}: HTTP {page.status}")
        value = page.parsed.inputs.get("__RequestVerificationToken")
        require(bool(value), f"Missing antiforgery token on {path}")
        return value

    def submit(self, path, fields, token_path=None, follow=True):
        token = self.token(token_path or path)
        return self.request(path, {"__RequestVerificationToken": token, **fields}, follow)


def login_redirect(page, context):
    require(page.status in (302, 303), f"{context}: expected login redirect, got HTTP {page.status}")
    require(urllib.parse.urlparse(page.headers.get("Location", "")).path.lower() == "/account/login",
            f"{context}: did not redirect to login")


def local_redirect(page, context):
    require(page.status in (302, 303), f"{context}: expected redirect, got HTTP {page.status}")
    location = page.headers.get("Location", "")
    destination = urllib.parse.urlparse(urllib.parse.urljoin(page.url, location))
    origin = urllib.parse.urlparse(page.url)
    require((destination.scheme, destination.netloc) == (origin.scheme, origin.netloc),
            f"{context}: unsafe external redirect")


def logout(browser):
    page = browser.submit("/Account/Logout", {}, token_path="/Books")
    require(page.status == 200, "Logout failed")
    login_redirect(browser.request("/Books", follow=False), "After logout")


def assert_secret_fields_empty(page):
    for field in ("Password", "ConfirmPassword"):
        require(not page.parsed.inputs.get(field), f"The form redisplayed {field}")


def account_fields(email, password):
    return {"FullName": "Authentication Test", "Email": email, "Password": password,
            "ConfirmPassword": password}


def stored_user(database, email):
    with sqlite3.connect(f"{database.as_uri()}?mode=ro", uri=True) as connection:
        connection.row_factory = sqlite3.Row
        return connection.execute("SELECT * FROM AspNetUsers WHERE NormalizedEmail = ?", (email.upper(),)).fetchone()


def assert_storage(database, email, password, expected_role):
    user = stored_user(database, email)
    require(user is not None, "Test account missing from the specified disposable authentication database")
    require(user["PasswordHash"] and password not in user["PasswordHash"], "Password is not safely hashed")
    with sqlite3.connect(f"{database.as_uri()}?mode=ro", uri=True) as connection:
        roles = connection.execute(
            "SELECT r.Name FROM AspNetRoles r JOIN AspNetUserRoles ur ON ur.RoleId=r.Id WHERE ur.UserId=?",
            (user["Id"],)).fetchall()
    require({row[0] for row in roles} == {expected_role}, "Incorrect account role in database")


def verify_existing(base_url, email):
    password = os.environ.get("LIBRARY_TEST_PASSWORD", "")
    require(bool(password), "Set LIBRARY_TEST_PASSWORD for --verify-existing-email")
    browser = Browser(base_url)
    page = browser.submit("/Account/Login", {"Email": email, "Password": password})
    require(page.status == 200 and "/account/login" not in page.url.lower(), "Existing account could not log in after restart")
    logout(browser)
    print("PASS: existing account login and logout after restart")


def run(base_url, auth_db):
    suffix = uuid.uuid4().hex[:12]
    password = "AccountTest9" + uuid.uuid4().hex
    reader_email = f"reader-{suffix}@example.test"
    staff_email = f"staff-{suffix}@example.test"
    anon = Browser(base_url)

    for path in ("/", "/Books", "/Books/Details/1", "/Categories", "/Members", "/Loans", "/MyLoans"):
        login_redirect(anon.request(path, follow=False), "Anonymous " + path)
    for path in ("/Books/Create", "/Members/Delete/1", "/Loans/Return/1"):
        login_redirect(anon.request(path, {}, follow=False), "Anonymous POST " + path)
    for action in ("Login", "Register"):
        page = anon.request(f"/Account/{action}")
        require(page.status == 200 and page.parsed.inputs.get("__RequestVerificationToken"), action + " form missing")
        require(anon.request(f"/Account/{action}", {}).status == 400, action + " accepted a POST without antiforgery")
    print("PASS: anonymous routes and authentication antiforgery protection")

    fields = account_fields(reader_email, password)
    bad_values = [
        {"Email": "invalid-address"},
        {"Password": "weak", "ConfirmPassword": "weak"},
        {"ConfirmPassword": password + "different"},
        {"FullName": "   "},
    ]
    for invalid in bad_values:
        page = anon.submit("/Account/Register", {**fields, **invalid})
        rejected_form(page, "Registration validation")
        assert_secret_fields_empty(page)
    require(stored_user(auth_db, reader_email) is None, "Invalid registration created an account")
    print("PASS: registration validation and no password redisplay")

    page = anon.submit("/Account/Register", {**fields, "Role": "Staff", "IsStaff": "true",
        "StaffInvitationCode": "any-old-invitation-code", "ReturnUrl": "https://example.invalid/steal"}, follow=False)
    local_redirect(page, "External registration return URL")
    page = anon.request(page.headers.get("Location", "/"))
    require(page.status == 200 and "/account/register" not in page.url.lower(), "Reader registration did not sign in")
    reader = anon
    assert_storage(auth_db, reader_email, password, "Reader")
    for path in ("/Books", "/Books/Details/1", "/Categories", "/Categories/Details/1", "/MyLoans"):
        require(reader.request(path).status == 200, "Reader cannot browse " + path)
    require(urllib.parse.urlparse(reader.request("/").url).path.lower().startswith("/discover"), "Reader dashboard exposed staff overview")
    for path in ("/Members", "/Loans", "/Books/Create", "/Books/Edit/1", "/Books/Delete/1",
                 "/Categories/Create", "/Categories/Edit/1", "/Categories/Delete/1", "/Members/Details/1"):
        require(reader.request(path).status == 403, "Reader gained staff GET access: " + path)
    reader_token = reader.token("/Books")
    for path in ("/Books/Create", "/Books/Edit/1", "/Books/Delete/1", "/Categories/Create",
                 "/Members/Create", "/Members/Delete/1", "/Loans/Create", "/Loans/Return/1", "/Loans/Delete/1"):
        require(reader.request(path, {"__RequestVerificationToken": reader_token, "Id": 1}).status == 403,
                "Reader gained staff POST access: " + path)
    require(reader.request("/Account/Logout", {}).status == 400, "Logout accepted a missing antiforgery token")
    cookie_before_get_logout = next(c.value for c in reader.cookies if c.name == "LibraryDesk.Identity")
    require(reader.request("/Account/Logout").status in (403, 404, 405), "GET logout changed the session")
    require(any(c.name == "LibraryDesk.Identity" and c.value == cookie_before_get_logout for c in reader.cookies),
            "GET logout changed the authentication cookie")
    require(reader.request("/Books", follow=False).status == 200, "GET logout signed out the reader")
    print("PASS: reader signup, role injection rejected, browsing allowed, staff routes denied")

    duplicate = Browser(base_url)
    page = duplicate.submit("/Account/Register", account_fields(reader_email.upper(), password))
    rejected_form(page, "Case-insensitive duplicate email")
    assert_secret_fields_empty(page)
    require(stored_user(auth_db, reader_email)["NormalizedEmail"] == reader_email.upper(), "Email normalization failed")

    staff = Browser(base_url)
    page = staff.submit("/Account/Register", account_fields(staff_email, password))
    require(page.status == 200 and "/account/register" not in page.url.lower(), "Second registration failed")
    assert_storage(auth_db, staff_email, password, "Reader")
    require(staff.request("/Members").status == 403, "A new account had staff access before make-staff")
    code, _ = change_role(auth_db, "make-staff", f"missing-{suffix}@example.test")
    require(code != 0, "make-staff succeeded for an email with no account")
    code, output = change_role(auth_db, "make-staff", staff_email)
    require(code == 0, "make-staff failed: " + output[-300:])
    assert_storage(auth_db, staff_email, password, "Staff")
    login_redirect(staff.request("/Books", follow=False), "Role change invalidated session")
    page = staff.submit("/Account/Login", {"Email": staff_email, "Password": password})
    require(page.status == 200 and "/account/login" not in page.url.lower(), "Login after make-staff failed")
    require(stored_user(auth_db, staff_email)["PasswordHash"] != stored_user(auth_db, reader_email)["PasswordHash"],
            "Accounts with the same password should have different salted password hashes")
    for path in ("/", "/Members", "/Loans", "/Books/Create", "/Categories/Create"):
        require(staff.request(path).status == 200, "Staff access failed: " + path)
    print("PASS: duplicate email rejected; sign-up makes readers and make-staff grants staff access")

    # Create a borrowing record with distinctive private information, then inspect a reader's page.
    private_name = "Private Borrower " + suffix
    category_id = created_record(staff, "Categories", {"Name": "Auth " + suffix, "Description": "Test"}, "Auth " + suffix)
    book_id = created_record(staff, "Books", {"Title": "Auth Book " + suffix, "Author": "Test Author",
        "Description": "A temporary authorization test book.", "CategoryId": category_id, "Language": "English"}, "Auth Book " + suffix)
    member_id = created_record(staff, "Members", {"FullName": private_name, "Email": f"private-{suffix}@example.test"}, private_name)
    today = dt.date.today()
    loan_id = created_record(staff, "Loans", {"BookId": book_id, "MemberId": member_id,
        "BorrowedOn": today.isoformat(), "DueOn": (today + dt.timedelta(days=14)).isoformat()}, "Auth Book " + suffix)
    details = reader.request(f"/Books/Details/{book_id}")
    require(details.status == 200, "Reader book details failed")
    for forbidden in (private_name, f"private-{suffix}@example.test", "/Members/Details/", "/Loans/Details/", "/Loans/Return/"):
        require(forbidden not in details.html, "Reader book page disclosed borrower data or staff action")
    successful_save(staff.submit(f"/Loans/Return/{loan_id}", {"Id": loan_id}), "Loans", loan_id)
    for entity, identifier in (("Loans", loan_id), ("Books", book_id), ("Members", member_id), ("Categories", category_id)):
        successful_save(staff.submit(f"/{entity}/Delete/{identifier}", {"Id": identifier}), entity)
    print("PASS: reader catalogue hides private borrowing records; staff CRUD still works")

    logout(reader)
    for return_url in ("https://example.invalid/steal", "//example.invalid/steal", "/\\example.invalid/steal"):
        page = reader.submit("/Account/Login", {"Email": reader_email, "Password": password,
            "ReturnUrl": return_url}, follow=False)
        local_redirect(page, "External login return URL")
        logout(reader)
    page = reader.submit("/Account/Login", {"Email": reader_email.upper(), "Password": password,
        "ReturnUrl": "/Books?availableOnly=true", "RememberMe": "true"}, follow=False)
    local_redirect(page, "Local login return URL")
    require(page.headers.get("Location") == "/Books?availableOnly=true", "Local return URL was lost")
    persistent = [c for c in reader.cookies if c.name == "LibraryDesk.Identity"]
    require(any(c.expires is not None and not c.discard for c in persistent), "Remember me did not create a persistent authentication cookie")
    require(any(any(key.lower() == "httponly" for key in c._rest) for c in persistent),
            "Authentication cookie is missing HttpOnly")
    require(any(any(key.lower() == "samesite" and str(value).lower() in ("lax", "strict")
                    for key, value in c._rest.items()) for c in persistent),
            "Authentication cookie is missing SameSite protection")
    logout(reader)
    page = reader.submit("/Account/Login", {"Email": reader_email, "Password": password, "RememberMe": "false"})
    require(page.status == 200 and "/account/login" not in page.url.lower(), "Normal login failed")
    session = [c for c in reader.cookies if c.name == "LibraryDesk.Identity"]
    require(any(c.discard and c.expires is None for c in session), "Normal login should use a session cookie")
    logout(reader)
    print("PASS: login, logout, local return URLs, and session/persistent cookies")

    unknown = Browser(base_url)
    unknown_result = unknown.submit("/Account/Login", {
        "Email": f"unknown-{suffix}@example.test", "Password": "WrongPassword9"})
    rejected_form(unknown_result, "Unknown login email")
    generic_text = " ".join(" ".join(unknown_result.parsed.text).split())
    locked = Browser(base_url)
    for attempt in range(5):
        page = locked.submit("/Account/Login", {"Email": reader_email, "Password": "WrongPassword9"})
        rejected_form(page, "Wrong password")
        assert_secret_fields_empty(page)
        if attempt == 0:
            require(" ".join(" ".join(page.parsed.text).split()) == generic_text,
                    "Unknown email and wrong password return different visible responses")
    rejected_form(locked.submit("/Account/Login", {"Email": reader_email, "Password": password}), "Locked account")
    user = stored_user(auth_db, reader_email)
    require(user["LockoutEnd"] is not None, "Failed logins did not persist lockout")
    login_redirect(locked.request("/Books", follow=False), "Locked account session")
    print("PASS: repeated wrong passwords lock the account and reject correct credentials during lockout")

    # Distinct form tokens and sessions exercise the unique normalized-email database constraint.
    race_email = f"race-{suffix}@example.test"
    clients = [Browser(base_url), Browser(base_url)]
    tokens = [client.token("/Account/Register") for client in clients]
    def register_once(index):
        return clients[index].request("/Account/Register", {
            "__RequestVerificationToken": tokens[index], **account_fields(race_email, password)}, follow=False)
    with ThreadPoolExecutor(max_workers=2) as pool:
        outcomes = list(pool.map(register_once, range(2)))
    require(sorted(page.status for page in outcomes) == [200, 302], "Concurrent registration did not return one success and one form error")
    require(next(page for page in outcomes if page.status == 200).parsed.errors, "Concurrent duplicate lacked validation error")
    assert_storage(auth_db, race_email, password, "Reader")
    print("PASS: concurrent duplicate registration produces one account")
    logout(staff)
    login_redirect(staff.request("/Members", follow=False), "Staff management route after logout")

    code, output = change_role(auth_db, "make-reader", staff_email)
    require(code == 0, "make-reader failed: " + output[-300:])
    assert_storage(auth_db, staff_email, password, "Reader")
    page = staff.submit("/Account/Login", {"Email": staff_email, "Password": password})
    require(page.status == 200 and staff.request("/Members").status == 403, "make-reader left staff access")
    logout(staff)
    print("PASS: make-reader takes staff access away")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base-url", default="http://localhost:5181")
    parser.add_argument("--auth-db", type=Path, help="Path to the running server's disposable authentication SQLite file.")
    parser.add_argument("--disposable", action="store_true", required=True,
                        help="Confirm that this server uses disposable library and authentication databases.")
    parser.add_argument("--verify-existing-email", help="Only verify login after restart; password comes from LIBRARY_TEST_PASSWORD.")
    args = parser.parse_args()
    try:
        if args.verify_existing_email:
            verify_existing(args.base_url, args.verify_existing_email)
        else:
            require(args.auth_db, "Provide --auth-db")
            database = args.auth_db.resolve()
            require(database.is_file(), "Start the test server first so its authentication database exists")
            require(database.name.lower() != "accounts.db", "Use a disposable authentication file, not App_Data/accounts.db")
            run(args.base_url, database)
    except (AssertionError, OSError, sqlite3.Error, urllib.error.URLError, TimeoutError) as error:
        print(f"FAIL: {error}", file=sys.stderr)
        return 1
    print("All authentication HTTP checks passed. Test accounts remain in the disposable database.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
