# Four-person team plan

The application manages a small library's catalogue and borrowing records. Each book record represents one physical copy. Members borrow available copies, and the librarian records their returns.

## Work assignment

| Person | Module | Main files | What to demonstrate |
| --- | --- | --- | --- |
| 1 | Books | `Models/Book.cs`, `Controllers/BooksController.cs`, `Views/Books` | Book CRUD, category dropdown, catalogue search, availability filter, and book details |
| 2 | Categories | `Models/Category.cs`, `Controllers/CategoriesController.cs`, `Views/Categories` | Category CRUD, unique category names, related book lists, and sample data |
| 3 | Members | `Models/Member.cs`, `Controllers/MembersController.cs`, `Views/Members` | Member CRUD, name and email validation, and borrowing history |
| 4 | Loans | `Models/Loan.cs`, `Controllers/LoansController.cs`, `Views/Loans` | Borrowing, date validation, availability checks, returns, and deliberate history deletion |

Agree on the models and relationships together before dividing the implementation. Each person should trace one form from its Razor view through its controller to the database.

The loan module contains more business rules. Person 2 can also manage the JSON sample data and SQL Server migrations. Person 3 can review the shared navigation and forms. Run the final demonstration together.

## Data model

```mermaid
erDiagram
    CATEGORY ||--o{ BOOK : contains
    BOOK ||--o{ LOAN : has
    MEMBER ||--o{ LOAN : borrows
    CATEGORY {
        int Id PK
        string Name UK
        string Description
    }
    BOOK {
        int Id PK
        string Title
        string Author
        string Description
        string Isbn
        int PublishedYear
        string Language
        string Tags
        int CategoryId FK
    }
    MEMBER {
        int Id PK
        string FullName
        string Email
    }
    LOAN {
        int Id PK
        int BookId FK
        int MemberId FK
        date BorrowedOn
        date DueOn
        date ReturnedOn
    }
```

`ReturnedOn` is empty while a loan is active. A unique filtered index on `Loan.BookId` permits only one active loan per copy. Returned loans remain as history.

`Book.IsAvailable` is calculated from its loaded loans. `Loan.IsOverdue` is true when the loan has no return date and its due date is before today. These values are not separate database columns.

## How the borrowing form works

The GET action loads available books and members into dropdowns. On submission, MVC binds the allowed fields and runs the model's validation rules. The controller checks that the selected records exist and that the book remains available.

If validation fails, the controller returns the form with an explanation. If the loan is valid, EF Core saves it. The database's unique filtered index also protects against two requests borrowing the same copy at once.

The return action sets `ReturnedOn` on the server. A repeat return keeps its original value. The book becomes available because it no longer has an active loan.

## Connections to the exercises

| Exercise concept | Project example |
| --- | --- |
| MVC and routing | `/Books/Details/1` |
| Strongly typed Razor views | Views with `@model Book` or `@model Loan` |
| ViewModel | Dashboard counts and lists in `DashboardViewModel` |
| EF Core and CRUD | The four controllers use `ApplicationDbContext` |
| Code First migrations | The SQL Server migration creates the library tables |
| One-to-many relationships | A category has books. A member has loans. |
| Related data and dropdowns | Book forms select categories. Loan forms select books and members. |
| Validation | Data annotations, `ModelState`, dates, and availability checks |
| JSON seed data | `Data/seed-data.json` supplies initial records through `HasData` |

## Presentation order

1. Person 2 adds a category and shows the duplicate-name validation.
2. Person 1 creates a book in that category and finds it through search.
3. Person 3 adds a member and demonstrates email validation.
4. Person 4 borrows the book and shows that this copy is absent from the available-book choices for a new loan.
5. Person 1 shows the availability filter while the book is on loan.
6. Person 4 returns the book and shows that it is available again.
7. Person 3 opens the member's loan history.

Keep phase 1 focused on these operations. The future chatbot is described separately in [the phase plan](phase-plan.md).
