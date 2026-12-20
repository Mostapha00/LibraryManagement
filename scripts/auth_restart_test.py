"""Prepare or verify account and persistent-cookie survival across a server restart.

The state file contains disposable test credentials and cookies. It must stay in
the project's ignored App_Data directory. No credentials are printed.
"""

import argparse
import http.cookiejar
import json
from pathlib import Path
import sqlite3
import sys
import urllib.error
import uuid

from auth_smoke_test import Browser, account_fields, assert_storage, logout
from smoke_test import require


APP_DATA = Path(__file__).resolve().parents[1] / "App_Data"
COOKIE_FIELDS = (
    "version", "name", "value", "port", "port_specified", "domain", "domain_specified",
    "domain_initial_dot", "path", "path_specified", "secure", "expires", "discard",
    "comment", "comment_url", "rfc2109",
)


def prepare(base_url, state_file, auth_db):
    require(not state_file.exists(), "The state file already exists. Use verify or choose a fresh test state filename.")
    browser = Browser(base_url)
    email = f"restart-{uuid.uuid4().hex}@example.test"
    password = "RestartTest9" + uuid.uuid4().hex
    page = browser.submit("/Account/Register", account_fields(email, password))
    require(page.status == 200 and "/account/register" not in page.url.lower(), "Test registration failed")
    assert_storage(auth_db, email, password, "Reader")
    logout(browser)
    page = browser.submit("/Account/Login", {"Email": email, "Password": password, "RememberMe": "true"})
    require(page.status == 200 and "/account/login" not in page.url.lower(), "Persistent test login failed")
    require(any(c.name == "LibraryDesk.Identity" and c.expires is not None for c in browser.cookies),
            "A persistent authentication cookie was not issued")
    cookies = [{**{field: getattr(cookie, field) for field in COOKIE_FIELDS}, "rest": cookie._rest}
               for cookie in browser.cookies]
    state = {"base_url": base_url.rstrip("/"), "auth_db": str(auth_db), "email": email,
             "password": password, "cookies": cookies}
    state_file.parent.mkdir(parents=True, exist_ok=True)
    with state_file.open("x", encoding="utf-8") as stream:
        json.dump(state, stream)
    print("PASS: prepared a disposable account and saved its persistent cookie in the ignored test state file.")
    print("Restart the same test server with the same databases and data-protection keys, then run verify.")


def verify(base_url, state_file, auth_db):
    require(state_file.is_file() and state_file.stat().st_size < 65_536, "Missing or invalid test state file")
    state = json.loads(state_file.read_text(encoding="utf-8"))
    require(state.get("base_url") == base_url.rstrip("/"), "Use the same server URL as prepare")
    require(Path(state.get("auth_db", "")).resolve() == auth_db, "Use the same authentication database as prepare")
    browser = Browser(base_url)
    for values in state["cookies"]:
        browser.cookies.set_cookie(http.cookiejar.Cookie(
            **{field: values[field] for field in COOKIE_FIELDS}, rest=values["rest"]))
    page = browser.request("/Books", follow=False)
    require(page.status == 200, "The saved authentication cookie did not survive the server restart")
    assert_storage(auth_db, state["email"], state["password"], "Reader")
    print("PASS: existing account and persistent authentication cookie survived the server restart.")
    logout(browser)

    fresh_browser = Browser(base_url)
    page = fresh_browser.submit("/Account/Login", {"Email": state["email"], "Password": state["password"]})
    require(page.status == 200 and "/account/login" not in page.url.lower(),
            "A fresh browser could not log in with the stored test account after restart")
    logout(fresh_browser)
    print("PASS: a fresh browser can log in and log out after restart.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("operation", choices=("prepare", "verify"))
    parser.add_argument("--base-url", default="http://localhost:5181")
    parser.add_argument("--state-file", required=True, type=Path)
    parser.add_argument("--auth-db", required=True, type=Path)
    parser.add_argument("--disposable", action="store_true", required=True)
    args = parser.parse_args()
    try:
        state_file = args.state_file.resolve()
        auth_db = args.auth_db.resolve()
        require(state_file.is_relative_to(APP_DATA.resolve()) and state_file.suffix.lower() == ".json",
                "Store the test state as a JSON file under the project's ignored App_Data directory")
        require(auth_db.is_file() and auth_db.name.lower() != "accounts.db",
                "Use an existing disposable authentication database, not App_Data/accounts.db")
        if args.operation == "prepare":
            prepare(args.base_url, state_file, auth_db)
        else:
            verify(args.base_url, state_file, auth_db)
    except (AssertionError, OSError, ValueError, KeyError, sqlite3.Error, urllib.error.URLError, TimeoutError) as error:
        print(f"FAIL: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
