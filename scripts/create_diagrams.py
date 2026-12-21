"""Build the project explanation, vector diagrams, PDF, and presentation images.

Install reportlab, pypdf, and Poppler, then run: py scripts/create_diagrams.py
"""

from pathlib import Path
from math import atan2, cos, sin
from textwrap import dedent
from zipfile import ZipFile, ZIP_DEFLATED
import sys
import os
import shutil
import subprocess

PROJECT = Path(__file__).resolve().parents[1]
WORKSPACE = PROJECT.parent
LOCAL_TOOLS = WORKSPACE / "tmp" / "diagram-tools"
if LOCAL_TOOLS.exists():
    sys.path.insert(0, str(LOCAL_TOOLS))

from reportlab.graphics.shapes import Drawing, Rect, String, Line, Polygon
from reportlab.graphics import renderPDF, renderSVG
from reportlab.lib.colors import HexColor
from reportlab.pdfbase.pdfmetrics import stringWidth
from reportlab.pdfgen.canvas import Canvas
from pypdf import PdfReader

ASSETS = PROJECT / "docs" / "diagrams"
PDF_DIR = WORKSPACE / "output" / "pdf"
BUNDLE_DIR = WORKSPACE / "output" / "diagrams"
for directory in (ASSETS, PDF_DIR, BUNDLE_DIR):
    directory.mkdir(parents=True, exist_ok=True)

W, H = 1120, 790
INK = "#183F3B"
MUTED = "#526863"
TEAL = "#17665D"
PALE = "#E9F2ED"
PAPER = "#FAF8F3"
WHITE = "#FFFFFF"
BORDER = "#B9CDC4"
GOLD = "#8F6325"
GOLD_PALE = "#FBF0DA"

INTRO = (
    "Library Desk is a simple web application for managing a small library. "
    "It helps a librarian organize books into categories, register members, "
    "record borrowing, and confirm book returns. The application also shows "
    "book availability, loan history, and overdue loans. Reader accounts browse the catalogue, "
    "while staff accounts manage the library. It uses ASP.NET Core MVC "
    "and Entity Framework Core, with SQLite for the current local version. "
    "Four students can share the Books, Categories, Members, and Loans modules. "
    "A future phase will add an AI chatbot to recommend books and explain "
    "information from the library catalogue."
)


def box(d, x, y, w, h, fill=WHITE, stroke=BORDER, radius=10, dashed=False):
    d.add(Rect(x, H-y-h, w, h, rx=radius, ry=radius,
               fillColor=HexColor(fill), strokeColor=HexColor(stroke),
               strokeWidth=1.2, strokeDashArray=[5, 4] if dashed else None))


def text(d, x, y, value, size=15, color=INK, bold=False, anchor="start"):
    d.add(String(x, H-y, value, fontName="Helvetica-Bold" if bold else "Helvetica",
                 fontSize=size, fillColor=HexColor(color), textAnchor=anchor))


def paragraph(d, x, y, value, width, size=15, leading=22, color=INK, bold=False):
    font = "Helvetica-Bold" if bold else "Helvetica"
    words = value.split()
    lines, current = [], ""
    for word in words:
        candidate = f"{current} {word}".strip()
        if current and stringWidth(candidate, font, size) > width:
            lines.append(current)
            current = word
        else:
            current = candidate
    if current:
        lines.append(current)
    for i, line in enumerate(lines):
        text(d, x, y+i*leading, line, size, color, bold)
    return y + len(lines)*leading


def line(d, points, arrow=False, color=TEAL, dashed=False):
    for a, b in zip(points, points[1:]):
        d.add(Line(a[0], H-a[1], b[0], H-b[1], strokeColor=HexColor(color),
                   strokeWidth=1.7, strokeDashArray=[5, 4] if dashed else None))
    if arrow:
        a, b = points[-2:]
        theta = atan2(b[1]-a[1], b[0]-a[0])
        pts = [b[0], H-b[1]]
        for offset in (-0.45, 0.45):
            pts.extend([b[0]-9*cos(theta+offset), H-(b[1]-9*sin(theta+offset))])
        d.add(Polygon(pts, fillColor=HexColor(color), strokeColor=HexColor(color)))


def card(d, x, y, w, h, title, body, fill=WHITE, title_size=17):
    box(d, x, y, w, h, fill=fill)
    text(d, x+16, y+27, title, title_size, bold=True)
    for i, label in enumerate(body):
        text(d, x+16, y+51+i*20, label, 14, MUTED)


