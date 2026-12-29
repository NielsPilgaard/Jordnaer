# Jordnaer.E2E.Tests

E2E browser tests using **NUnit 4.4 + Playwright 1.57**.

## Running Tests

```bash
# E2E tests (self-contained — no external app or secrets needed)
dotnet test tests/web/Jordnaer.E2E.Tests --filter Category!=SkipInCi

# The same tests against the Docker image, which runs with production settings
docker build -t minimoeder-website:e2e .
Playwright__Image=minimoeder-website:e2e dotnet test tests/web/Jordnaer.E2E.Tests --filter Category!=SkipInCi

# Only the smoke tests, against a site that is already running
Playwright__BaseUrl=https://mini-moeder.dk dotnet test tests/web/Jordnaer.E2E.Tests --filter Category=Smoke
```

`Playwright__Browser` is `Chromium` (default), `Webkit` (Safari) or `Firefox`. When a test fails, all open pages are saved in
`bin/<configuration>/screenshots/failed`. With an image, the app's log is saved as `bin/<configuration>/app-container.log`.

## Architecture

### Self-contained — no running app needed

This describes the default mode. With `Playwright__Image`, the app runs in a container instead, and the tests share only the
database, blob storage and emails with it.

E2E tests boot the real ASP.NET Core app in-process using `E2eWebApplicationFactory` (modelled on `JordnaerWebApplicationFactory` from the unit test project). SQL Server and Azurite are spun up automatically via Testcontainers. **No secrets, no deployed environment, no URL config required.**

### Key infrastructure files

| File | Purpose |
|------|---------|
| `Infrastructure/E2eWebApplicationFactory.cs` | Boots the app + containers, seeds test users |
| `Infrastructure/FakeEmailServer.cs` | Receives the app's emails, so tests can follow the links in them |
| `Infrastructure/SmokeTestsOnlyOnLiveSiteAttribute.cs` | Skips everything but smoke tests on a running site |
| `Infrastructure/ScreenshotOnFailureAttribute.cs` | Saves the open pages when a test fails |
| `Infrastructure/BrowserExtensions.cs` | Browser/page helpers (login, new page) |
| `Infrastructure/TestConfiguration.cs` | Playwright config (headless, browser, device) |
| `Infrastructure/PageObjectHelpers.cs` | Extension methods to create page objects |
| `Infrastructure/TestCategory.cs` | `UI`, `Authenticated`, `SkipInCi`, `Smoke` enum |
| `SetUpFixture.cs` | Global NUnit setup — starts factory, logs in both users |

### Test users

Two users are seeded by `E2eWebApplicationFactory` on every test run. Credentials are hardcoded constants — no config needed:

| Constant | Value |
|----------|-------|
| `E2eWebApplicationFactory.UserAEmail` | `user-a@e2e.test` |
| `E2eWebApplicationFactory.UserAPassword` | `E2eUserA!1` |
| `E2eWebApplicationFactory.UserBEmail` | `user-b@e2e.test` |
| `E2eWebApplicationFactory.UserBPassword` | `E2eUserB!1` |

- **User A** → `SetUpFixture.Context` (auth state in `auth.json`)
- **User B** → `SetUpFixture.ContextB` (auth state in `auth-b.json`)
- **Unauthenticated** → `SetUpFixture.Browser` (no stored state)

### Seeded group

`E2eWebApplicationFactory.SeededGroupName` exists before the app gets its first request, so it's found no matter what is cached.
User B owns it. Never change it in a test, except by adding members.

### Page Object Model

All page interactions live in `PageObjects/`. Each class receives `IPage` via primary constructor and exposes async action methods plus `ILocator` getters for assertions. Register new page objects in `Infrastructure/PageObjectHelpers.cs`.

| Page Object | File | Key area |
|-------------|------|----------|
| `LoginPage` | `PageObjects/LoginPage.cs` | Login form |
| `SignUpPage` | `PageObjects/SignUpPage.cs` | Create an account and complete the profile |
| `PasswordResetPage` | `PageObjects/PasswordResetPage.cs` | Forgotten password |
| `LandingPage` | `PageObjects/LandingPage.cs` | Landing page nav/footer |
| `ChatPage` | `PageObjects/ChatPage.cs` | Chat user search + messaging |
| `TopBarPage` | `PageObjects/TopBarPage.cs` | Notification bell, nav links |
| `NotificationsPage` | `PageObjects/NotificationsPage.cs` | Notifications list, mark read |
| `GroupPage` | `PageObjects/GroupPage.cs` | Create/search groups |
| `GroupSearchPage` | `PageObjects/GroupSearchPage.cs` | Search, group cards and map on the group page |
| `GroupDetailsPage` | `PageObjects/GroupDetailsPage.cs` | One group's page: join, write, leave |
| `GroupMembersPage` | `PageObjects/GroupMembersPage.cs` | Owner approves members |
| `ProfilePage` | `PageObjects/ProfilePage.cs` | Edit profile fields |
| `PublicProfilePage` | `PageObjects/PublicProfilePage.cs` | A person's public profile |
| `PostPage` | `PageObjects/PostPage.cs` | Create/delete posts |
| `UserSearchPage` | `PageObjects/UserSearchPage.cs` | Find families: filters, cards, start a chat |

## Adding a new E2E test

1. Create `AuthenticatedTests/MyFeatureTests.cs` (authenticated) or a root-level file (unauthenticated).
2. Inherit `BrowserTest` (from `Microsoft.Playwright.NUnit`).
3. Apply `[Parallelizable(ParallelScope.All)]`, `[TestFixture]`, and `[Category(nameof(TestCategory.UI))]`.
4. For authenticated tests also apply `[Category(nameof(TestCategory.Authenticated))]`.
5. Use `SetUpFixture.Context` (User A), `SetUpFixture.ContextB` (User B), or `SetUpFixture.Browser` (unauthenticated).
6. Use `SetUpFixture.BaseUrl` — never hardcode a URL.
7. If the test is order-dependent or mutates shared state, use `[Parallelizable(ParallelScope.None)]`.
8. Create or reuse a page object in `PageObjects/` — never inline locators directly in tests.
9. Get app services from `SetUpFixture.Services` only to read or write the database. The app may run in another process.
10. Smoke tests run against the live site: only read public pages, and don't expect specific content.
11. Wait for something the user sees, such as "Din profil er blevet opdateret!". Blazor works over a WebSocket, so
    `NetworkIdle` doesn't mean that it's done.
12. After opening a Blazor page, call `page.WaitForBlazorAsync()` before clicking or typing.

## Important notes

- The `WebApplicationFactory` boots the real Blazor Interactive Server app. The test server uses HTTP (`http://127.0.0.1:<random port>`), not HTTPS.
- `Microsoft.Playwright.Program.Main(["install"])` in `SetUpFixture` handles browser installation; it is a no-op when browsers are already installed.
- `UserManager<ApplicationUser>` is used to create test users so password hashing is correct. `EmailConfirmed = true` is required because `RequireConfirmedAccount = true` in the app's Identity options.
- Users A and B may have several chats with each other, because tests run in parallel. Open a specific chat by its URL.
