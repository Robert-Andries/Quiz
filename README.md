# Quiz

![.NET 9](https://img.shields.io/badge/.NET-9-512BD4)
![SQL Server](https://img.shields.io/badge/SQL%20Server-2022-CC2927)
[![CI](https://github.com/Robert-Andries/Quiz/actions/workflows/pipeline.yml/badge.svg?branch=main)](https://github.com/Robert-Andries/Quiz/actions/workflows/pipeline.yml)

A quiz application for practising the **Microsoft Azure Fundamentals (AZ-900)** exam, built in .NET 9 with a
layered architecture. Every run hands out a fresh, random set of questions; at the end the user gets a pass/fail verdict and a short score report.

One **Web API** owns the questions and does all the scoring. Two clients use it: an **ASP.NET Core MVC** web portal
and a **WPF** desktop app.

The API never trusts the client with the answers: correct options are stripped before a quiz leaves the server, and
a submission is scored against a server-side session that remembers exactly which questions were handed out.

| Start page | Multiple-answer question | Fill-in-the-blank question |
|---|---|---|
| ![Start page](docs/images/web-home.png) | ![Multiple-answer question](docs/images/web-quiz-choice.png) | ![Fill-in-the-blank question](docs/images/web-quiz-blank.png) |

| Result: passed | Result: failed | Swagger UI |
|---|---|---|
| ![Passed](docs/images/web-result-pass.png) | ![Failed](docs/images/web-result-fail.png) | ![Swagger](docs/images/swagger.png) |

| WPF desktop client: start | WPF desktop client: question |
|---|---|
| ![WPF start](docs/images/wpf-home.png) | ![WPF question](docs/images/wpf-quiz.png) |

## Features

- **Random quizzes**: each quiz is a random set of questions drawn from the question bank. The number of questions
  is set in configuration.
- **Two question types**: multiple choice (one or more correct options) and fill-in-the-blank.
- **Pass/fail scoring**: the result shows the total, correct and wrong answers. The quiz is passed when the number
  of wrong answers is at most `MaxNumberOfWrongAnswers`.
- **Two clients**: a web portal (ASP.NET Core MVC) and a desktop app (WPF, MVVM), both backed by the same API.
- **Health checks**: the API exposes `/health`, and the web portal checks it before starting a quiz.

## Tech Stack

**Backend (Web API)**
- .NET 9, ASP.NET Core Web API (controllers), API versioning (`Asp.Versioning.Mvc`)
- Entity Framework Core 9 with SQL Server
- Serilog (console), Swagger (Swashbuckle), health checks

**Clients**
- Web portal: ASP.NET Core MVC with Razor views
- Desktop: WPF on .NET 9 (MVVM, `IHttpClientFactory`, dependency injection)

**Testing**
- xUnit, FluentAssertions, Moq, Coverlet
- `Microsoft.AspNetCore.Mvc.Testing` with the EF Core InMemory provider for API tests

**Infrastructure**
- Dockerfiles for the Web API and the web portal
- GitHub Actions, Snyk

## Architecture

```mermaid
flowchart LR
    WEB["Quiz.AspNetUI<br/>ASP.NET Core MVC"]
    WPF["Quiz.WPFUI<br/>WPF · MVVM"]

    subgraph API["Quiz.WebApi"]
        direction TB
        CTRL["QuestionsController<br/>api/v1/questions"]
        APP["Quiz.ApplicationLayer<br/>QuizService · QuestionService"]
        SESS["In-memory quiz sessions"]
        CTRL --> APP
        CTRL --> SESS
    end

    DB[("SQL Server<br/>Questions table")]
    MEM[("EF Core InMemory<br/>quiz in progress")]

    WEB -- "HTTP / JSON" --> CTRL
    WPF -- "HTTP / JSON" --> CTRL
    WEB --> MEM
    APP --> DB
```

The solution (`Quiz/QuizSolution.sln`) is split into layers:

| Project | Role | References |
|---|---|---|
| `Quiz.DomainLayer` | Entities (`Question`, `Quiz`, `QuizSession`, `Statistics`), value objects (`QuizSubmission`, `SelectedAnswer`) and repository interfaces | none |
| `Quiz.ApplicationLayer` | Business logic: picking random questions, removing correct answers, scoring | Domain |
| `Quiz.PersistenceLayer` | EF Core `DbContext`s, repositories, the in-memory session store, migrations | Domain |
| `Quiz.Shared` | Settings shared by the API and the clients (`QuizSettings`) | none |
| `Quiz.WebApi` | REST API, the only component that talks to SQL Server | Application, Domain, Persistence, Shared |
| `Quiz.AspNetUI` | Web portal; keeps the quiz in progress in an EF Core InMemory store | Domain, Persistence |
| `Quiz.WPFUI` | Desktop client | Domain, Shared |

The domain layer has no dependencies, and the clients never reference the application layer: all scoring happens
in the API.

### Quiz flow

```mermaid
sequenceDiagram
    participant C as Client (web / WPF)
    participant A as Web API
    participant S as Session store
    participant D as SQL Server

    C->>A: GET /api/v1/questions
    A->>D: load questions
    A->>A: pick N random questions
    A->>S: save session (quizId, question ids, expires in 2h)
    A-->>C: quiz with quizId, correct options removed
    Note over C: user answers one question at a time
    C->>A: POST /api/v1/questions { quizId, answers }
    A->>S: load session
    A->>A: score only the session's questions
    A->>S: keep the first result
    A-->>C: Statistics (passed, correct, wrong)
```

## Engineering Highlights

**Answers stay on the server**
`GET /api/v1/questions` removes the correct options from every question before it returns the quiz, so they cannot
be read from the response. The client gets back only the question text, the options and a `quizId`.

**Submissions are scored against a server-side session**
When a quiz is handed out, the API stores a `QuizSession` with the ids of the questions it gave and an expiry
(2 hours). A submission must carry that `quizId`, and it is scored only against those questions:
- an answer for a question that was not part of the quiz is rejected with **400**;
- answering the same question twice is rejected with **400**;
- a question left unanswered counts as wrong;
- an unknown or expired `quizId` returns **404**.

**Submitting twice gives the same result**
The first accepted result is stored on the session (`SaveResultIfAbsent`, guarded by a lock). Sending the same quiz
again, by a retry or by two requests at the same time, returns that first result instead of scoring it again.

**Answers are compared as sets**
`QuestionService.CheckQuestionResponse` compares the selected options with the correct ones as sets, so ticking the
same correct option twice cannot stand in for a second correct option.

**Duplicate form posts are ignored in the web portal**
Each answer form carries the id of the question it answers. If a double click or a page refresh sends an answer for a
question that was already answered, the controller ignores it instead of recording it as the next question's answer.

**Configuration is checked at runtime**
The `/health` endpoint runs a custom health check (`AppSettingsFile`) that fails when `NumberOfQuestions` is not
positive, when `MaxNumberOfWrongAnswers` is negative or not smaller than `NumberOfQuestions`, or when the connection
string is missing. The web portal checks `/health` before each new quiz. If the check fails, the portal shows an
error page. The next attempt checks the API again.

The API and web portal send `Cache-Control: no-store` on quiz responses so each start creates a fresh session.

**Testing**

| Suite | Tests |
|---|---|
| `Quiz.UnitTests` (domain, services, controllers, web portal and persistence) | 42 |
| `Quiz.ApiTests` (API pipeline with `WebApplicationFactory` and an InMemory database) | 9 |
| `Quiz.WPFUI.Tests` (desktop quiz submission and recovery) | 3 |

## Getting Started

### Prerequisites
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- SQL Server, or Docker Desktop to run it in a container
- Windows, for the WPF client
- An IDE (Visual Studio 2022, JetBrains Rider or VS Code)

### 1. Clone the repository

```bash
git clone https://github.com/Robert-Andries/Quiz.git
cd Quiz/Quiz
```

### 2. Start SQL Server

If you don't have SQL Server installed, run it in Docker:

```bash
docker run -d --name quiz-sql -e ACCEPT_EULA=Y -e "MSSQL_SA_PASSWORD=Password123!" -p 1433:1433 mcr.microsoft.com/mssql/server:2022-latest
```

### 3. Start the Web API

The connection string in `Quiz.WebApi/appsettings.json` uses the host name `database`, which only resolves inside a
Docker network. When you run the API on your machine, override it with an environment variable (PowerShell):

```powershell
$env:ConnectionStrings__QuizDatabase = "Server=localhost,1433;Database=Questions;User Id=sa;Password=Password123!;TrustServerCertificate=True;"
dotnet run --project Quiz.WebApi --launch-profile http
```

The API listens on http://localhost:5050. In the `Development` environment it applies the EF Core migrations at
startup and serves Swagger UI at the root (http://localhost:5050).

| Endpoint | Description |
|---|---|
| `GET /api/v1/questions` | Starts a quiz: returns `quizId` and random questions without the correct answers |
| `POST /api/v1/questions` | Finishes a quiz: takes `{ quizId, answers }` and returns the statistics |
| `GET /health` | Health check |

### 4. Add questions

Migrations create an empty `Questions` table; the app does not seed it. Insert some questions, for example:

```sql
INSERT INTO Questions (Text, TextSecond, Options, CorectOption, Type) VALUES
(N'To build a hybrid cloud, you must deploy resources to the public cloud.', NULL, N'["Yes","No"]', N'[0]', 0),
(N'An Azure', N'is a logical container used to group related resources for an Azure solution',
 N'["resource group","subscription","management group","region"]', N'[0]', 1);
```

The table needs at least `NumberOfQuestions` rows (see [Configuration](#configuration)). A bank of AZ-900 questions
is kept in `Quiz/AzureAZ900.json` in its own format; it is not imported automatically.

### 5. Start the web portal

```powershell
$env:Api__QuestionsEndpoint = "http://localhost:5050/api/v1/questions"
$env:Api__BaseUrl = "http://localhost:5050/"
$env:Api__HealthEndpoint = "http://localhost:5050/health"
dotnet run --project Quiz.AspNetUI --launch-profile http
```

The portal runs at http://localhost:8080. The API must be available when you start a quiz.

### 6. Start the desktop client (Windows)

Set the API addresses in `Quiz.WPFUI/appsettings.json` (or in the project's user secrets):

```json
{
  "Api": {
    "QuestionsEndpoint": "http://localhost:5050/api/v1/questions",
    "BaseUrl": "http://localhost:5050/"
  }
}
```

Then run it:

```powershell
dotnet run --project Quiz.WPFUI
```

### Docker

`Quiz.WebApi/Dockerfile` and `Quiz.AspNetUI/Dockerfile` build images for the API and the portal; the build context is
the `Quiz` folder. Their default settings expect the database at `database:1433` and the API at `quiz.webapi:5050`.

## Configuration

`Quiz.WebApi/appsettings.json`:

| Key | Description | Default |
|---|---|---|
| `ConnectionStrings:QuizDatabase` | SQL Server connection string | `Server=database,1433;...` |
| `QuizSettings:NumberOfQuestions` | Questions per quiz | `2` |
| `QuizSettings:MaxNumberOfWrongAnswers` | Most wrong answers that still pass | `1` |

`Quiz.AspNetUI/appsettings.json`: `Api:QuestionsEndpoint`, `Api:BaseUrl`, `Api:HealthEndpoint`.

Every key can be overridden with an environment variable, using `__` in place of `:`
(for example `QuizSettings__NumberOfQuestions=5`).

## Database Design

The questions live in a single `Questions` table. Thanks to the repository pattern, the storage can be replaced
without touching the application layer.

| Column | Type | Description |
|---|---|---|
| `Id` | `int` | Primary key (identity) |
| `Text` | `nvarchar(max)` | The question text; for fill-in-the-blank, the text before the blank |
| `TextSecond` | `nvarchar(max)`, nullable | For fill-in-the-blank, the text after the blank |
| `Options` | `nvarchar(max)` | The options, as a JSON array of strings |
| `CorectOption` | `nvarchar(max)` | Zero-based indices of the correct options, as a JSON array |
| `Type` | `int` | `0` = multiple choice, `1` = fill-in-the-blank |

Quiz sessions are kept in the API's memory (`InMemoryQuizSessionRepository`), not in the database.

## Testing

```bash
dotnet test Quiz/QuizSolution.sln
```

The API tests replace SQL Server with the EF Core InMemory provider, so no database is needed.

Code coverage:

```bash
dotnet test Quiz/QuizSolution.sln --collect:"XPlat Code Coverage"
```

## CI Pipeline

The GitHub Actions workflow `.github/workflows/pipeline.yml` runs on pushes and pull requests to `main`:

- **Build and test** on Windows, in both `Debug` and `Release` configurations: restore, build, run all tests.
- **Snyk** scans the NuGet dependencies and fails on vulnerabilities of medium severity or higher.

## Repository Layout

```
.github/workflows/          CI pipeline (pipeline.yml)
docs/images/                Screenshots used in this README
Quiz/
  QuizSolution.sln
  Quiz.DomainLayer/         Entities, value objects, repository interfaces
  Quiz.ApplicationLayer/    QuizService, QuestionService
  Quiz.PersistenceLayer/    EF Core DbContexts, repositories, migrations, session store
  Quiz.Shared/              Shared settings
  Quiz.WebApi/              REST API (Dockerfile included)
  Quiz.AspNetUI/            Web portal (Dockerfile included)
  Quiz.WPFUI/               Desktop client
  Quiz.UnitTests/           Unit tests
  Quiz.ApiTests/            API tests
  AzureAZ900.json           AZ-900 question bank
```

## Known Limitations

- Quiz sessions live in the API's memory: they are lost when the API restarts and are not shared between several
  API instances.
- The question bank is not seeded automatically.
