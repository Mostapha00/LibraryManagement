"""Exercise the running MVC app through HTTP forms, using only Python's standard library.

Run against a disposable database. The test creates its own records and deletes them
after successful checks. Use --keep-data when checking persistence across a restart.
"""

import argparse
import datetime as dt
import http.cookiejar
import os
import re
import shutil
import subprocess
import sys
import urllib.error
import urllib.parse
import urllib.request
import uuid
from dataclasses import dataclass
from html.parser import HTMLParser
from pathlib import Path


class PageParser(HTMLParser):
    def __init__(self, html):
        super().__init__(convert_charrefs=True)
        self.inputs = {}
        self.rows = []
        self.text = []
        self.errors = False
        self._row = None
        self.selected = {}
        self.definitions = {}
        self.definition_dates = {}
        self._select = None
        self._definition_tag = None
        self._definition_parts = []
        self._term = None
        self.feed(html)

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        classes = attrs.get("class", "").split()
        if any(c in classes for c in (
            "field-validation-error", "validation-summary-errors", "notice-error"
        )):
            self.errors = True
        if tag == "input" and "name" in attrs:
            self.inputs[attrs["name"]] = attrs.get("value", "")
        if tag == "select":
            self._select = attrs.get("name")
        if tag == "option" and self._select and "selected" in attrs:
            self.selected[self._select] = attrs.get("value", "")
        if tag in ("dt", "dd"):
            self._definition_tag = tag
            self._definition_parts = []
        if tag == "time" and self._definition_tag == "dd" and self._term and attrs.get("datetime"):
            self.definition_dates[self._term] = attrs["datetime"]
        if tag == "tr":
            self._row = {"text": [], "links": []}
        if tag == "a" and self._row is not None:
            self._row["links"].append(attrs.get("href", ""))

    def handle_data(self, data):
        self.text.append(data)
        if self._definition_tag:
            self._definition_parts.append(data)
        if self._row is not None:
            self._row["text"].append(data)

    def handle_endtag(self, tag):
        if tag == "select":
            self._select = None
        if tag == self._definition_tag:
            value = " ".join("".join(self._definition_parts).split())
            if tag == "dt":
                self._term = value.lower()
            elif self._term:
                self.definitions[self._term] = value
            self._definition_tag = None
        if tag == "tr" and self._row is not None:
            self._row["text"] = " ".join(self._row["text"])
            self.rows.append(self._row)
            self._row = None


@dataclass
class Page:
    status: int
    url: str
    html: str

    @property
    def parsed(self):
        return PageParser(self.html)


class Browser:
    def __init__(self, base_url):
        self.base_url = base_url.rstrip("/")
        self.opener = urllib.request.build_opener(
            urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar())
        )

    def request(self, path, fields=None):
        url = urllib.parse.urljoin(self.base_url + "/", path.lstrip("/"))
        data = None if fields is None else urllib.parse.urlencode(fields).encode()
        request = urllib.request.Request(url, data=data)
        try:
            with self.opener.open(request, timeout=20) as response:
                return Page(response.status, response.url, response.read().decode("utf-8"))
        except urllib.error.HTTPError as error:
            return Page(error.code, error.url, error.read().decode("utf-8"))

    def submit(self, path, fields):
        form = self.request(path)
        require(form.status == 200, f"GET form {path}: HTTP {form.status}")
        token = form.parsed.inputs.get("__RequestVerificationToken")
        require(bool(token), f"Missing antiforgery token on {path}")
        return self.request(path, {"__RequestVerificationToken": token, **fields})


def require(condition, message):
    if not condition:
        raise AssertionError(message)


def successful_save(page, entity, identifier=None):
    path = urllib.parse.urlparse(page.url).path.rstrip("/").lower()
    destinations = [f"/{entity.lower()}", f"/{entity.lower()}/index"]
    if identifier is not None:
        destinations.append(f"/{entity.lower()}/details/{identifier}")
    require(page.status == 200, f"Save {entity}: HTTP {page.status}")
    require(path in destinations, f"Save {entity} did not redirect to its result page: {path}")
    require(not page.parsed.errors, f"Save {entity} returned validation errors")


def rejected_form(page, context):
    require(page.status == 200, f"{context}: expected form with errors, got HTTP {page.status}")
    require(page.parsed.errors, f"{context}: no visible validation error")