def page(number, title, subtitle):
    d = Drawing(W, H)
    box(d, 0, 0, W, H, fill=PAPER, stroke=PAPER, radius=0)
    text(d, 48, 40, "LIBRARY DESK  /  PHASE 1", 12, TEAL, True)
    text(d, 1072, 40, "PROJECT EXPLANATION", 11, MUTED, anchor="end")
    text(d, 48, 88, title, 33, bold=True)
    text(d, 48, 118, subtitle, 15, MUTED)
    line(d, [(48, 749), (1072, 749)], color=BORDER)
    text(d, 48, 772, "Simple library management  |  Current implementation", 11, MUTED)
    text(d, 1072, 772, f"{number} / 3", 11, MUTED, anchor="end")
    return d


def overview():
    d = page(1, "Simple library management", "Project introduction and feature overview")
    paragraph(d, 48, 153,
              "Library Desk helps a librarian organize books, register members, record borrowing, "
              "and confirm returns. Readers sign in to browse books. Staff manage availability, loan history, and overdue loans. "
              "This is a small ASP.NET Core MVC project for a team of four students.", 1024, 16, 24)
    text(d, 48, 239, "Who uses the application?", 19, bold=True)
    box(d, 247, 270, 613, 267, fill=PALE)
    text(d, 267, 299, "Library Desk", 20, bold=True)
    text(d, 840, 298, "Current features", 12, MUTED, anchor="end")
    card(d, 266, 318, 180, 95, "Books", ["Catalogue and details", "Search and availability"])
    card(d, 463, 318, 180, 95, "Categories", ["Organize books", "Manage category details"])
    card(d, 660, 318, 180, 95, "Members", ["Register borrowers", "View loan history"])
    card(d, 266, 430, 279, 88, "Loans", ["Record borrowing and returns", "Manage dates and history"])
    card(d, 562, 430, 278, 88, "Overview", ["Counts and recent loans", "Notice of overdue loans"])
    card(d, 48, 350, 154, 109, "Librarian", ["Signed-in staff", "Uses the browser"], title_size=18)
    line(d, [(202, 404), (247, 404)], arrow=True)
    card(d, 916, 347, 156, 116, "Database", ["SQLite", "Stores library data"], fill=PALE)
    line(d, [(860, 400), (916, 400)], arrow=True)
    text(d, 889, 384, "save", 11, MUTED, anchor="middle")
    line(d, [(916, 428), (860, 428)], arrow=True)
    text(d, 889, 449, "read", 11, MUTED, anchor="middle")
    text(d, 48, 563, "Readers browse books and categories. Accounts and Member borrower records are separate.", 14, MUTED)
    text(d, 48, 604, "Four-person team", 18, bold=True)
    for x, name, job in [(48, "Person 1", "Books"), (308, "Person 2", "Categories"),
                         (568, "Person 3", "Members"), (828, "Person 4", "Loans")]:
        text(d, x, 630, f"{name}  /  {job}", 15, TEAL, True)
    box(d, 48, 659, 1024, 67, fill=GOLD_PALE, stroke=GOLD, dashed=True)
    text(d, 65, 685, "Phase 2: AI chatbot, planned", 16, GOLD, True)
    text(d, 65, 708, "Recommend catalogue books from reading preferences and explain stored book information.", 14, INK)
    return d


def class_box(d, x, y, w, name, attributes, method=None):
    h = 48 + len(attributes)*22 + (54 if method else 12)
    box(d, x, y, w, h, radius=0)
    box(d, x, y, w, 41, fill=TEAL, stroke=TEAL, radius=0)
    text(d, x+w/2, y+27, name, 21, WHITE, True, "middle")
    for i, value in enumerate(attributes):
        text(d, x+17, y+65+i*22, value, 15)
    if method:
        divider = y+48+len(attributes)*22
        line(d, [(x, divider), (x+w, divider)], color=BORDER)
        text(d, x+17, divider+21, method[0], 13)
        text(d, x+17, divider+41, method[1], 13)
    return h


