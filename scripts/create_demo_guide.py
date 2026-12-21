"""Generate the three-page classroom demo guide and its editable text copy.

Requires reportlab, pypdf, and Poppler. Run with the prepared Python runtime
or a Python environment that has these tools installed.
"""

from pathlib import Path
from html import escape
import re
import shutil
import subprocess
import sys

from reportlab.lib import colors
from reportlab.lib.enums import TA_LEFT
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.platypus import (
    SimpleDocTemplate, Paragraph, Spacer, Table, TableStyle,
    PageBreak, Preformatted, KeepTogether,
)
from pypdf import PdfReader

PROJECT = Path(__file__).resolve().parents[1]
WORKSPACE = PROJECT.parent
OUTPUT = WORKSPACE / "output" / "pdf"
PREVIEWS = WORKSPACE / "tmp" / "pdfs" / "demo-guide"
OUTPUT.mkdir(parents=True, exist_ok=True)
PREVIEWS.mkdir(parents=True, exist_ok=True)
PDF = OUTPUT / "LibraryDesk-demo-guide.pdf"
TEXT = PROJECT / "docs" / "demo-guide.txt"

INK = colors.HexColor("#183F3B")
TEAL = colors.HexColor("#17665D")
MUTED = colors.HexColor("#526863")
PALE = colors.HexColor("#E9F2ED")
BORDER = colors.HexColor("#CCD9D2")
PAPER = colors.HexColor("#FAF8F3")

STYLES = {
    "title": ParagraphStyle("title", fontName="Helvetica-Bold", fontSize=24,
                            leading=28, textColor=INK, spaceAfter=7),
    "sub": ParagraphStyle("sub", fontName="Helvetica", fontSize=10.4,
                          leading=14, textColor=MUTED, spaceAfter=13),
    "h": ParagraphStyle("h", fontName="Helvetica-Bold", fontSize=13,
                        leading=16, textColor=TEAL, spaceBefore=9, spaceAfter=6),
    "body": ParagraphStyle("body", fontName="Helvetica", fontSize=10.5,
                           leading=14.2, textColor=INK, spaceAfter=5),
    "small": ParagraphStyle("small", fontName="Helvetica", fontSize=9.2,
                            leading=12.3, textColor=MUTED, spaceAfter=5),
    "quote": ParagraphStyle("quote", fontName="Helvetica-Oblique", fontSize=10.5,
                            leading=14.2, textColor=INK, leftIndent=10,
                            borderColor=BORDER, borderWidth=0.6, borderPadding=7,
                            backColor=PALE, spaceBefore=3, spaceAfter=9),
    "code": ParagraphStyle("code", fontName="Courier", fontSize=8.1,
                           leading=11.5, textColor=INK, backColor=PALE,
                           borderPadding=8, spaceBefore=4, spaceAfter=10),
    "cell": ParagraphStyle("cell", fontName="Helvetica", fontSize=9.8,
                           leading=12.8, textColor=INK),
}

COMMAND = r'''cd "C:\Users\mosta\OneDrive\Desktop\NET\LibraryManagement"
$env:DOTNET_ROOT = (Resolve-Path "..\tmp\dotnet-sdk\runtime").Path
$env:ASPNETCORE_ENVIRONMENT = "Development"
& "$env:DOTNET_ROOT\dotnet.exe" `
  ".\bin\Release\net8.0\LibraryManagement.dll" `
  --urls http://localhost:5180 --Database:Provider=Sqlite'''

story = []
plain = []


def p(value, kind="body"):
    story.append(Paragraph(value, STYLES[kind]))
    plain.append(re.sub(r"<[^>]+>", "", re.sub(r"<br\s*/?>", "\n", value)))


def heading(value):
    p(value, "h")


def table(rows, widths):
    cells = [[Paragraph(escape(cell), STYLES["cell"]) for cell in row] for row in rows]
    block = Table(cells, colWidths=widths, hAlign="LEFT")
    block.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, 0), PALE),
        ("VALIGN", (0, 0), (-1, -1), "TOP"),
        ("LEFTPADDING", (0, 0), (-1, -1), 8),
        ("RIGHTPADDING", (0, 0), (-1, -1), 8),
        ("TOPPADDING", (0, 0), (-1, -1), 5),
        ("BOTTOMPADDING", (0, 0), (-1, -1), 5),
        ("LINEBELOW", (0, 0), (-1, -1), 0.4, BORDER),
    ]))
    story.append(block)
    story.append(Spacer(1, 5))
    plain.extend(" | ".join(row) for row in rows)


def page(title, subtitle):
    if story:
        story.append(PageBreak())
        plain.append("\n" + "=" * 64 + "\n")
    p(title, "title")
    p(subtitle, "sub")


page("Your library demo", "A simple guide for four presenters  |  About 10 minutes, then questions")
p("Use one laptop and one example from start to finish. Keep your existing module assignments. "
  "Person 2 starts because the category is needed before the book.")
