# Online Images Hub — Photo Printing

**Jawad Ul Bahar | Full-Stack AI Developer | Python • React • AI Automation | SQL & MongoDB**

Online Images Hub is an ASP.NET Core MVC photo-printing store: customers register, upload JPEG photos, choose print sizes with live PKR pricing, pay by card or at the branch, and track every order. An admin panel manages orders, users, payment verification and print pricing. A built-in **AI Print Assistant** answers price, upload, payment and order-status questions instantly from the live pricing table and the signed-in customer's own orders — no external AI API, no API key, no running cost.

> Identity note: the app was previously branded "MyImage Prints" in the UI while the repository was named Online-Images-Hub. The UI and this README now use one name — **Online Images Hub**. Suggested future rename (not done, to avoid breaking paths): rename the internal `e-project` folder / namespace / solution to `OnlineImagesHub`.

## Screenshots

| Home + live pricing | AI Print Assistant | Order upload |
| --- | --- | --- |
| ![Home](docs/screenshots/01-home-pricing.png) | ![AI Print Assistant](docs/screenshots/02-ai-assistant.png) | ![Order upload](docs/screenshots/03-order-upload.png) |

| My Orders | Admin dashboard | Admin pricing |
| --- | --- | --- |
| ![My Orders](docs/screenshots/04-my-orders.png) | ![Admin dashboard](docs/screenshots/05-admin-dashboard.png) | ![Admin pricing](docs/screenshots/06-admin-pricing.png) |

Demo video: [docs/demo/online-images-hub-demo.mp4](docs/demo/online-images-hub-demo.mp4) — a slow, feature-by-feature walkthrough of the real running app.

## Features

### Customers
- Register / log in with hashed passwords (ASP.NET Core `PasswordHasher`), session-based auth
- Upload multiple JPEG photos per order (`.jpg`/`.jpeg`, max 10 MB each), each with its own print size and quantity (1–100)
- Live order total in PKR, recalculated and priced **on the server** from the pricing table — the browser total is never trusted
- Payment by card or branch payment; only the card's **last 4 digits** are stored for verification — the full number and CVV are never saved
- My Orders with status tracking (Pending → Paid → Processing → Shipped → Delivered), totals and photo previews
- Profile: update email, change password, delete account
- AI Print Assistant widget on every page (see below)

### Admin
- First-run admin setup: the first admin registers at `/Admins/Register`; after that, public admin registration closes and every admin page requires an admin session
- Dashboard: users, orders, photos, revenue, recent users/orders
- All orders with photos, line totals, status updates and payment verification (masked card only)
- Print pricing CRUD (size + PKR price) with duplicate-size protection — changes instantly drive the home page, order form and assistant
- User management (edit / delete)

### AI Print Assistant
- `Services/PrintAssistantService.cs` + `POST /Assistant/Ask` + floating widget (`Views/Shared/_AssistantWidget.cshtml`)
- Honest design: this is a retrieval/rule-based assistant, not an LLM. It answers from real data — the live `PrintSizePrice` table and, when signed in, the customer's latest order — so prices and statuses are always correct, and it works offline with zero API cost.

## Tech stack (exact versions)

| Layer | Technology | Version |
| --- | --- | --- |
| Runtime / SDK | .NET (ASP.NET Core MVC) | SDK 8.0.428 verified (target `net8.0`) |
| ORM | Entity Framework Core | 9.0.7 |
| Database (default) | SQLite via `Microsoft.EntityFrameworkCore.Sqlite` | 9.0.7 |
| Database (optional) | SQL Server via `Microsoft.EntityFrameworkCore.SqlServer` | 9.0.7 |
| Frontend | Razor views, Bootstrap 5, jQuery, BootstrapMade / SB Admin 2 templates | as vendored in `wwwroot` |
| Auth | Session + `PasswordHasher<T>` | built into ASP.NET Core 8 |

Seed pricing: 4x6 = PKR 10.00, 5x7 = PKR 15.00, 8x10 = PKR 25.00 (editable in the admin panel).

## How to run

### Easiest (Windows): double-click `run.bat`
1. Install the **.NET SDK 8.0** from <https://dotnet.microsoft.com/download/dotnet/8.0> (only this is needed — no SQL Server, no Visual Studio).
2. Double-click **`run.bat`** in the repository root.
3. Open <http://localhost:5080>.
4. First run automatically creates the local SQLite database (`e-project/online-images-hub.db`) and seeds print pricing.
5. Create your account at **Register**, place a test order, then create the first admin at <http://localhost:5080/Admins/Register> and sign in at `/Admins/Login`.
6. Stop the app with `Ctrl+C` in the run window.

### Manual (any OS)
```bash
dotnet --version            # must show 8.0.x
dotnet run --project e-project/e-project.csproj --urls http://localhost:5080
```
Then open <http://localhost:5080>. NuGet restore happens automatically on first run (internet needed once).

### Optional: SQL Server instead of SQLite
1. Install SQL Server / LocalDB.
2. In `e-project/appsettings.json` set `"Database": { "Provider": "SqlServer" }` and update `ConnectionStrings:AppDbContext`.
3. Apply the included EF Core migrations:
   ```bash
   dotnet tool install --global dotnet-ef --version 9.0.7
   dotnet ef database update --project e-project/e-project.csproj
   ```
4. Run as above.

### Optional: order-confirmation email
Email is off by default and the app runs fine without it. To enable it, set the `Smtp` section in `appsettings.json` (or environment variables such as `Smtp__Password`) with your own mail server credentials. **Never commit real credentials** — keep them in environment variables / user-secrets.

## Project structure

```
Online-Images-Hub/
├── run.bat                          # one-click local run (Windows)
├── e-project.sln
└── e-project/
    ├── Controllers/                 # Home, Users, Orders, Admins, Assistant
    ├── Models/                      # User, Admin, Order, PhotoOrderItem, PrintSizePrice
    ├── ViewModels/
    ├── Services/                    # PrintAssistantService, OrderEmailService
    ├── Data/AppDbContext.cs
    ├── Migrations/                  # EF Core migrations (SQL Server mode)
    ├── Views/                       # Home, Users, Orders, Admins, Shared (+ assistant widget)
    └── wwwroot/                     # template assets; uploads/ holds customer photos (git-ignored)
```

## Security notes
- Passwords are hashed; card numbers/CVVs are never stored (last 4 digits only).
- Admin pages and all state-changing POSTs are protected (admin session + antiforgery tokens).
- Uploads are validated server-side (JPEG type/extension, 10 MB limit, size must exist in pricing, quantity range) and stored under generated file names.
- No secrets are committed: connection strings are local placeholders and SMTP credentials must come from configuration/environment. If any credential was ever committed in an older version, rotate it — removing it from the latest code does not remove it from git history.
- This is a portfolio/demo-grade store, not a PCI-compliant payment system: real card payments should go through a payment gateway (e.g. Stripe) instead of collecting card details directly.

## Author

**Jawad Ul Bahar | Full-Stack AI Developer | Python • React • AI Automation | SQL & MongoDB**
GitHub: <https://github.com/Jawad-Ul-Bahar>
