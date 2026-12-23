# Task Management REST API

[![tests](https://github.com/CS-beep-dot/TaskManagementApi/actions/workflows/ci.yml/badge.svg)](https://github.com/CS-beep-dot/TaskManagementApi/actions/workflows/ci.yml)

A REST API for managing tasks and projects, built with ASP.NET Core and EF Core on SQL Server. I built it step by step while learning backend development, one feature per task.

**What it does**
- Create, update, assign and delete tasks, with filtering, search, sorting and paging
- Login with JWT tokens and roles: only Admins delete projects, only Managers assign tasks, users edit only their own tasks
- A task moves through clear steps (New → InProgress → Completed, or Blocked and back); wrong moves are rejected with 409
- Clear error responses (ProblemDetails) and input validation (FluentValidation)
- Clean architecture: Domain, Application, Infrastructure and API in separate projects
- Unit and integration tests run on every push (GitHub Actions, with a coverage report)

Security details are in [SECURITY.md](SECURITY.md).

## Requirements
- .NET SDK 10
- SQL Server LocalDB (or another SQL Server)
- EF Core tool: `dotnet tool install --global dotnet-ef`

## Setup
Run from the folder containing `TaskManagementApi.slnx`.

**1. Connection string.** `ConnectionStrings:AppDbConnection` in `TaskManagementApi/appsettings.json`. The default uses LocalDB with Windows authentication, so it has no password.

**2. JWT signing key (once per machine).** The key is a secret, so it is not in `appsettings.json` or git. Generate one of at least 32 characters (`openssl rand -base64 48`, or in PowerShell 7 `[Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(48))`) and store it in User Secrets:

```bash
dotnet user-secrets set "Jwt:SigningKey" "<paste-your-key-here>" --project TaskManagementApi
```

Check it with `dotnet user-secrets list --project TaskManagementApi`, or in Visual Studio right-click the project → **Manage User Secrets**. `Jwt:Issuer` and `Jwt:Audience` are already in `appsettings.json`; if any of the three is missing, the app stops with `Jwt:... is missing.` User Secrets load only in `Development`; on a server use the environment variable `Jwt__SigningKey` or a secret store.

**3. Create the database.** Applies the migrations and seeds 2 projects and 2 users. Migrations live in Infrastructure; the API is the startup project because it holds the connection string.

```bash
dotnet ef database update --project TaskManagementApi.Infrastructure --startup-project TaskManagementApi
```

**4. Run the API.**

```bash
dotnet run --project TaskManagementApi --launch-profile https
```

It listens on `https://localhost:7267` and `http://localhost:5264`. The launch profiles set `ASPNETCORE_ENVIRONMENT=Development`, which the token endpoint needs.

**5. Get a token.** In Development, `POST /api/dev/token` returns a signed token for any user and role:

```bash
curl -k -X POST https://localhost:7267/api/dev/token -H "Content-Type: application/json" -d "{\"userId\": 1, \"role\": \"Manager\"}"
```

Send the returned token as `Authorization: Bearer eyJ...`. Tokens expire after 30 minutes. The endpoint returns 404 outside Development, because it is a development-only issuer, not a real login.

| Role | Can do |
|---|---|
| `Admin` | Everything, including deleting projects |
| `Manager` | Create, update, assign and delete any task |
| any other role, e.g. `User` | Create tasks; update only tasks assigned to them (their `userId`) |

## Reset the database
```bash
dotnet ef database drop --project TaskManagementApi.Infrastructure --startup-project TaskManagementApi
dotnet ef database update --project TaskManagementApi.Infrastructure --startup-project TaskManagementApi
```

> **Upgrading from an older version?** The migrations were recreated when the solution was split into layers, so an existing `TaskManagementDb` must be dropped and recreated.

## Run with Docker
Requires Docker Desktop.

1. Create your local settings file and fill in both values:
   ```powershell
   copy .env.example .env
   ```
   `SA_PASSWORD` needs 8+ characters with upper, lower, digit and symbol (no `;`, `=` or `$`). `JWT_SIGNING_KEY` needs 32+ characters.
2. Start the API and SQL Server:
   ```powershell
   docker compose up -d --build
   ```
3. Apply migrations (once, and after new migrations):
   ```powershell
   $pw = (Get-Content .env | Select-String '^SA_PASSWORD=').Line.Split('=', 2)[1]
   dotnet ef database update --project TaskManagementApi.Infrastructure --startup-project TaskManagementApi --connection "Server=localhost,1433;Database=TaskManagementDb;User Id=sa;Password=$pw;TrustServerCertificate=True"
   ```
4. Check: `http://localhost:8080/health` returns `Healthy`. The API runs on `http://localhost:8080` (HTTP only).

Stop with `docker compose down`. Add `-v` to also delete the database.

In Visual Studio, select the **Docker Compose** profile and press Run instead of step 2. It uses its own containers and volume, so apply the migrations there too.

| Problem | Fix |
|---|---|
| `Cannot open database "TaskManagementDb"` | Run step 3 |
| SQL Server container stops right away | `SA_PASSWORD` is too weak |
| Port 1433 or 8080 already in use | Stop the other SQL Server or app using it |

## Endpoints
| Method | Route | Who can call it | Success | Failure |
|---|---|---|---|---|
| POST | `/api/dev/token` | anyone, Development only | 200 with `{ token }` | 404 outside Development |
| GET | `/api/tasks` | any valid token | 200 | 400 invalid filter |
| GET | `/api/tasks/{id}` | any valid token | 200 | 404 unknown ID |
| GET | `/api/tasks/{id}/details` | any valid token | 200 | 404 unknown ID |
| POST | `/api/tasks` | any valid token | 201 with `Location` header | 400 invalid body or unknown project |
| PUT | `/api/tasks/{id}` | `Manager`, `Admin`, or the task's assignee | 200 | 404 unknown ID, 400 invalid body or unknown project |
| PATCH | `/api/tasks/{id}/status` | `Manager`, `Admin`, or the task's assignee | 200 | 404 unknown ID, 409 move not allowed |
| PUT | `/api/tasks/{id}/assignee` | `Manager`, `Admin` | 200 | 404 unknown ID, 400 unknown user |
| DELETE | `/api/tasks/{id}` | `Manager`, `Admin` | 204 | 404 unknown ID |
| DELETE | `/api/projects/{id}` | `Admin` | 204 (also deletes the project's tasks) | 404 unknown ID |

Every endpoint except `/api/dev/token` returns **401** without a valid token and **403** when the role or user is not allowed. To assign or unassign, send `{ "assigneeId": 2 }` or `{ "assigneeId": null }` to `PUT /api/tasks/{id}/assignee`.

### Task fields
| Field | Notes |
|---|---|
| `title` | required, max 150 characters |
| `description` | required, max 800 characters |
| `status` | read-only in `POST` and `PUT`; new tasks start as `New`. Change it with `PATCH /api/tasks/{id}/status` and `{ "status": "InProgress" }` |
| `completedAt` | read-only; set automatically when the task becomes `Completed` |
| `priority` | `0` Low, `1` Medium, `2` High |
| `dueDate` | required, ISO 8601, must be in the future |
| `projectId` | required, must be an existing project |
| `assigneeId` | read-only in `POST` and `PUT`; set it with `PUT /api/tasks/{id}/assignee` |

### Task list: filters and paging
`GET /api/tasks?status=InProgress&priority=High&projectId=1&search=report&sort=dueDate&page=1&pageSize=20`

| Parameter | Default | Notes |
|---|---|---|
| `status` | none | `New`, `InProgress`, `Blocked`, `Completed`; unknown name → 400 |
| `priority` | none | `Low`, `Medium`, `High`; unknown name → 400 |
| `projectId` | none | Tasks in that project |
| `assigneeId` | none | Tasks assigned to that user |
| `search` | none | Text in the title or description |
| `sort` | `Id` | `dueDate` (earliest first) or `-dueDate` (latest first); any other value sorts by `Id` |
| `page` | 1 | Values below 1 become 1 |
| `pageSize` | 20 | Capped at 100; values below 1 become 20 |

Filters combine with AND. Tasks with the same due date are ordered by `Id`, so pages never repeat or skip a task. A page past the end returns empty `items` with the correct `totalCount`. The response contains `items`, `page`, `pageSize`, `totalCount` and `totalPages`.

### SQL and performance notes
One list request runs two queries. EF Core logged this for `?status=New&priority=Medium&projectId=2&search=README&sort=-dueDate`:

```sql
SELECT COUNT(*)
FROM [Tasks] AS [t]
WHERE [t].[Status] = @status AND [t].[Priority] = @priority AND [t].[ProjectId] = @projectId
  AND ([t].[Title] LIKE @search_contains ESCAPE N'\' OR [t].[Description] LIKE @search_contains0 ESCAPE N'\')

SELECT [t].[Id], [t].[AssigneeId], [t].[Description], [t].[DueDate], [t].[Priority], [t].[ProjectId], [t].[Status], [t].[Title]
FROM [Tasks] AS [t]
WHERE ... -- same filters
ORDER BY [t].[DueDate] DESC, [t].[Id]
OFFSET @p ROWS FETCH NEXT @p6 ROWS ONLY
```

- **In SQL, read-only.** Filtering, counting, sorting and paging run in SQL with `AsNoTracking`, so the table is never loaded into memory and no change tracking is done.
- **Order of steps.** Filter → count → sort → `Skip`/`Take`, so `totalCount` counts all matches, not one page.
- **Tiebreaker.** `ThenBy(t => t.Id)` becomes `ORDER BY ..., [t].[Id]`; without it, equal due dates may come back in a different order each time.
- **Page size cap.** 100, so one request cannot read the whole table.
- **Indexes.** `Status` is indexed, and EF Core indexes the `ProjectId` and `AssigneeId` foreign keys. `DueDate` is not, so `sort=dueDate` sorts on every request; add an index if the table grows.
- **Search.** `Contains` becomes `LIKE '%text%'`; a leading `%` cannot use an index, so it scans the filtered rows. Use full-text search for large tables.
- **Deep pages.** `OFFSET` reads every skipped row, so `page=5000` is slower than `page=1`. Cursor (keyset) pagination avoids this, but cannot jump to page N.

## Sample requests
`TaskManagementApi/TaskManagementApi.http` has a request for every endpoint plus the 400, 401 and 404 cases. Run it from Visual Studio or the VS Code REST Client extension.

- **Use the HTTPS host** (`https://localhost:7267`). `UseHttpsRedirection` redirects HTTP to HTTPS, and clients drop the `Authorization` header on redirect, so requests to the HTTP address return 401.
- **Run `managerLogin` and `userLogin` first.** The other requests read the token from their responses, so nothing is pasted. Run them again when you get 401.

`sql-examples.sql` contains join, paging, grouping, foreign key and cascade queries.

## Architecture
Clean architecture with four projects. Dependencies point inward: Domain is at the center and depends on nothing.

```mermaid
flowchart TD
    Api["<b>API</b><br/>TaskManagementApi"]
    Infra["<b>Infrastructure</b><br/>TaskManagementApi.Infrastructure"]
    App["<b>Application</b><br/>TaskManagementApi.Application"]
    Domain["<b>Domain</b><br/>TaskManagementApi.Domain"]
    Tests["<b>Tests</b><br/>TaskManagementApi.Tests"]

    Api --> App
    Api --> Infra
    Infra --> App
    Infra --> Domain
    App --> Domain
    Tests --> Api
```

An arrow means "references". Nothing points out of Domain, and Application points to neither Infrastructure nor API; `ArchitectureTests` checks both rules.

```mermaid
flowchart LR
    Client(["HTTP client"])
    Controller["TasksController<br/><i>API</i>"]
    IService["ITaskService<br/><i>Application</i>"]
    Service["TaskService<br/><i>Application</i>"]
    IRepo["ITaskRepository<br/><i>Application</i>"]
    Repo["EfTaskRepository<br/><i>Infrastructure</i>"]
    Db[("SQL Server<br/>via AppDbContext")]

    Client --> Controller --> IService
    Service -. implements .-> IService
    Service --> IRepo
    Repo -. implements .-> IRepo
    Repo --> Db
```

- **Domain:** entities and enums only; no EF Core or ASP.NET Core reference.
- **Application:** business logic, DTOs, validators and `ITaskRepository`; reaches the database only through that interface.
- **Infrastructure:** `EfTaskRepository` (EF Core + SQL Server), `AppDbContext` and the migrations.
- **API:** controllers, error handling, and the dependency injection wiring in `Program.cs`.

## Design decisions
| Decision | Reason |
|---|---|
| Four projects: Domain, Application, Infrastructure, API | The compiler enforces the layers: Application cannot use `AppDbContext` because it does not reference Infrastructure. |
| `ITaskRepository` in Application, implemented in Infrastructure | Business logic depends on an abstraction, not EF Core (dependency inversion), so the database could change without touching `TaskService`. |
| One task repository, with `ProjectExistsAsync` and `UserExistsAsync` | The service only needs existence checks for projects and users; separate repositories would add code without benefit. |
| `SaveChangesAsync` on the repository | The service decides when a unit of work is complete; with one repository, a unit-of-work interface is not needed yet. |
| Separate `GetByIdAsync` and `GetByIdForUpdateAsync` | Reads use `AsNoTracking`; updates and deletes need a tracked entity so EF Core can save changes. |
| Thin controller | `TasksController` calls `ITaskService` and maps results to status codes; the service returns `null`/`false` for a missing task, which becomes 404. |
| FluentValidation validators in Application, called by the controller | Validation belongs to the use case. Calling it in each action keeps it visible, and `ValidationProblem` gives errors the same ProblemDetails shape as other errors. |
| Reference checks in `TaskService` | They are business rules. The service throws `InvalidReferenceException`, which becomes 400. |
| Entities mapped to `TaskResponseDto` in the service | Entities are never returned, so navigation properties and internal shape stay private. |
| Indexes and relationships in `AppDbContext`, not entity attributes | Keeps Domain free of EF Core. Indexes: unique `Project.Name`, unique `User.Email`, and `Status`, `ProjectId`, `AssigneeId` on tasks. |
| Relationships | A task has one required project and an optional assignee. Deleting a project deletes its tasks; deleting a user keeps their tasks and clears the assignee. IDs are generated by the database. |
| Service, repository and `AppDbContext` are scoped | A `DbContext` is not thread-safe and should live for one request; everything using it shares that lifetime. |
| Public API kept unchanged by the layer split | Routes, status codes and JSON shapes stayed the same, and the integration tests written before the split still pass. |

## Logging and configuration
- **Typed settings checked at startup.** `JwtOptions` and `DatabaseOptions` (in `Configuration/`) use `ValidateOnStart()`. If a required value is missing, the app stops with a clear error such as `Jwt:SigningKey is missing`.
- **Correlation ID.** Each response has an `X-Correlation-Id` header. If the request sends one (up to 64 characters), the API reuses it. If not, the API creates a GUID. Every log line written during the request includes the ID.
- **Structured logs.** `TaskService` logs task creation and status changes with `TaskId`, `ProjectId`, `Priority`, `OldStatus` and `NewStatus` as separate fields. The console writes JSON with scopes, so each line also has `TraceId`, `SpanId`, `RequestId` and `RequestPath`.
- **No secrets in logs.** Log lines hold only IDs and status values. They never include tokens, signing keys, connection strings or user data.

Example log line for `PATCH /api/tasks/2/status` (shortened):
```json
{
  "LogLevel": "Information",
  "Category": "TaskManagementApi.Application.Services.TaskService",
  "Message": "Task 2 status changed from New to InProgress",
  "State": { "TaskId": 2, "OldStatus": "New", "NewStatus": "InProgress" },
  "Scopes": [
    { "TraceId": "62c7d5739a8746f583efb6783f916610", "SpanId": "23129f04ba39d9d8" },
    { "RequestId": "0HNQLS4MVI4UE:00000002", "RequestPath": "/api/tasks/2/status" },
    { "CorrelationId": "fdd2b663-07a2-4f9e-96a7-c75683f2ec4f" }
  ]
}
```

## Task details (async aggregation)
`GET /api/tasks/{id}/details` returns a task with data from three fake external services: comments (300 ms), time tracking (500 ms) and the user directory (400 ms). They are called at the same time with `Task.WhenAll`.

**Failure policy: partial result.**

| Situation | Response |
|---|---|
| Task does not exist | 404; no service is called |
| One or more services fail | 200; the failed part is `null` and its name is in `failedSources`. Each failure is logged as a Warning with the exception |
| Task has no assignee | 200; `assignee` is `null`, which is not a failure |
| Client cancels the request | All calls stop; not logged as a service failure |

**Timing**, measured by `Aggregation_IsFasterThanSequentialCalls` with three 300 ms calls:

| Sequential | `Task.WhenAll` |
|---|---|
| 926 ms | 313 ms |

`ExternalCallLimiter` (`SemaphoreSlim`) allows at most 10 external calls at the same time across all requests.

## Tests
xUnit unit, integration and architecture tests are in `TaskManagementApi.Tests`. Run `dotnet test TaskManagementApi.slnx` or use Test Explorer. They use SQL Server LocalDB, so they run on Windows only, and they do not need your User Secrets: `ApiFactory` sets its own issuer, audience and signing key.

### How the integration tests work
`ApiFactory` extends `WebApplicationFactory<Program>` and runs the real API in memory, through routing, validation, controllers, services, the repository and EF Core.

- **Separate database.** `AppDbContext` points to a new LocalDB database `TaskApi_Test_<guid>`; your `TaskManagementDb` is never touched.
- **Real migrations.** `Database.Migrate()` runs on startup, so schema and seed data (projects 1–2, users 1–2) match production.
- **Cleanup.** `DisposeAsync` deletes the test database.
- **Shared per class.** `TaskApiTests` uses `IClassFixture<ApiFactory>`, so its tests share one database. Each test checks only data it created, so order does not matter.

### Test files
Each folder has its own namespace, for example `TaskManagementApi.Tests.Security`.

| Folder | File | Purpose |
|---|---|---|
| `Common/` | `ApiFactory.cs` | Starts the API with a temporary test database and removes it afterwards |
| | `TestTokens.cs` | Creates signed test tokens; optional parameters make expired, forged or wrong-issuer/audience tokens |
| | `TestHelpers.cs` | Shared HTTP helpers for creating tasks and changing their status |
| `Unit/` | `TaskItemStatusTest.cs` | Allowed status transitions on the entity |
| | `TaskServiceStatusTests.cs` | `TaskService` status changes with a fake repository and clock |
| | `TaskDetailsServiceTests.cs` | Aggregation: partial failure, cancellation, timing and call limit |
| `Integration/` | `TaskApiTests.cs` | HTTP integration tests for `/api/tasks` |
| | `TaskDetailsApiTests.cs` | HTTP tests for `/api/tasks/{id}/details` |
| | `ErrorResponseTests.cs` | 400, 404 and 500 responses have the ProblemDetails shape; a production 500 leaks no details |
| `Security/` | `TokenValidationTests.cs` | Bad tokens are rejected with 401 |
| | `ProjectAuthTests.cs` | Only Admin can delete projects |
| | `TaskAssignAuthTests.cs` | Only Manager and Admin can assign tasks |
| | `TaskUpdateAuthTests.cs` | Per-user task update rule |
| `Diagnostics/` | `CorrelationIdTests.cs` | `X-Correlation-Id` is created when missing and reused when sent |
| | `StartupValidationTests.cs` | Startup fails clearly for an empty connection string or a short signing key |
| `Architecture/` | `ArchitectureTests.cs` | Dependency rules between layers |

### Integration tests (`TaskApiTests`)
| Test | Checks |
|---|---|
| `GetTasks_ReturnsOk` | `GET /api/tasks` returns 200 |
| `PostTask_ValidBody_ReturnsCreatedAndTaskCanBeFetched` | 201 with a `Location` header that returns the task |
| `PostTask_InvalidBody_ReturnsBadRequest` | Empty or blank title, or unknown project → 400 |
| `PostTask_MissingDueDate_ReturnsBadRequest` | Missing `dueDate` → 400 |
| `UnknownId_ReturnsNotFound` | `GET`, `PUT`, `DELETE` on an unknown ID → 404 |
| `PutTask_Existing_ReturnsOkAndChangesAreSaved` | 200 and the change is saved |
| `DeleteTask_Existing_ReturnsNoContentAndTaskIsGone` | 204 and the task is gone |
| `GetTasks_PageSizeOver100_IsCappedAt100` | `pageSize` above 100 → 100 |
| `GetTasks_StatusFilter_ReturnsOnlyMatchingTasks` | `?status=Completed` returns only completed tasks |
| `GetTasks_TotalCount_CountsAllMatches_NotOnlyCurrentPage` | `totalCount` counts every match, not one page |
| `GetTasks_SortByDueDate_ReturnsTasksInDateOrder` | `sort=dueDate` and `-dueDate` return date order |
| `GetTasks_SameDueDate_IsOrderedById` | Equal due dates are ordered by `Id` |
| `GetTasks_PageBeyondEnd_ReturnsEmptyItemsWithCorrectTotal` | Past the end → no items, correct `totalCount` |
| `GetTasks_PageBelowOne_IsTreatedAsPageOne` | `page` ≤ 0 → page 1 |
| `GetTasks_PageSizeBelowOne_FallsBackToDefault` | `pageSize` ≤ 0 → 20 |
| `GetTasks_CombinedFilters_ReturnOnlyTasksMatchingAll` | `status` + `priority` + `search` return only full matches |

The paging tests put a unique GUID in their task titles and search for it, so other tests' tasks are not counted.

### Authorization tests
| File | Tests | Expected |
|---|---|---|
| `TokenValidationTests` | no token, malformed, forged, expired, wrong issuer, wrong audience / valid token | 401 / accepted |
| `ProjectAuthTests` | Admin / Manager / no token / unknown id deletes a project | 204 / 403 / 401 / 404 |
| `TaskAssignAuthTests` | Manager / Admin / User / no token assigns; unknown task; unknown user | 200 / 200 / 403 / 401 / 404 / 400 |
| `TaskUpdateAuthTests` | owner / other user / Manager / no token updates; unknown task | 200 / 403 / 200 / 401 / 404 |

### Architecture tests (`ArchitectureTests`)
Using `GetReferencedAssemblies()`, so no extra packages are needed:
- `Domain_DoesNotReference_Application_Infrastructure_OrApi`: Domain references none of Application, Infrastructure, API, EF Core or ASP.NET Core.
- `Application_DoesNotReference_Infrastructure_OrApi`: Application references none of Infrastructure, API, EF Core or ASP.NET Core.

### Adding a new integration test
1. Add a `[Fact]` or `[Theory]` to `TaskApiTests` and send requests with `_client`.
2. Use `CreateTaskAsync(title, status, priority, date)` (all optional) when the test needs an existing task.
3. Assert only on data your test created, because the class shares one database.

### Troubleshooting
- **`Jwt:SigningKey is missing.`:** set the key (setup step 2).
- **`IDX10720 ... key size must be greater than 256 bits` on `/api/dev/token`:** the signing key is shorter than 32 characters; set a longer one and restart the app.
- **Every protected request returns 401:** the token is missing or expired, was signed with a different key, or the request went to the HTTP address. Use HTTPS and get a new token.
- **`POST /api/dev/token` returns 404:** the app is not in `Development`. Use a launch profile or set `ASPNETCORE_ENVIRONMENT=Development`.
- **All tests fail with `PendingModelChangesWarning`:** the model changed without a migration:
  ```bash
  dotnet ef migrations add <Name> --project TaskManagementApi.Infrastructure --startup-project TaskManagementApi
  ```
- **Cannot connect to `(localdb)\mssqllocaldb`:** check LocalDB with `sqllocaldb info mssqllocaldb`.
- **Leftover `TaskApi_Test_*` databases:** a stopped test run can leave them; delete them in SQL Server Object Explorer.

## Project layout
```
TaskManagementApi/
├─ TaskManagementApi.slnx
├─ README.md
├─ SECURITY.md                        authentication, authorization and secrets
├─ sql-examples.sql
├─ TaskManagementApi/                 API: controllers, Authorization/, Configuration/, ErrorHandling/, Middlewares/, Program.cs, .http, appsettings
├─ TaskManagementApi.Application/     DTOs, services, validators, ITaskRepository, exceptions
├─ TaskManagementApi.Domain/          entities and enums
├─ TaskManagementApi.Infrastructure/  AppDbContext, migrations, EfTaskRepository
└─ TaskManagementApi.Tests/           Common/, Unit/, Integration/, Security/, Diagnostics/, Architecture/
```

## License
MIT, see [LICENSE](LICENSE).