table([
    ["Speaking order", "What to show", "Time"],
    ["Person 2 - Categories", "Introduction and a new category", "0-2 min"],
    ["Person 1 - Books", "Add a book, search, show details", "2-4 min"],
    ["Person 3 - Members", "Register a borrower", "4-5.5 min"],
    ["Person 4 - Loans", "Borrow, check availability, return", "5.5-9 min"],
    ["All four", "Class diagram and closing", "9-10 min"],
], [151, 278, 82])

heading("Before your professor arrives")
p("Rehearse once. Open the app, your code editor, and the class diagram on page 2 of "
  "<b>LibraryDesk-project-diagrams.pdf</b>. Keep the terminal open during the presentation.")
p("On this prepared laptop, paste this block into <b>PowerShell</b> to start the existing build:")
story.append(Preformatted(COMMAND, STYLES["code"]))
plain.append(COMMAND)
p("Open <b>http://localhost:5180</b>. Press <b>Ctrl+C</b> only when you finish. "
  "This command uses the local SDK and the compiled Release build. Rebuild after source changes.", "small")
p("Before rehearsing, sign up an account for staff, then run <b>.\\make-staff.ps1</b> with its email in the "
  "LibraryManagement folder. Log in as staff for the management demo. Every other sign-up is a reader.", "small")

heading("Use these fictional demo records")
table([
    ["Field", "Value"],
    ["Category", "Demo Reading"],
    ["Book title / author", "Demo Book / Demo Author"],
    ["Book description", "A fictional book for our classroom demonstration."],
    ["Book language", "English. Leave ISBN and publication year blank."],
    ["Member name / email", "Demo Reader / demo.reader@example.com"],
    ["Loan dates", "Borrow today. Keep the default due date, 14 days later."],
], [151, 360])
p("If these records already exist from rehearsal, use a fresh suffix for the category, book, "
  "and member, such as Demo Reading 2. Use that same set throughout the demo. "
  "Choose records by name, not by fixed IDs.", "small")

page("What each person says and does", "Follow this order. Speak while you show the matching feature.")

heading("1. Person 2 - Introduce the project and categories")
p('"Our project is Library Desk, a small library management application. A librarian can organize '
  'books, register members, record borrowing, and confirm returns. We used C#, ASP.NET Core MVC, '
  'Entity Framework Core, and SQLite. Today we will demonstrate the first version."', "quote")
p("Open <b>Categories</b>, then <b>Add category</b>. Enter <b>Demo Reading</b> and save with "
  "<b>Add category</b>. The new category should appear in the list.")
p("If time permits, try creating that name again. Show the duplicate-name error, then select <b>Cancel</b>.")
p('Say: "A category groups books. Each book belongs to one category, and a category can contain many books. '
  'Next, our books presenter will add a copy to this category."')

heading("2. Person 1 - Add and find a book")
p("Open <b>Books</b>, then <b>Add book</b>. Enter the book values from page 1 and choose the new category. "
  "Select <b>Add to the catalogue</b>.")
p("Show the title, author, description, category, and <b>Available</b> status. Return to <b>Books</b>, "
  "search for the demo title, then select <b>Search books</b>. Open the matching book.")
p('Say: "One book record represents one physical copy. We can find a book by title or author and check '
  'whether it is available. The Book model defines its fields and validation rules."', "quote")
p('Handoff: "Before lending this copy, we need a member."', "small")

heading("3. Person 3 - Register a member")
p("Open <b>Members</b>, then <b>Issue a card</b>. Enter <b>Demo Reader</b> and "
  "<b>demo.reader@example.com</b>. Select <b>Issue card</b>.")
p("In the Members list, select <b>Open card</b> for the new member. Show the empty borrowing history. "
  "Point out the required name and email fields.")
p('Say: "A member is a borrower record. The application checks the name and email. Each member can have '
  'several loans over time. This history is empty because our new member has not borrowed yet."', "quote")

heading("4. Person 4 - Borrow and return the copy")
p("Open the demo book. Select <b>Lend this book</b>, choose the demo member, keep today's borrowing date "
  "and the default due date, then select <b>Stamp and lend</b>.")
p("Open <b>Books</b>, search for the demo title, and enable <b>On the shelf only</b>. "
  "The borrowed copy should disappear. Clear that checkbox to find the book again.")
p("Open its details. Select <b>Check it back in</b>, then <b>Stamp it returned</b>. Select <b>See the book</b> "
  "to show <b>Available</b> again. Go to <b>Members</b> and select <b>Open card</b> for the demo member. "
  "Show the returned loan in <b>Borrowing history</b>.")
p('Say: "A loan connects one book copy to one member. A copy can have only one active loan. Returning it '
  'records today\'s date, makes the copy available, and keeps the loan history."', "quote")

