"""Exercise reader borrowing through HTTP against disposable SQLite databases.

The suite creates staff, readers, books, members, and loans. Test records remain
in the disposable databases for inspection. Passwords and invitation codes are
never printed. Database connections are read-only; mutations use the app forms.
"""

import argparse
from concurrent.futures import ThreadPoolExecutor
import datetime as dt
from pathlib import Path
import sqlite3
import sys
import urllib.error
import urllib.parse
import uuid

from auth_smoke_test import (
    Browser, account_fields, local_redirect, login_redirect, logout, stored_user,
)
from smoke_test import created_record, rejected_form, require, successful_save


def rows(database, sql, parameters=()):
    with sqlite3.connect(f"{database.as_uri()}?mode=ro", uri=True) as connection:
        connection.row_factory = sqlite3.Row
        return connection.execute(sql, parameters).fetchall()


def memberships(database, user_id):
    return rows(database, "SELECT * FROM ReaderMemberships WHERE UserId=?", (user_id,))


def loans(database, book_id):
    return rows(database, "SELECT * FROM Loans WHERE BookId=? ORDER BY Id", (book_id,))


def library_counts(database):
    return tuple(rows(database, f"SELECT COUNT(*) AS Total FROM {table}")[0]["Total"]
                 for table in ("Members", "Loans", "ReaderMemberships"))


def register(base_url, email, password, name, invitation=""):
    browser = Browser(base_url)
    page = browser.submit("/Account/Register", {
        **account_fields(email, password, invitation), "FullName": name,
    })
    require(page.status == 200 and "/account/register" not in page.url.lower()
            and not page.parsed.errors, "Test account registration failed")
    return browser


def login(base_url, email, password):
    browser = Browser(base_url)
    page = browser.submit("/Account/Login", {"Email": email, "Password": password})
    require(page.status == 200 and "/account/login" not in page.url.lower(),
            "Existing reader account could not log in")
    return browser


def borrow(browser, book_id, **extra_fields):
    return browser.submit("/MyLoans/Borrow", {"bookId": book_id, **extra_fields},
                          token_path=f"/MyLoans/Borrow?bookId={book_id}")


def assert_my_loans(page):
    require(page.status == 200, f"My loans returned HTTP {page.status}")
    require(urllib.parse.urlparse(page.url).path.lower().rstrip("/") in
            ("/myloans", "/myloans/index"), "Borrow did not redirect to My loans")
    require(not page.parsed.errors, "My loans contains a validation error")