def record_id(page, entity, unique_text):
    pattern = re.compile(rf"/{re.escape(entity)}/(?:Details|Edit|Delete)/(\d+)$", re.I)
    matches = set()
    for row in page.parsed.rows:
        if unique_text not in row["text"]:
            continue
        for link in row["links"]:
            match = pattern.search(urllib.parse.urlparse(link).path)
            if match:
                matches.add(int(match.group(1)))
    require(len(matches) == 1, f"Could not identify one {entity} record containing {unique_text!r}")
    return matches.pop()


def expect_text(page, value, context):
    require(page.status == 200, f"{context}: HTTP {page.status}")
    require(value in " ".join(page.parsed.text), f"{context}: missing {value!r}")


def created_record(browser, entity, fields, unique_text):
    page = browser.submit(f"/{entity}/Create", fields)
    match = re.search(rf"/{entity}/Details/(\d+)$", urllib.parse.urlparse(page.url).path, re.I)
    identifier = int(match.group(1)) if match else record_id(page, entity, unique_text)
    successful_save(page, entity, identifier)
    return identifier


def catalogue_contains(browser, title, expected, **filters):
    page = browser.request("/Books?" + urllib.parse.urlencode(filters))
    require(page.status == 200, f"Catalogue filter failed: {filters}")
    found = any(title in row["text"] for row in page.parsed.rows)
    require(found == expected, f"Catalogue filters {filters}: unexpected visibility of {title!r}")


def require_definition(page, term, expected, context):
    require(page.status == 200, f"{context}: HTTP {page.status}")
    actual = page.parsed.definitions.get(term.lower())
    require(actual == expected, f"{context}: expected {expected!r}, got {actual!r}")


PROJECT = Path(__file__).resolve().parent.parent / "LibraryManagement.csproj"


def dotnet_executable():
    """The dotnet that runs the app: DOTNET_EXE, the workspace SDK, or dotnet on PATH."""
    configured = os.environ.get("DOTNET_EXE")
    if configured:
        return configured
    workspace = PROJECT.parent.parent / "tmp" / "dotnet-sdk" / "runtime" / "dotnet.exe"
    if workspace.is_file():
        return str(workspace)
    found = shutil.which("dotnet")
    require(found is not None, "Set DOTNET_EXE to the dotnet that runs the test server")
    return found


def change_role(auth_db, command, email):
    """Run the app's make-staff or make-reader command on the disposable account database.

    It uses the build the test server runs, so start the server first. Returns the exit code and output.
    """
    auth_db = Path(auth_db).resolve()
    require(auth_db.name.lower() != "accounts.db", "Refusing to change roles in App_Data/accounts.db")
    dotnet = dotnet_executable()
    result = subprocess.run(
        [dotnet, "run", "--configuration", os.environ.get("LIBRA_BUILD", "Debug"), "--no-build", "--no-launch-profile", "--project", str(PROJECT), "--",
         command, email, f"--ConnectionStrings:AuthenticationConnection=Data Source={auth_db}"],
        capture_output=True, text=True, timeout=180,
        env={**os.environ, "DOTNET_ROOT": str(Path(dotnet).parent)})
    return result.returncode, (result.stdout + result.stderr).strip()


def make_staff(auth_db, email):
    code, output = change_role(auth_db, "make-staff", email)
    require(code == 0, "make-staff failed: " + output[-300:])


def sign_in_staff(browser, email=None, auth_db=None):
    """Use an existing staff test account, or sign up a new one and make it staff."""
    if auth_db:
        email = f"staff-{uuid.uuid4().hex}@example.test"
        password = "SmokeTest9" + uuid.uuid4().hex
        page = Browser(browser.base_url).submit("/Account/Register", {
            "FullName": "Smoke Test Staff", "Email": email,
            "Password": password, "ConfirmPassword": password,
        })
        require(page.status == 200 and not page.parsed.errors, "Test account registration failed")
        make_staff(auth_db, email)
    else:
        password = os.environ.get("LIBRARY_TEST_PASSWORD", "")
        require(bool(email and password), "Provide --email and LIBRARY_TEST_PASSWORD, or --auth-db.")
    page = browser.submit("/Account/Login", {"Email": email, "Password": password})
    require(page.status == 200 and not page.parsed.errors, "Staff authentication failed")
    members = browser.request("/Members")
    require(members.status == 200 and "/account/" not in members.url.lower(),
            "The test account does not have staff access")


