# Quiz – AZ-900 Practice

![.NET 9](https://img.shields.io/badge/.NET-9-512BD4)
![SQL Server 2022](https://img.shields.io/badge/SQL%20Server-2022-CC2927)
[![CI](https://github.com/Robert-Andries/Quiz/actions/workflows/pipeline.yml/badge.svg?branch=main)](https://github.com/Robert-Andries/Quiz/actions/workflows/pipeline.yml)

A quiz app for practising the **Microsoft Azure Fundamentals (AZ-900)** exam, built in .NET 9. Each quiz is a random set of questions and ends with a pass or fail result.

It has three parts:

- a **Web API** that stores the questions and scores the answers;
- a **web portal** (ASP.NET Core MVC);
- a **desktop app** (WPF).

| Start page | Multiple choice | Fill in the blank |
|---|---|---|
| ![Start page of the web portal](docs/images/web-home.png) | ![Question with two correct options selected](docs/images/web-quiz-choice.png) | ![Sentence with a missing part and four options](docs/images/web-quiz-blank.png) |

| Result | Desktop app | API in Swagger |
|---|---|---|
| ![Passed quiz with the number of correct and wrong answers](docs/images/web-result-pass.png) | ![Question in the desktop app](docs/images/wpf-quiz.png) | ![API endpoints in Swagger UI](docs/images/swagger.png) |

**Contents:** [Features](#features) · [Tech stack](#tech-stack) · [Architecture](#architecture) · [Engineering highlights](#engineering-highlights) · [Getting started](#getting-started) · [Configuration](#configuration) · [Testing](#testing) · [CI](#ci) · [Current limitations](#current-limitations)

## Features

- **Random quizzes:** every quiz picks its questions at random from the database.
- **Two question types:** multiple choice, with one or more correct options, and fill in the blank.
- **Result:** the number of correct and wrong answers, and whether the quiz was passed.
- **Adjustable difficulty:** the number of questions and of allowed mistakes are set in the configuration.

## Tech Stack

| Area | Technologies |
|---|---|
| API | .NET 9, ASP.NET Core, Swagger, Serilog |
| Web portal | ASP.NET Core MVC, Razor |
| Desktop app | WPF with MVVM, Prism.Core |
| Data | EF Core 9, SQL Server 2022 |
| Testing | xUnit, FluentAssertions, Moq, `WebApplicationFactory` |
| DevOps | Docker, GitHub Actions, Snyk |

## Architecture

```mermaid
flowchart LR
    WEB["Web portal<br/>ASP.NET Core MVC"] -- "HTTP / JSON" --> API
    WPF["Desktop app<br/>WPF"] -- "HTTP / JSON" --> API
    API["Web API<br/>scoring and quiz sessions"] --> DB[("SQL Server<br/>questions")]
```

Only the API reads the question database and knows the correct answers. The two clients show the questions and send back what the user selected.

| Project | Contains |
|---|---|
| `Quiz.DomainLayer` | Entities, value objects and repository interfaces. References no other project. |
| `Quiz.ApplicationLayer` | Choosing the questions, removing the correct answers and scoring |
| `Quiz.PersistenceLayer` | EF Core contexts, repositories, migrations and the in-memory quiz sessions |
| `Quiz.Shared` | The quiz settings |
| `Quiz.WebApi` | The API |
| `Quiz.AspNetUI` | The web portal. It keeps the quiz in progress in an EF Core in-memory database. |
| `Quiz.WPFUI` | The desktop app |

### How a quiz works

```mermaid
sequenceDiagram
    participant C as Client
    participant A as Web API
    C->>A: GET /api/v1/questions
    A->>A: choose random questions and save a session
    A-->>C: quizId and questions, without correct answers
    Note over C: the user answers the questions
    C->>A: POST /api/v1/questions (quizId and answers)
    A->>A: score the answers against the session
    A-->>C: result
```

## Engineering Highlights

### Correct answers stay on the server

The API removes the correct options before it sends a quiz, so they cannot be found in the response. Scoring also happens only in the API, and the client receives just the result.

### The client cannot choose what is scored

When it hands out a quiz, the API saves a session with the IDs of its questions. The session expires after two hours. The answers are scored against that session:

| What the client sends | What the API does |
|---|---|
| No answer for a question | Counts it as wrong |
| An answer to a question from outside the quiz | Returns `400 Bad Request` |
| Two answers to the same question | Returns `400 Bad Request` |
| An unknown or expired quiz ID | Returns `404 Not Found` |

### Submitting again does not change the result

The session keeps the first result. If the same quiz is sent again, because of a retry or a second attempt with better answers, the API returns that first result.

### The desktop app recovers from failed submissions

If the API is unavailable at the end of a quiz, the user can retry without losing the answers. If the session has expired, the app offers a new quiz instead of retrying forever.

### Configuration problems show up early

The `/health` endpoint reports a problem if the quiz settings make no sense, for example when every question may be answered wrong, or if the connection string is missing. Both clients check it before starting a quiz and show a message if the API is not ready.

## Getting Started

You need the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) and [Docker Desktop](https://www.docker.com/products/docker-desktop/), or your own SQL Server. The desktop app runs only on Windows. The commands are for PowerShell.

1. Clone the repository and open the solution folder:

   ```powershell
   git clone https://github.com/Robert-Andries/Quiz.git
   cd Quiz/Quiz
   ```

2. Start SQL Server:

   ```powershell
   docker run -d --name quiz-sql -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=Password123!" -p 1433:1433 mcr.microsoft.com/mssql/server:2022-latest
   ```

3. Start the API:

   ```powershell
   $env:ConnectionStrings__QuizDatabase = "Server=localhost,1433;Database=Questions;User Id=sa;Password=Password123!;TrustServerCertificate=True;"
   dotnet run --project Quiz.WebApi --launch-profile http
   ```

   It creates the `Questions` database. Swagger UI is at http://localhost:5050.

4. The database starts empty. Connect to `localhost,1433` with any SQL client, as `sa` with the password above, and add at least two questions to the `Questions` database:

   ```sql
   INSERT INTO Questions (Text, TextSecond, Options, CorectOption, Type) VALUES
   (N'To build a hybrid cloud, you must deploy resources to the public cloud.', NULL,
    N'["Yes","No"]', N'[0]', 0),
   (N'An Azure', N'is a logical container used to group related resources for an Azure solution',
    N'["resource group","subscription","management group","region"]', N'[0]', 1);
   ```

5. In a second terminal, from the same folder, start the web portal and open http://localhost:8080:

   ```powershell
   $env:Api__QuestionsEndpoint = "http://localhost:5050/api/v1/questions"
   $env:Api__BaseUrl = "http://localhost:5050/"
   $env:Api__HealthEndpoint = "http://localhost:5050/health"
   dotnet run --project Quiz.AspNetUI --launch-profile http
   ```

6. To use the desktop app, first set the API addresses in `Quiz.WPFUI/appsettings.json`:

   ```json
   {
     "Api": {
       "QuestionsEndpoint": "http://localhost:5050/api/v1/questions",
       "BaseUrl": "http://localhost:5050/"
     }
   }
   ```

   Then start it from its own folder, because it looks for this file in the current folder:

   ```powershell
   cd Quiz.WPFUI
   dotnet run
   ```

The passwords above are for local development only.

<details>
<summary>Columns of the Questions table</summary>

| Column | Meaning |
|---|---|
| `Text` | The question, or the text before the blank |
| `TextSecond` | The text after the blank; `NULL` for multiple choice |
| `Options` | The options, as a JSON array |
| `CorectOption` | The positions of the correct options, as a JSON array that starts from 0 |
| `Type` | `0` for multiple choice, `1` for fill in the blank |

</details>

## Configuration

The quiz settings are in `Quiz.WebApi/appsettings.json`:

| Setting | Meaning | Default |
|---|---|---|
| `QuizSettings:NumberOfQuestions` | Questions in a quiz. The database needs at least this many. | `2` |
| `QuizSettings:MaxNumberOfWrongAnswers` | Wrong answers allowed for a pass | `1` |

You can also set them as environment variables, for example `QuizSettings__NumberOfQuestions=5`.

## Testing

| Project | What it checks |
|---|---|
| `Quiz.UnitTests` | Domain, scoring, controllers, web portal and repositories |
| `Quiz.ApiTests` | The API over HTTP, with an in-memory database |
| `Quiz.WPFUI.Tests` | Sending answers from the desktop app and recovering from errors |

The tests need no database. Run them on Windows, from the solution folder:

```powershell
dotnet test
```

## CI

GitHub Actions runs on every push and pull request to `main`. It builds the solution and runs all tests in Debug and Release, and fails if Snyk finds a NuGet vulnerability of medium severity or higher.

## Current Limitations

- Questions have to be added to the database by hand. `AzureAZ900.json` holds 44 questions, but nothing imports them yet.
- Quiz sessions are kept in the API's memory, so a restart ends the quizzes in progress.
- The desktop app does not show the text after the blank in fill-in-the-blank questions.
- The API and the web portal have Dockerfiles, but there is no Compose file that starts everything together.
