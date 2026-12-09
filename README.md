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

## Monitoring

The API sends traces, metrics and logs to Grafana with OpenTelemetry. `/health` answers `Healthy` when the API runs and can reach the database.

To open Grafana:

1. Run `docker compose up -d --build`.
2. Open http://localhost:3000 and log in as `admin` with the password from `GRAFANA_PASSWORD` in `.env` (`admin` without a `.env`).
3. Open Explore and choose a data source:
   - Tempo for traces: search for the service `lingora-api`. Each request shows its database queries inside it.
   - Prometheus for metrics, for example `http_server_request_duration_seconds_count`, `quizzes_completed_total` and `lobbies_active`.
   - Loki for logs: `{service_name="lingora-api"}`.

On a server, Grafana's port is reachable only from the server itself, so it isn't exposed to the internet.

# Deployment

The app runs on our server with Docker Compose and is reachable on our domain through a Cloudflare Tunnel.

## How it works

```
browser ──HTTPS──> Cloudflare ──tunnel (outbound from server)──> tunnel container
                                                                    ├─> api:8080      (app + /hubs, /health)
                                                                    └─> grafana:3000  (Grafana login)
api ──SQL──> db:5432          api ──OTLP──> grafana:4317 (traces, metrics, logs)
```

- **No ports are open on the server.** `cloudflared` opens an outbound connection to Cloudflare, and Cloudflare sends requests back through it. Containers reach each other by service name on the internal compose network.
- **HTTPS ends at Cloudflare.** Cloudflare handles the certificate. The tunnel talks plain HTTP to the containers. The API trusts `X-Forwarded-*` headers (`ASPNETCORE_FORWARDEDHEADERS_ENABLED` in the `Dockerfile`), so it knows the original request was HTTPS.
- **The API serves the React client**, so the app and the API share one hostname and no CORS is needed.
- **Data survives redeploys** in three volumes: `db-data` (Postgres), `uploads` (profile pictures), `grafana-data` (Grafana, Tempo, Loki, Prometheus).
- **Migrations** are applied by the API when it starts.

| Service   | Image                          | Purpose                                     |
|-----------|--------------------------------|---------------------------------------------|
| `db`      | `postgres:15-alpine`           | database; `api` waits until it is healthy   |
| `api`     | built from `Dockerfile`        | ASP.NET API + React client                  |
| `grafana` | `grafana/otel-lgtm`            | receives telemetry, Grafana UI with login   |
| `tunnel`  | `cloudflare/cloudflared`       | connects the domain to `api` and `grafana`  |

## Cloudflare setup (once)

1. The domain is added to Cloudflare (nameservers point to Cloudflare).
2. Zero Trust → Networks → Tunnels → **Create a tunnel** → type *Cloudflared*. Copy the token from the install command into `TUNNEL_TOKEN` in `deploy/.env`. Skip installing the connector: our `tunnel` container is the connector.
3. In the tunnel, add two **public hostnames**:
   - app domain (e.g. `lingora.live`) → `HTTP` → `api:8080`
   - Grafana (e.g. `grafana.lingora.live`) → `HTTP` → `grafana:3000`

## Server setup (once)

Needs Docker with the compose plugin, `git`, `curl` and `flock` (in `util-linux`).

```bash
sudo useradd -m -s /bin/bash deploy && sudo usermod -aG docker deploy
sudo git clone https://github.com/Averlingis/PSI1-projektas.git /opt/psi1
sudo chown -R deploy:deploy /opt/psi1
sudo -iu deploy
cd /opt/psi1
cp deploy/.env.example deploy/.env && nano deploy/.env   # fill in every value
docker compose -f deploy/docker-compose.prod.yml up -d --build
```

Check: the app opens on `https://lingora.live`, `https://lingora.live/health` returns `Healthy`, and Grafana asks for a login (`admin` / `GRAFANA_ADMIN_PASSWORD`). Traces are in Explore → Tempo, service `lingora-api`.

## Automatic updates

`auto-update.sh` runs every minute through a systemd timer:

1. `git fetch` and compare `origin/main` with the commit in `deploy/.deployed-commit`. Same → exit.
2. `git reset --hard origin/main`, then `docker compose ... up -d --build`. Compose builds first and only then replaces containers, so a failed build leaves the old version running (and the next run tries again).
3. `docker image prune -f` removes the old, now untagged images.
4. Polls `lingora.live/health` for up to 1 minute and logs whether the new version is healthy.

`flock` makes sure two runs never overlap, since a build can take longer than a minute.

Install the timer (paths and `User=` in the service assume `/opt/psi1` and user `deploy`):

```bash
sudo cp /opt/psi1/deploy/psi1-update.service /opt/psi1/deploy/psi1-update.timer /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now psi1-update.timer
```

Useful commands:

```bash
systemctl list-timers psi1-update.timer          # when it runs next
journalctl -u psi1-update.service -f             # deploy log
docker compose -f deploy/docker-compose.prod.yml ps
docker compose -f deploy/docker-compose.prod.yml logs -f api
```

## Team

The project is being developed by Software Systems Engineering students at Vilnius University:

* Edvinas Averlingis
* Gabija Janušauskaitė
* Edgar Dainarovič
* Artūras Sereika
