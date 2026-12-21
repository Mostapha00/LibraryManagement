# Library project phases

## Phase 1: library management

Phase 1 is the current project. Staff manage categories, book copies, members, and loans. Signed-in readers search and browse the catalogue, borrow available copies for 14 days, and see their own active and returned loans in My loans. Staff confirm physical returns.

Both roles use sign-up, login, and logout. Every sign-up creates a Reader account. The library owner gives an account staff access with the `make-staff.ps1` command. Accounts use ASP.NET Core Identity in a separate SQLite database, while the existing library records remain in their original database. A ReaderMembership links an account ID to a Member after the first successful borrowing. The app does not link existing members by email.

Book descriptions, categories, language, and tags are ordinary catalogue fields. They also provide useful information for a later recommendation feature.

Demonstrate reader and staff sign-in. Use staff to create a book, then borrow it as a reader and show My loans. Show that a second reader cannot borrow the same active copy or see the first reader's history. Return the book through a staff account and show its returned history to the reader. Also demonstrate staff lending to a manually registered member. Complete the authentication, library, and reader borrowing HTTP suites on disposable databases before the presentation.

## Phase 2: catalogue-based recommendation chatbot

Phase 2 is a future feature that requires a separate implementation request. No chatbot, recommendation service, external AI package, API key, or placeholder chat control is included in phase 1.

The proposed chatbot would ask about a reader's preferences, such as topics, genres, language, or books they enjoyed. It would suggest books that already exist in this library's catalogue and explain how each suggestion matches those preferences.

Each suggestion should include the stored book ID, a link to its details, and its current availability. The chatbot could also answer questions using stored information such as the author, description, category, language, and publication year.

If the catalogue contains no suitable match, the chatbot should say so. It should not invent a title, availability, author, or description. Borrowing and returns would continue through the existing library forms.

Before implementation, decide which preferences to collect and how to evaluate useful suggestions against a small set of catalogue examples. Select an implementation approach and provider only when phase 2 is requested.
