# Lingora

A web-based language learning application that combines elements of **Duolingo** and **Kahoot**.

## What it is

The application allows users to learn vocabulary through interactive quizzes and compete with other players in real time. Users can choose learning languages and categories, track their progress, create their own quizzes, and play with friends in multiplayer games.

## Problem and value proposition

**Problem.** Learning vocabulary alone gets boring. It is hard to see what to
practise next, and hard to keep a daily habit.

**Target user.** Beginner and intermediate language learners who want short
practice sessions.

**Value proposition.** Lingora helps language learners build vocabulary with short
quizzes and shows them what to practise next.

| Problem | Feature | Status |
|---|---|---|
| Learning alone is boring | Real-time multiplayer with scores and a ranking | Planned |
| I don't know what I'm weak at | Statistics per category with the weakest and strongest category | In progress |
| It's hard to keep a habit | Daily streak | Available |
| I lose motivation and get bored | Achievements | Planned |
| Ready-made word lists don't fit my needs | Creating my own quizzes, public or private, in the language and category I choose | Available |
| I don't have time for long sessions | Short quizzes with saved progress that continue where I left off | Available |

## How to use it

1. Create an account or log in.
2. Choose the language you want to learn.
3. Start a learning session or join a multiplayer game.
4. Answer questions and track your progress.
5. Review your results and performance feedback.
6. Create and share your own quizzes.

## Tech

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core |
| Frontend | React |
| Database | PostgreSQL |
| Monitoring | OpenTelemetry, Grafana |

The database schema is managed with EF Core migrations. They are applied automatically when the API starts.

## Monitoring (local development) 

The API sends traces, metrics and logs to Grafana with OpenTelemetry. `/health` answers `Healthy` when the API runs and can reach the database.

To open Grafana:

1. Run `docker compose up -d --build`.
2. Open http://localhost:3000 and log in as `admin` with the password from `GRAFANA_PASSWORD` in `.env` (`admin` without a `.env`).
3. Open Explore and choose a data source:
   - Tempo for traces: search for the service `lingora-api`. Each request shows its database queries inside it.
   - Prometheus for metrics, for example `http_server_request_duration_seconds_count`, `quizzes_completed_total` and `lobbies_active`.
   - Loki for logs: `{service_name="lingora-api"}`.

On a server, Grafana's port is reachable only from the server itself, so it isn't exposed to the internet.

## Deployment

The app runs on one server in Docker, behind a Cloudflare Tunnel, and every commit
on `main` is deployed automatically. How it works, how to set up a server, and what
to do when something breaks: [Deployment guide](Docs/deployment.md).

## Team

The project is being developed by Software Systems Engineering students at Vilnius University:

* Edvinas Averlingis
* Gabija Janušauskaitė
* Edgar Dainarovič
* Artūras Sereika
