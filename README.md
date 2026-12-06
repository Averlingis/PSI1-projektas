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

The database schema is managed with EF Core migrations. They are applied automatically when the API starts.

## Team

The project is being developed by Software Systems Engineering students at Vilnius University:

* Edvinas Averlingis
* Gabija Janušauskaitė
* Edgar Dainarovič
* Artūras Sereika