def classes():
    d = page(2, "UML class diagram", "The four library domain classes. Identity accounts and roles use a separate database.")
    class_box(d, 60, 155, 390, "Category", ["+ Id: int", "+ Name: string", "+ Description: string?"])
    class_box(d, 670, 155, 390, "Member", ["+ Id: int", "+ FullName: string", "+ Email: string"])
    class_box(d, 60, 350, 390, "Book", [
        "+ Id: int", "+ Title: string", "+ Author: string", "+ Description: string",
        "+ Isbn: string?", "+ PublishedYear: int?", "+ Language: string", "+ Tags: string?",
        "+ CategoryId: int", "+ /IsAvailable: bool"])
    class_box(d, 670, 350, 390, "Loan", [
        "+ Id: int", "+ BookId: int", "+ MemberId: int", "+ BorrowedOn: DateTime",
        "+ DueOn: DateTime", "+ ReturnedOn: DateTime?", "+ /IsOverdue: bool"],
        ["+ Validate(context: ValidationContext)", "    : IEnumerable<ValidationResult>"])
    line(d, [(255, 281), (255, 350)])
    text(d, 269, 299, "1", 14, TEAL, True)
    text(d, 269, 343, "0..*", 14, TEAL, True)
    text(d, 232, 321, "contains", 14, MUTED, anchor="end")
    line(d, [(865, 281), (865, 350)])
    text(d, 879, 299, "1", 14, TEAL, True)
    text(d, 879, 343, "0..*", 14, TEAL, True)
    text(d, 843, 321, "has loans", 14, MUTED, anchor="end")
    line(d, [(450, 427), (670, 427)])
    text(d, 468, 450, "1", 14, TEAL, True)
    text(d, 626, 450, "0..*", 14, TEAL, True)
    text(d, 560, 411, "has loan history", 14, MUTED, anchor="middle")
    paragraph(d, 477, 500, "One book record = one physical copy.", 169, 15, 22, bold=True)
    paragraph(d, 477, 571, "Many past loans. At most one active loan.", 169, 14, 21, MUTED)
    text(d, 60, 666, "1 = exactly one     0..* = zero or more     + = public     ? = optional     / = calculated property", 14, TEAL)
    text(d, 60, 693, "Relationship lines represent navigation properties. CategoryId, BookId, and MemberId are foreign keys.", 14, MUTED)
    text(d, 60, 719, "ReturnedOn is empty while a loan is active. IsAvailable and IsOverdue are calculated, not stored columns.", 14, MUTED)
    return d


def workflow():
    d = page(3, "How borrowing and returns work", "The librarian records each step. The application validates the loan and saves its history.")
    card(d, 48, 164, 207, 88, "1. Choose records", ["An available book copy", "An existing member"])
    card(d, 298, 164, 207, 88, "2. Enter dates", ["Borrowing date", "Due date"])
    line(d, [(255, 208), (298, 208)], arrow=True)
    pts = [(616, 158), (697, 208), (616, 258), (535, 208)]
    d.add(Polygon([v for x, y in pts for v in (x, H-y)], fillColor=HexColor(PALE), strokeColor=HexColor(TEAL), strokeWidth=1.4))
    text(d, 616, 205, "Valid and", 15, bold=True, anchor="middle")
    text(d, 616, 224, "available?", 15, bold=True, anchor="middle")
    line(d, [(505, 208), (535, 208)], arrow=True)
    card(d, 762, 164, 310, 88, "3. Save the loan", ["ReturnedOn stays empty", "The copy becomes unavailable"], fill=PALE)
    line(d, [(697, 208), (762, 208)], arrow=True)
    text(d, 727, 195, "Yes", 13, TEAL, anchor="middle")
    box(d, 510, 296, 215, 57, fill=GOLD_PALE, stroke=GOLD)
    text(d, 617, 320, "Show the error", 15, GOLD, True, "middle")
    text(d, 617, 340, "Correct the form", 13, GOLD, anchor="middle")
    line(d, [(616, 258), (616, 296)], arrow=True, color=GOLD)
    text(d, 631, 282, "No", 13, GOLD)
    line(d, [(510, 325), (402, 325), (402, 252)], arrow=True, color=GOLD)
    card(d, 762, 384, 310, 88, "4. Confirm the return", ["The librarian confirms the return", "The server records today's date"])
    line(d, [(917, 252), (917, 384)], arrow=True)
    text(d, 932, 314, "Later, when the", 13, MUTED)
    text(d, 932, 333, "book is returned", 13, MUTED)
    card(d, 298, 384, 360, 88, "5. Available again", ["The book can be borrowed again", "The returned loan remains in history"], fill=PALE)
    line(d, [(762, 428), (658, 428)], arrow=True)
    text(d, 48, 515, "Rules the application checks", 19, bold=True)
    text(d, 48, 545, "BorrowedOn cannot be in the future. DueOn must be on or after BorrowedOn.", 15)
    text(d, 48, 570, "A copy has at most one active loan. An active loan becomes overdue after its due date.", 15)
    text(d, 48, 595, "Categories with books, and books or members with loan history, are protected from deletion.", 15)
    text(d, 48, 639, "How the application is built", 19, bold=True)
    labels = [(48, 220, "Browser / Razor views"), (311, 220, "MVC controllers"),
              (574, 220, "EF Core / DbContext"), (837, 235, "SQLite database")]
    for x, width, label in labels:
        box(d, x, 658, width, 42, fill=PALE)
        text(d, x+width/2, 685, label, 15, TEAL, True, "middle")
    for left, right in [(268, 311), (531, 574), (794, 837)]:
        line(d, [(left, 679), (right, 679)], arrow=True)
    text(d, 48, 727, "The arrows show a form submission. SQL Server is an optional database configuration.", 13, MUTED)
    return d