page("Explain the code and answer questions", "Keep the explanation short. Use the real files when your professor asks for details.")

heading("Show the class diagram together")
p("Open page 2 of <b>LibraryDesk-project-diagrams.pdf</b>. Each presenter explains one relationship "
  "or rule in one sentence:")
p("<b>Person 2:</b> A Category contains many Books. Every Book has one Category.<br/>"
  "<b>Person 1:</b> A Book is one physical copy and can have many past Loans.<br/>"
  "<b>Person 3:</b> A Member can have many Loans.<br/>"
  "<b>Person 4:</b> Every Loan links one Book to one Member. Only one loan per copy can be active.")

heading("Explain one form from browser to database")
p('"The browser submits a form. The controller receives the values and checks them. Entity Framework '
  'Core saves valid data in SQLite. The controller then displays the result through a Razor view."', "quote")
table([
    ["Point to this file", "Explain it in one sentence"],
    ["Models/Book.cs", "The model defines the book fields and rules such as Required."],
    ["Views/Books/Create.cshtml", "The view displays the form. _Form.cshtml contains its fields."],
    ["Controllers/BooksController.cs", "Create handles the submitted form. SaveChangesAsync saves it."],
    ["Data/ApplicationDbContext.cs", "The context connects the models to database tables and relationships."],
    ["Program.cs", "Startup configures MVC, the database connection, and URL routing."],
], [203, 308])

heading("Short answers to likely questions")
p("<b>What is MVC?</b> Model describes data and validation. View displays a page. Controller handles requests.")
p("<b>Where is the data stored?</b> In <b>App_Data/library.db</b>. Stopping the app does not delete the records.")
p("<b>How do you prevent double borrowing?</b> The form lists available copies. The controller checks "
  "availability, and a database constraint permits only one active loan per copy.")
p("<b>How do you identify active and overdue loans?</b> An active loan has no ReturnedOn date. "
  "It is overdue when its due date is before today. Book availability is calculated from active loans.")
p("<b>Why can it run without a global SDK installation?</b> A local .NET SDK is prepared in the workspace. "
  "The SDK builds the code, and its runtime runs the compiled application.")
p("<b>How is the schema created?</b> Library SQLite uses EnsureCreated. Identity uses migrations in "
  "accounts.db. Library SQL Server uses its own migrations.")
p("<b>Who can log in? Is AI included?</b> Readers browse the catalogue. Staff accounts, given staff access with the make-staff command, manage the library. "
  "Accounts are separate from Member borrower records. The AI chatbot is planned, not implemented.")

heading("Finish with this")
p('"We demonstrated the complete borrowing cycle: create a category, add a book, register a member, lend '
  'the copy, and return it. Our next planned feature is a chatbot that recommends books from the catalogue '
  'and explains their information. That AI feature is not part of this version."', "quote")


def decorate(canvas, doc):
    w, h = A4
    canvas.saveState()
    canvas.setFillColor(PAPER)
    canvas.rect(0, 0, w, h, fill=1, stroke=0)
    canvas.setFillColor(TEAL)
    canvas.setFont("Helvetica-Bold", 9)
    canvas.drawString(42, h-30, "LIBRARY DESK  /  CLASSROOM DEMO")
    canvas.setStrokeColor(BORDER)
    canvas.line(42, 38, w-42, 38)
    canvas.setFont("Helvetica", 8.5)
    canvas.setFillColor(MUTED)
    canvas.drawString(42, 24, "Phase 1: books, categories, members, and loans")
    canvas.drawRightString(w-42, 24, f"{doc.page} / 3")
    canvas.restoreState()


def main():
    document = SimpleDocTemplate(str(PDF), pagesize=A4, rightMargin=42, leftMargin=42,
                                 topMargin=50, bottomMargin=52,
                                 title="Library Desk - Four-person demo guide",
                                 author="Library Desk project team")
    document.build(story, onFirstPage=decorate, onLaterPages=decorate)
    TEXT.write_text("\n\n".join(plain)+"\n", encoding="utf-8")
    reader = PdfReader(PDF)
    assert len(reader.pages) == 3, f"Expected 3 pages, got {len(reader.pages)}"
    for number, expected in enumerate(["Your library demo", "What each person says", "Explain the code"]):
        assert expected in reader.pages[number].extract_text(), f"Wrong page break at page {number+1}"
    renderer = shutil.which("pdftoppm")
    if not renderer:
        renderer = str(Path(sys.executable).parent.parent / "native" / "poppler" / "Library" / "bin" / "pdftoppm.exe")
    subprocess.run([renderer, "-r", "120", "-png", str(PDF), str(PREVIEWS / "page")],
                   check=True, capture_output=True)
    print(f"Created {PDF}")
    print(f"Created {TEXT}")
    print("Verified 3 pages and rendered all pages for visual review.")


if __name__ == "__main__":
    main()