def run(base_url, keep_data, email=None, auth_db=None):
    browser = Browser(base_url)
    sign_in_staff(browser, email, auth_db)
    suffix = uuid.uuid4().hex[:8]
    prefix = "Smoke " + suffix
    today = dt.date.today()
    yesterday = today - dt.timedelta(days=1)
    due_date = today + dt.timedelta(days=14)
    missing_id = 2147483647
    ids = {}

    for path in ("/", "/Books", "/Categories", "/Members", "/Loans"):
        require(browser.request(path).status == 200, f"GET {path} failed")
    for entity in ("Books", "Categories", "Members", "Loans"):
        for action in ("Details", "Edit", "Delete"):
            require(browser.request(f"/{entity}/{action}/{missing_id}").status == 404,
                    f"Missing {entity} {action}: expected HTTP 404")
        require(browser.request(f"/{entity}/Create", {}).status == 400,
                f"{entity} accepted a POST without antiforgery protection")
    require(browser.request(f"/Loans/Return/{missing_id}").status == 404, "Missing loan return should be 404")
    print("PASS: overview, lists, missing records, and antiforgery protection")

    category = {"Name": prefix + " category", "Description": "Temporary test category."}
    rejected_form(browser.submit("/Categories/Create", {"Name": "", "Description": ""}), "Empty category name")
    ids["Categories"] = created_record(browser, "Categories", category, category["Name"])
    rejected_form(browser.submit("/Categories/Create", {**category, "Name": " " + category["Name"].lower() + " "}),
                  "Duplicate category name with different case and spaces")

    member = {"FullName": prefix + " member", "Email": f"member-{suffix}@example.test"}
    rejected_form(browser.submit("/Members/Create", {**member, "Email": "not-an-email"}), "Invalid member email")
    ids["Members"] = created_record(browser, "Members", member, member["FullName"])

    book = {"Title": prefix + " book", "Author": prefix + " author", "Description": "A catalogue description for the test book.",
            "Isbn": "9780000000000", "PublishedYear": 2020, "Language": "English", "Tags": "testing, catalogue",
            "CategoryId": ids["Categories"]}
    rejected_form(browser.submit("/Books/Create", {**book, "CategoryId": missing_id}), "Unknown category")
    rejected_form(browser.submit("/Books/Create", {**book, "Description": ""}), "Missing book description")
    ids["Books"] = created_record(browser, "Books", book, book["Title"])
    require_definition(browser.request(f"/Books/Details/{ids['Books']}"), "Availability", "Available", "New book availability")
    expect_text(browser.request(f"/Categories/Details/{ids['Categories']}"), book["Title"], "Category book list")

    catalogue_contains(browser, book["Title"], True, q=book["Title"].upper())
    catalogue_contains(browser, book["Title"], True, q=book["Author"].lower())
    catalogue_contains(browser, book["Title"], False, q="no-such-book-" + suffix)
    catalogue_contains(browser, book["Title"], True, categoryId=ids["Categories"])
    catalogue_contains(browser, book["Title"], False, categoryId=missing_id)
    catalogue_contains(browser, book["Title"], True, q=prefix, availableOnly="true")
    print("PASS: create catalogue records, validate fields, and search/filter books")

    for entity, fields, name_field in (("Categories", category, "Name"), ("Members", member, "FullName"), ("Books", book, "Title")):
        fields[name_field] += " edited"
        page = browser.submit(f"/{entity}/Edit/{ids[entity]}", {"Id": ids[entity], **fields})
        successful_save(page, entity, ids[entity])
        form = browser.request(f"/{entity}/Edit/{ids[entity]}")
        require(form.parsed.inputs.get(name_field) == fields[name_field], f"{entity} edit did not persist")
        for action in ("Edit", "Delete"):
            page = browser.submit(f"/{entity}/{action}/{ids[entity]}", {**fields, "Id": missing_id})
            require(page.status in (400, 404), f"{entity} accepted mismatched IDs on {action}")
            require(browser.request(f"/{entity}/Details/{ids[entity]}").status == 200, f"{entity} disappeared after a rejected request")
    print("PASS: book/category/member edits and route/form ID protection")

    preselected = browser.request(f"/Loans/Create?bookId={ids['Books']}")
    require(preselected.parsed.selected.get("BookId") == str(ids["Books"]), "Borrow link did not preselect its book")
    loan = {"BookId": ids["Books"], "MemberId": ids["Members"],
            "BorrowedOn": today.isoformat(), "DueOn": due_date.isoformat()}
    rejected_form(browser.submit("/Loans/Create", {**loan, "BookId": missing_id}), "Unknown book")
    rejected_form(browser.submit("/Loans/Create", {**loan, "MemberId": missing_id}), "Unknown member")
    for field in ("BorrowedOn", "DueOn"):
        rejected_form(browser.submit("/Loans/Create", {**loan, field: ""}), f"Empty {field}")
        rejected_form(browser.submit("/Loans/Create", {key: value for key, value in loan.items() if key != field}), f"Missing {field}")
    rejected_form(browser.submit("/Loans/Create", {**loan, "BorrowedOn": (today + dt.timedelta(days=1)).isoformat()}),
                  "Future borrowing date")
    rejected_form(browser.submit("/Loans/Create", {**loan, "DueOn": yesterday.isoformat()}), "Due date before borrowing date")

    # ReturnedOn is deliberately forged: creation must ignore this unbound field.
    ids["Loans"] = created_record(browser, "Loans", {**loan, "ReturnedOn": yesterday.isoformat()}, book["Title"])
    loan_details = browser.request(f"/Loans/Details/{ids['Loans']}")
    require_definition(loan_details, "Returned on", "Not yet returned", "Forged return date on creation")
    expect_text(loan_details, member["FullName"], "Loan member")
    expect_text(loan_details, book["Title"], "Loan book")
    rejected_form(browser.submit("/Loans/Create", loan), "Second active loan for the same copy")
    catalogue_contains(browser, book["Title"], False, q=prefix, availableOnly="true")
    require_definition(browser.request(f"/Books/Details/{ids['Books']}"), "Availability", "On loan", "Borrowed book availability")
    expect_text(browser.request(f"/Members/Details/{ids['Members']}"), book["Title"], "Member borrowing history")
    print("PASS: borrowing, date validation, duplicate active-loan protection, and availability")

    loan["BorrowedOn"] = (today - dt.timedelta(days=2)).isoformat()
    loan["DueOn"] = yesterday.isoformat()
    edit_fields = {"Id": ids["Loans"], **loan, "BookId": missing_id, "MemberId": missing_id,
                   "ReturnedOn": yesterday.isoformat()}
    successful_save(browser.submit(f"/Loans/Edit/{ids['Loans']}", edit_fields), "Loans", ids["Loans"])
    edit_form = browser.request(f"/Loans/Edit/{ids['Loans']}")
    require(edit_form.parsed.inputs.get("BorrowedOn", "").startswith(loan["BorrowedOn"]), "Borrowing date edit did not persist")
    require(edit_form.parsed.inputs.get("DueOn", "").startswith(loan["DueOn"]), "Due date edit did not persist")
    loan_details = browser.request(f"/Loans/Details/{ids['Loans']}")
    require_definition(loan_details, "Book", book["Title"], "Edit changed the loan's book")
    require_definition(loan_details, "Member", member["FullName"], "Edit changed the loan's member")
    require_definition(loan_details, "Returned on", "Not yet returned", "Edit accepted a forged return date")
    require_definition(loan_details, "Status", "Overdue", "Past due active loan status")
    for field in ("BorrowedOn", "DueOn"):
        rejected_form(browser.submit(f"/Loans/Edit/{ids['Loans']}", {
            key: value for key, value in {"Id": ids["Loans"], **loan}.items() if key != field
        }), f"Missing {field} on edit")
    for action in ("Edit", "Delete", "Return"):
        page = browser.submit(f"/Loans/{action}/{ids['Loans']}", {**loan, "Id": missing_id})
        require(page.status in (400, 404), f"Loan {action} accepted mismatched IDs")
    require(browser.request(f"/Loans/Return/{ids['Loans']}", {"Id": ids["Loans"]}).status == 400,
            "Return accepted a POST without an antiforgery token")
    print("PASS: loan date edits, overdue state, scalar allowlists, and protected returns")

    for entity in ("Categories", "Members", "Books", "Loans"):
        rejected_form(browser.submit(f"/{entity}/Delete/{ids[entity]}", {"Id": ids[entity]}), f"Protected {entity} deletion")
        require(browser.request(f"/{entity}/Details/{ids[entity]}").status == 200, f"Protected {entity} record was deleted")
    print("PASS: related records and active loans cannot be deleted")

    return_path = f"/Loans/Return/{ids['Loans']}"
    returned = browser.submit(return_path, {"Id": ids["Loans"], "ReturnedOn": "2000-01-01"})
    successful_save(returned, "Loans", ids["Loans"])
    first_return_date = returned.parsed.definitions.get("returned on")
    require(returned.parsed.definition_dates.get("returned on") == today.isoformat(),
            "Return date did not come from the server's current date")
    require_definition(returned, "Status", "Returned", "Returned loan status")
    repeated = browser.submit(return_path, {"Id": ids["Loans"], "ReturnedOn": "2001-01-01"})
    successful_save(repeated, "Loans", ids["Loans"])
    require_definition(repeated, "Returned on", first_return_date, "Repeated return changed its original date")
    catalogue_contains(browser, book["Title"], True, q=prefix, availableOnly="true")
    require_definition(browser.request(f"/Books/Details/{ids['Books']}"), "Availability", "Available", "Returned book availability")
    rejected_form(browser.submit(f"/Loans/Edit/{ids['Loans']}", {"Id": ids["Loans"], **loan}), "Returned loan edit")
    for entity in ("Members", "Books"):
        rejected_form(browser.submit(f"/{entity}/Delete/{ids[entity]}", {"Id": ids[entity]}), f"Delete {entity} with returned history")
    print("PASS: return, repeat return, availability restored, and history preserved")

    second_loan = {"BookId": ids["Books"], "MemberId": ids["Members"],
                   "BorrowedOn": today.isoformat(), "DueOn": due_date.isoformat()}
    second_loan_id = created_record(browser, "Loans", second_loan, book["Title"])
    require(second_loan_id != ids["Loans"], "Borrowing again did not create a new history record")
    successful_save(browser.submit(f"/Loans/Return/{second_loan_id}", {"Id": second_loan_id}), "Loans", second_loan_id)
    print("PASS: the same book can be borrowed again after its return")

    if keep_data:
        print("Kept records for a restart check:")
        for entity, identifier in ids.items():
            print(f"  {entity}: {base_url.rstrip('/')}/{entity}/Details/{identifier}")
        print(f"  Second loan: {base_url.rstrip('/')}/Loans/Details/{second_loan_id}")
        return

    for loan_id in (ids["Loans"], second_loan_id):
        successful_save(browser.submit(f"/Loans/Delete/{loan_id}", {"Id": loan_id}), "Loans")
        require(browser.request(f"/Loans/Details/{loan_id}").status == 404, "Loan history was not deleted")
    for entity in ("Books", "Members", "Categories"):
        successful_save(browser.submit(f"/{entity}/Delete/{ids[entity]}", {"Id": ids[entity]}), entity)
        require(browser.request(f"/{entity}/Details/{ids[entity]}").status == 404, f"{entity} was not deleted")
    print("PASS: remove returned history and clean up every test record")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base-url", default="http://localhost:5181")
    credentials = parser.add_mutually_exclusive_group(required=True)
    credentials.add_argument("--email", help="Existing staff test account. Read its password from LIBRARY_TEST_PASSWORD.")
    credentials.add_argument("--auth-db", type=Path,
                             help="Sign up a temporary account in this disposable authentication database and make it staff.")
    parser.add_argument("--disposable", action="store_true", required=True,
                        help="Confirm the server uses disposable library and authentication databases.")
    parser.add_argument("--keep-data", action="store_true",
                        help="Keep created records so you can verify them after restarting the app.")
    args = parser.parse_args()
    try:
        run(args.base_url, args.keep_data, args.email, args.auth_db)
    except (AssertionError, OSError, urllib.error.URLError, TimeoutError) as error:
        print(f"FAIL: {error}", file=sys.stderr)
        print("Use a disposable database. A failed run may leave its Smoke records for inspection.", file=sys.stderr)
        return 1
    print("All HTTP smoke checks passed. Temporary staff accounts remain only in the disposable authentication database.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