MERMAID = {
    "01-project-overview": '''
flowchart LR
    Staff["Signed-in library staff"] --> App["Library Desk"]
    Reader["Signed-in reader"] --> Books
    Reader --> Categories
    App --> Books["Books: manage, search and view availability"]
    App --> Categories["Categories: organize books"]
    App --> Members["Members: register borrowers and view history"]
    App --> Loans["Loans: borrowing, dates and returns"]
    App --> Overview["Overview: counts, recent loans and overdue notice"]
    Books --> DB[(SQLite database)]
    Categories --> DB
    Members --> DB
    Loans --> DB
    DB --> Overview
    Future["Phase 2 PLANNED: chatbot for recommendations and book information"]
    style Future fill:#FBF0DA,stroke:#8F6325,stroke-dasharray:5 5
''',
    "02-class-diagram": '''
classDiagram
    class Category {
        +int Id
        +string Name
        +string? Description
    }
    class Book {
        +int Id
        +string Title
        +string Author
        +string Description
        +string? Isbn
        +int? PublishedYear
        +string Language
        +string? Tags
        +int CategoryId
        +bool IsAvailable
    }
    class Member {
        +int Id
        +string FullName
        +string Email
    }
    class Loan {
        +int Id
        +int BookId
        +int MemberId
        +DateTime BorrowedOn
        +DateTime DueOn
        +DateTime? ReturnedOn
        +bool IsOverdue
        +Validate(ValidationContext context) IEnumerable~ValidationResult~
    }
    Category "1" -- "0..*" Book : contains
    Book "1" -- "0..*" Loan : has loan history
    Member "1" -- "0..*" Loan : has loans
    note for Book "One record is one physical copy. IsAvailable is calculated."
    note for Loan "At most one active loan per copy. IsOverdue is calculated."
''',
    "03-borrowing-workflow": '''
flowchart TD
    A["Choose an available book and an existing member"] --> B["Enter borrowing and due dates"]
    B --> C{"Valid records and dates, and copy still available?"}
    C -- No --> D["Show error and correct the form"]
    D --> B
    C -- Yes --> E["Save loan: ReturnedOn is empty"]
    E --> F["Book copy is unavailable"]
    F --> G["Later: librarian confirms the book's return"]
    G --> H["Server records today's date in ReturnedOn"]
    H --> I["Copy is available again; loan remains in history"]
'''
}