def run(base_url, invitation_file, auth_db, library_db):
    invitation = invitation_file.read_text(encoding="utf-8").strip()
    require(bool(invitation), "The staff invitation file is empty")
    suffix = uuid.uuid4().hex[:12]
    password = "ReaderTest9" + uuid.uuid4().hex
    today = dt.date.today()
    due = today + dt.timedelta(days=14)
    reader_email = f"reader-{suffix}@example.test"
    reader_name = "Reader Borrower " + suffix
    legacy_name = "Private Legacy Borrower " + suffix

    staff = register(base_url, f"staff-{suffix}@example.test", password,
                     "Reader Test Staff", invitation)
    category_id = created_record(staff, "Categories", {
        "Name": "Reader Test " + suffix, "Description": "Disposable reader tests",
    }, "Reader Test " + suffix)
    books = []
    titles = []
    for number in range(7):
        title = f"Reader Book {suffix} {number}"
        titles.append(title)
        books.append(created_record(staff, "Books", {
            "Title": title, "Author": "Reader Test Author",
            "Description": "Disposable borrowing test book.",
            "CategoryId": category_id, "Language": "English",
        }, title))
    legacy_member = created_record(staff, "Members", {
        "FullName": legacy_name, "Email": reader_email,
    }, legacy_name)
    legacy_loan = created_record(staff, "Loans", {
        "BookId": books[0], "MemberId": legacy_member,
        "BorrowedOn": today.isoformat(), "DueOn": due.isoformat(),
    }, titles[0])

    anon = Browser(base_url)
    for path in ("/MyLoans", f"/MyLoans/Borrow?bookId={books[1]}"):
        login_redirect(anon.request(path, follow=False), "Anonymous " + path)
    login_redirect(anon.request("/MyLoans/Borrow", {"bookId": books[1]}, follow=False),
                   "Anonymous borrow POST")

    reader = register(base_url, reader_email, password, reader_name)
    reader_id = stored_user(auth_db, reader_email)["Id"]
    require(not memberships(library_db, reader_id), "Signup unexpectedly linked a member")
    logout(reader)
    reader = login(base_url, reader_email, password)
    index = reader.request("/MyLoans")
    assert_my_loans(index)
    require(titles[0] not in index.html and legacy_name not in index.html,
            "An email-matched legacy member's loans were exposed")
    catalogue = reader.request("/Books")
    require("/MyLoans" in catalogue.html and "My loans" in catalogue.html,
            "Reader navigation is missing My loans")
    details = reader.request(f"/Books/Details/{books[1]}")
    require("/MyLoans/Borrow" in details.html, "Available book has no reader borrow action")
    before = library_counts(library_db)
    confirmation = reader.request(f"/MyLoans/Borrow?bookId={books[1]}")
    require(confirmation.status == 200 and titles[1] in confirmation.html,
            "Borrow confirmation is missing the selected book")
    require(confirmation.parsed.inputs.get("__RequestVerificationToken"),
            "Borrow confirmation has no antiforgery token")
    require(library_counts(library_db) == before, "GET borrow mutated library records")
    require(reader.request("/MyLoans/Borrow", {"bookId": books[1]}).status == 400,
            "Borrow accepted a POST without antiforgery protection")
    require(library_counts(library_db) == before, "Rejected CSRF request changed records")
    require(reader.request("/MyLoans/Borrow?bookId=2147483647").status == 404,
            "Missing book confirmation did not return 404")
    token = reader.token("/MyLoans")
    require(reader.request("/MyLoans/Borrow", {
        "__RequestVerificationToken": token, "bookId": 2147483647,
    }).status == 404, "Missing book POST did not return 404")
    require(reader.request("/MyLoans/Borrow", {
        "__RequestVerificationToken": token, "bookId": "invalid",
    }).status == 400, "Invalid book identifier did not return 400")
    rejected_form(borrow(reader, books[0]), "Unavailable book")
    require(library_counts(library_db) == before,
            "Failed borrowing created an orphan member, mapping, or loan")
    print("PASS: existing reader login, discoverable borrowing, safe GET, antiforgery, and unavailable books")

    page = borrow(reader, books[1], MemberId=legacy_member, UserId="another-user",
                  BorrowedOn="2001-01-01", DueOn="2099-01-01", ReturnedOn="2001-01-01")
    assert_my_loans(page)
    require(titles[1] in page.html, "Borrowed book is absent from My loans")
    mapping = memberships(library_db, reader_id)
    require(len(mapping) == 1 and mapping[0]["MemberId"] != legacy_member,
            "Reader was linked to an email-matched or submitted member")
    own_member = mapping[0]["MemberId"]
    member = rows(library_db, "SELECT * FROM Members WHERE Id=?", (own_member,))[0]
    require(member["FullName"] == reader_name and member["Email"] == reader_email,
            "New library member did not use the signed-in account")
    saved = loans(library_db, books[1])
    require(len(saved) == 1 and saved[0]["MemberId"] == own_member,
            "Loan was not assigned to the signed-in reader")
    require(saved[0]["BorrowedOn"][:10] == today.isoformat()
            and saved[0]["DueOn"][:10] == due.isoformat()
            and saved[0]["ReturnedOn"] is None,
            "Submitted dates overrode the server's 14-day borrowing period")
    own_loan_id = saved[0]["Id"]
    staff_page = staff.request(f"/Loans/Details/{own_loan_id}")
    require(staff_page.status == 200 and reader_name in staff_page.html
            and titles[1] in staff_page.html, "Staff cannot see the reader's loan")
    assert_my_loans(borrow(reader, books[1]))
    require(len(loans(library_db, books[1])) == 1, "Repeated borrowing created a duplicate loan")
    require(len(memberships(library_db, reader_id)) == 1, "Repeated borrowing duplicated membership")
    for path in (f"/MyLoans?MemberId={legacy_member}", f"/MyLoans?userId={reader_id}&memberId={legacy_member}"):
        page = reader.request(path)
        require(page.status == 200 and titles[0] not in page.html and legacy_name not in page.html,
                "My loans trusts an injected member identifier")
    print("PASS: self-service loan, fixed dates, identity tampering ignored, separate member, and idempotent resubmit")

    other_email = f"other-{suffix}@example.test"
    other = register(base_url, other_email, password, "Other Reader " + suffix)
    other_id = stored_user(auth_db, other_email)["Id"]
    other_index = other.request(f"/MyLoans?UserId={reader_id}&MemberId={own_member}")
    require(other_index.status == 200 and titles[1] not in other_index.html
            and reader_name not in other_index.html, "Another reader can see private loans")
    rejected_form(borrow(other, books[1]), "Another reader's active book")
    require(not memberships(library_db, other_id), "Unavailable borrowing created another membership")
    for path in (f"/Loans/Details/{own_loan_id}", f"/Loans/Return/{own_loan_id}",
                 f"/Members/Details/{own_member}"):
        require(other.request(path).status == 403, "Reader gained a private staff endpoint")
    require(reader.request(f"/Loans/Return/{own_loan_id}", {
        "__RequestVerificationToken": reader.token("/MyLoans"), "Id": own_loan_id,
    }).status == 403, "Reader can confirm a physical book return")
    private_details = other.request(f"/Books/Details/{books[1]}")
    require(reader_name not in private_details.html and reader_email not in private_details.html,
            "Catalogue discloses another borrower's identity")
    successful_save(staff.submit(f"/Loans/Return/{own_loan_id}", {"Id": own_loan_id}),
                    "Loans", own_loan_id)
    returned_page = reader.request("/MyLoans")
    require(titles[1] in returned_page.html and "returned" in returned_page.html.lower(),
            "Reader cannot see returned loan history")
    assert_my_loans(borrow(reader, books[1]))
    history = loans(library_db, books[1])
    require(len(history) == 2 and history[0]["ReturnedOn"] is not None
            and history[1]["ReturnedOn"] is None, "Return and reborrow lost loan history")
    require(len(memberships(library_db, reader_id)) == 1, "Reborrow replaced reader membership")
    print("PASS: loan privacy, staff-only returns, returned history, and reborrowing")

    # Two clients of one newly registered reader borrow different books together.
    race_email = f"first-{suffix}@example.test"
    first = register(base_url, race_email, password, "First Borrow Race " + suffix)
    second = login(base_url, race_email, password)
    first_id = stored_user(auth_db, race_email)["Id"]
    clients = (first, second)
    tokens = [client.token(f"/MyLoans/Borrow?bookId={books[index + 2]}")
              for index, client in enumerate(clients)]
    member_count = rows(library_db, "SELECT COUNT(*) AS Total FROM Members")[0]["Total"]
    def first_borrow(index):
        return clients[index].request("/MyLoans/Borrow", {
            "__RequestVerificationToken": tokens[index], "bookId": books[index + 2],
        }, follow=False)
    with ThreadPoolExecutor(max_workers=2) as pool:
        results = list(pool.map(first_borrow, range(2)))
    for result in results:
        local_redirect(result, "Concurrent first borrow")
    race_mapping = memberships(library_db, first_id)
    require(len(race_mapping) == 1, "Concurrent first borrows created duplicate mappings")
    require(rows(library_db, "SELECT COUNT(*) AS Total FROM Members")[0]["Total"] == member_count + 1,
            "Concurrent first borrows left an orphan member")
    for book_id in books[2:4]:
        saved = loans(library_db, book_id)
        require(len(saved) == 1 and saved[0]["MemberId"] == race_mapping[0]["MemberId"],
                "Concurrent first borrows did not use the same reader member")

    # Two different readers compete for the same physical copy.
    clients = (reader, other)
    tokens = [client.token(f"/MyLoans/Borrow?bookId={books[4]}") for client in clients]
    def compete(index):
        return clients[index].request("/MyLoans/Borrow", {
            "__RequestVerificationToken": tokens[index], "bookId": books[4],
        }, follow=False)
    with ThreadPoolExecutor(max_workers=2) as pool:
        results = list(pool.map(compete, range(2)))
    require(sorted(result.status for result in results) == [200, 302],
            "Competing readers did not receive one success and one form error")
    rejected_form(next(result for result in results if result.status == 200), "Borrow race loser")
    require(len(loans(library_db, books[4])) == 1, "Competing readers created duplicate active loans")
    print("PASS: concurrent first borrowing creates one member; competing readers cannot double-book a copy")

    # Identity accepts addresses longer than the old Member.Email maximum of 160.
    long_email = ("r" * 60) + "@" + ("a" * 60) + "." + ("b" * 55) + ".test"
    long_email = suffix + long_email[len(suffix):]
    long_reader = register(base_url, long_email, password, "Long Email Reader " + suffix)
    assert_my_loans(borrow(long_reader, books[5]))
    long_id = stored_user(auth_db, long_email)["Id"]
    long_member = memberships(library_db, long_id)[0]["MemberId"]
    require(rows(library_db, "SELECT Email FROM Members WHERE Id=?", (long_member,))[0]["Email"] == long_email,
            "Borrowing truncated the reader's email address")

    logout(reader)
    reader = login(base_url, reader_email, password)
    require(titles[1] in reader.request("/MyLoans").html,
            "Reader loan ownership was lost after logout and login")
    require(len(memberships(library_db, reader_id)) == 1, "Login changed reader membership")
    require(loans(library_db, books[0])[0]["Id"] == legacy_loan
            and loans(library_db, books[0])[0]["MemberId"] == legacy_member,
            "Borrowing changed a legacy member's loan")
    print("PASS: long account email preserved, loans persist across login, and legacy loans remain unchanged")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base-url", default="http://localhost:5181")
    parser.add_argument("--staff-invitation-file", type=Path, required=True)
    parser.add_argument("--auth-db", type=Path, required=True)
    parser.add_argument("--library-db", type=Path, required=True)
    parser.add_argument("--disposable", action="store_true", required=True,
                        help="Confirm the server uses disposable library and account databases.")
    args = parser.parse_args()
    try:
        auth_db = args.auth_db.resolve()
        library_db = args.library_db.resolve()
        require(auth_db.is_file() and library_db.is_file(), "Start the disposable test server first")
        require(auth_db.name.lower() != "accounts.db" and library_db.name.lower() != "library.db",
                "Refusing to use the normal accounts.db or library.db file")
        require(auth_db != library_db, "Use separate account and library database files")
        run(args.base_url, args.staff_invitation_file, auth_db, library_db)
    except (AssertionError, OSError, sqlite3.Error, urllib.error.URLError, TimeoutError) as error:
        print(f"FAIL: {error}", file=sys.stderr)
        return 1
    print("All reader borrowing HTTP checks passed. Test records remain in the disposable databases.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
