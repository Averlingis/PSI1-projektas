# Lingora

A web-based language learning application with short vocabulary quizzes.

- Live app: https://lingora.live
- Demo video:https://youtu.be/itSqZuGtcLc
- Deployment guide: [Docs/deployment.md](Docs/deployment.md)
- Class diagram: [Docs/Quiz-class-diagram.md](Docs/Quiz-class-diagram.md)
- Architecture decisions: [Docs/adr](Docs/adr)

## What it is

The application allows users to learn vocabulary through short quizzes. Users can choose a learning language and categories, track their progress, keep a daily streak, unlock achievements and create their own quizzes.

## Problem and value proposition

**Problem.** Learning vocabulary alone gets boring. It is hard to see what to
practise next, and hard to keep a daily habit.

**Target user.** Beginner and intermediate language learners who want short
practice sessions.

**Value proposition.** Lingora helps language learners build vocabulary with short
quizzes and shows them what to practise next.

| Problem | Feature | Status |
|---|---|---|
| I don't know what I'm weak at | Statistics per category with the weakest and strongest category | Available |
| It's hard to keep a habit | Daily streak | Available |
| I lose motivation and get bored | Achievements | Available |
| Ready-made word lists don't fit my needs | Creating my own quizzes, public or private, in the language and category I choose | Available |
| I don't have time for long sessions | Short quizzes with saved progress that continue where I left off | Available |

## How to use it

1. Create an account and log in.
2. Choose the language you want to learn. You can change it later in your profile.
3. Find a quiz by category, or continue your unfinished quiz from the home screen.
4. Answer the questions. After each answer you see if it was correct.
5. See your result. In your profile, "Your progress" shows your weakest and strongest category.
6. Create your own quiz, public or private, by hand or from a JSON file.
7. In your profile, change your username and picture, and see your streak and achievements.

## How to run

You need [Docker](https://www.docker.com/products/docker-desktop/) for the app and the tests,
the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) for the tests,
and [Node.js](https://nodejs.org/) for the client checks.

### The app

```bash
docker compose up -d --build
```

This starts the database, the API with the client, and Grafana:

- App: http://localhost:8080
- Grafana: http://localhost:3000

The first start builds the image and takes a few minutes. When the API starts, it creates the
database tables and adds the starting quizzes. Without a `.env` file, development passwords are
used. To use your own, copy `.env.example` to `.env`.

To stop the app, run `docker compose down`. The data stays in Docker volumes.

## Tech

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core, EF Core |
| Frontend | React, Vite |
| Database | PostgreSQL |
| Tests | xUnit, Testcontainers |
| Hosting | Docker, Cloudflare Tunnel |
| CI | GitHub Actions |
| Monitoring | OpenTelemetry, Grafana |

The database schema is managed with EF Core migrations. They are applied automatically when the API starts.

## Monitoring

The API sends traces, metrics and logs to Grafana with OpenTelemetry. `/health` answers `Healthy` when the API runs and can reach the database.

To open Grafana locally:

1. Start the app with `docker compose up -d --build`.
2. Open http://localhost:3000 and log in as `admin` with the password from `GRAFANA_PASSWORD` in `.env` (`admin` without a `.env`).
3. The "Lingora" folder has two dashboards: "API" and "App usage".
4. For your own queries, open Explore and choose a data source:
   - Tempo for traces: search for the service `lingora-api`. Each request shows its database queries inside it.
   - Prometheus for metrics, for example `http_server_request_duration_seconds_count` and `quizzes_completed_total`.
   - Loki for logs: `{service_name="lingora-api"}`.

On the server, Grafana has no open port. It is reachable through the Cloudflare tunnel at
https://grafana.lingora.live and needs a login. Alerts (API down, too many errors, too slow)
are sent to the team's Discord channel.

## Deployment

The app runs on one server in Docker, behind a Cloudflare Tunnel, and every commit
on `main` is deployed automatically. How it works, how to set up a server, and what
to do when something breaks: [Deployment guide](Docs/deployment.md).

## Team

The project is being developed by Software Systems Engineering students at Vilnius University:

* Edvinas Averlingis
* Edgar Dainarovič
* Artūras Sereika