NOTES = """Library Desk diagram notes

The diagrams describe phase 1 of the implemented project.
Staff accounts manage the library. Reader accounts browse books and categories.
Both roles sign up, log in, and log out. Every sign-up is a reader; the make-staff command gives staff access.
A Member is a borrower record, separate from an authentication account.
The class diagram covers library domain classes. ASP.NET Core Identity accounts
and roles live in the separate accounts.db database and are not shown in that diagram.
Reader accounts do not include self-service borrowing.

Each Book record represents one physical copy.
A Category contains zero or more Books. Each Book has exactly one Category.
A Book has zero or more historical Loans. Each Loan has exactly one Book.
A Member has zero or more Loans. Each Loan has exactly one Member.
Only one active Loan is permitted per copy. ReturnedOn = null means active.
Book.IsAvailable and Loan.IsOverdue are calculated, not stored database columns.
Book.IsAvailable is true when no active loan exists for the copy.
Loan.IsOverdue is true when ReturnedOn is null and DueOn is before today.
Relationship lines represent navigation properties, which are omitted from the boxes.
Loan implements IValidatableObject. CRUD operations are controller actions.
Category names are unique. ISBN and member email do not have unique constraints.
Only active loan dates can be edited. Repeated returns keep the first return date.
An active loan must be returned before its history can be deleted.

Phase 2 is planned only. The future chatbot would ask for reading preferences,
recommend existing catalogue books, and explain stored book information.
No chatbot class, service, external provider, or API is currently implemented.

Source: Models/Category.cs, Models/Book.cs, Models/Member.cs, Models/Loan.cs,
Data/ApplicationDbContext.cs, Controllers, Program.cs, docs/phase-plan.md.

Files: SVG is editable vector artwork. PNG is suitable for reports and slides.
MMD contains editable Mermaid diagram source. PDF combines all three pages.
Regenerate with: py scripts/create_diagrams.py
Dependencies: reportlab, pypdf, and Poppler's pdftoppm command.
"""


def main():
    names = list(MERMAID)
    drawings = [overview(), classes(), workflow()]
    pdf = PDF_DIR / "LibraryDesk-project-diagrams.pdf"
    canvas = Canvas(str(pdf), pagesize=(W, H))
    canvas.setTitle("Library Desk - Project introduction and diagrams")
    canvas.setAuthor("Library Desk project team")
    canvas.setSubject("Phase 1 overview, UML domain model, and borrowing workflow")
    for name, drawing in zip(names, drawings):
        renderPDF.draw(drawing, canvas, 0, 0)
        canvas.showPage()
        renderSVG.drawToFile(drawing, str(ASSETS / f"{name}.svg"))
        (ASSETS / f"{name}.mmd").write_text(dedent(MERMAID[name]).strip()+"\n", encoding="utf-8")
    canvas.save()
    (ASSETS / "project-introduction.txt").write_text(INTRO+"\n", encoding="utf-8")
    (ASSETS / "diagram-notes.txt").write_text(NOTES, encoding="utf-8")

    renderer = shutil.which("pdftoppm")
    bundled_renderer = Path(sys.executable).parent.parent / "native" / "poppler" / "Library" / "bin" / "pdftoppm.exe"
    if not renderer and bundled_renderer.is_file():
        renderer = str(bundled_renderer)
    if not renderer and os.name == "nt":
        candidates = sorted((Path(os.environ["ProgramFiles"]) / "WindowsApps").glob(
            "OpenAI.CodexPrimaryRuntime*/dependencies/native/poppler/Library/bin/pdftoppm.exe"))
        if candidates:
            renderer = str(candidates[-1])
    if not renderer:
        raise RuntimeError("Install Poppler and add pdftoppm to PATH to render the diagrams.")
    document = PdfReader(pdf)
    assert len(document.pages) == 3
    for number, (name, drawing, page) in enumerate(zip(names, drawings, document.pages), 1):
        subprocess.run([renderer, "-f", str(number), "-singlefile", "-r", "120", "-png",
                        str(pdf), str(ASSETS / name)], check=True, capture_output=True)
        assert len(page.extract_text()) > 500
        for item in drawing.contents:
            if isinstance(item, String):
                width = stringWidth(item.text, item.fontName, item.fontSize)
                left = item.x - (width if item.textAnchor == "end" else width/2 if item.textAnchor == "middle" else 0)
                assert 0 <= left < left + width <= W and 0 < item.y < H, item.text
    class_text = document.pages[1].extract_text()
    for label in ("Category", "Book", "Member", "Loan", "IsAvailable", "IsOverdue", "0..*", "Validate"):
        assert label in class_text

    bundle = BUNDLE_DIR / "LibraryDesk-diagrams.zip"
    files = [pdf, *sorted(ASSETS.iterdir()), Path(__file__)]
    with ZipFile(bundle, "w", ZIP_DEFLATED) as archive:
        for path in files:
            archive.write(path, path.name)
    with ZipFile(bundle) as archive:
        assert archive.testzip() is None
        for path in files:
            assert archive.read(path.name) == path.read_bytes()
    print(f"Created and checked {pdf}")
    print(f"Created 3 SVGs, 3 PNGs, 3 Mermaid sources, introduction, notes, and {bundle.name}")


if __name__ == "__main__":
    main()
