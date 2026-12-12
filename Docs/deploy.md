# Deployment guide

This file explains how our app gets from a merged pull request to a working website on the internet, and what to do when something breaks. It is written so that **anyone on the team can read it once and explain the whole deployment**, even without DevOps experience.

## Contents

0. [The short version](#0-the-short-version)
1. [The big picture](#1-the-big-picture)
2. [Words you need](#2-words-you-need)
3. [The pieces, one by one](#3-the-pieces-one-by-one)
   - 3.1 [The domain and the Cloudflare Tunnel](#31-the-domain-and-the-cloudflare-tunnel)
   - 3.2 [The Dockerfile: building one image](#32-the-dockerfile-building-one-image)
   - 3.3 [docker-compose.prod.yml: the four containers](#33-docker-composeprodyml-the-four-containers)
   - 3.4 [Secrets: deploy/.env](#34-secrets-deployenv)
   - 3.5 [Automatic updates: script, service and timer](#35-automatic-updates-script-service-and-timer)
   - 3.6 [Monitoring: Grafana and Discord alerts](#36-monitoring-grafana-and-discord-alerts)
4. [What happens after you merge a pull request](#4-what-happens-after-you-merge-a-pull-request)
5. [Setting up a new server from zero](#5-setting-up-a-new-server-from-zero)
6. [Everyday commands](#6-everyday-commands)
7. [When something is wrong](#7-when-something-is-wrong)
8. [Limits and risks we know about](#8-limits-and-risks-we-know-about)
9. [Practice: explain it yourself](#9-practice-explain-it-yourself)

---

## 0. The short version

- One Linux server runs **four Docker containers**: a database (`db`), our app (`api`, which serves both the website and the API), a monitoring tool (`grafana`) and a connector to Cloudflare (`tunnel`).
- The server has **no open ports**. Visitors reach us through **Cloudflare**, which sends their requests through a **tunnel** that our server opened outwards.
- Cloudflare gives us the domain name and the HTTPS padlock.
- **Every minute** the server asks GitHub: "is there a new commit on `main`?" If yes, it rebuilds and restarts the app by itself, then checks that `/health` answers `Healthy`.
- Passwords and keys live **only** in the file `deploy/.env` on the server. They are never in git.
- Grafana shows graphs, traces and logs. When something goes wrong, an alert is sent to a Discord channel.

---

## 1. The big picture

### 1.1 What happens when a visitor opens our website

```
   Visitor's browser
          |   https://lingora.live
          v
   +--------------+
   |  Cloudflare  |   knows our domain, gives HTTPS, forwards the request
   +------+-------+
          |   through the tunnel
          |   (the server connected OUT to Cloudflare, nobody connects IN)
 =========|============== our server: no ports are open ==============
          v
   +--------------+   http://api:8080   +-----------+   SQL   +----------+
   |    tunnel    | ------------------> |    api    | ------> |    db    |
   | (cloudflared)|                     | site + API|         | Postgres |
   +------+-------+                     +-----+-----+         +----------+
          |                                   |
          | http://grafana:3000               | traces, metrics, logs
          v                                   v
   +-----------------------------------------------+
   |  grafana  (dashboards, alerts) ---> Discord   |
   +-----------------------------------------------+
```

Two public addresses lead into the tunnel:

| Address | Goes to | What it is |
|---|---|---|
| the app domain (`https://lingora.live`) | `api:8080` | the website and the API |
| the Grafana domain (`https://grafana.lingora.live`) | `grafana:3000` | monitoring, behind a login |

### 1.2 What happens when we change the code

```
   developer merges a pull request into main on GitHub
                        |
                        |   (a minute or so later)
                        v
   systemd timer  --->  systemd service  --->  deploy/auto-update.sh
   (every minute)       (runs the script)
                                                   |
                                         is there a new commit?
                                          no  /          \  yes
                                         stop             \
                                      (stay quiet)         v
                                              download it, rebuild the app image,
                                              restart the containers that changed,
                                              clean old images, check /health
```

Nobody logs into the server to deploy. Merging into `main` **is** the deployment.

---

## 2. Words you need

| Word | Simple meaning |
|---|---|
| **Server** | A computer that is always on and connected to the internet. Ours runs Linux. |
| **Docker** | A tool that runs programs in isolated boxes, so a program always has everything it needs. |
| **Image** | The recipe plus ingredients of a box: a frozen copy of the program and everything it needs. |
| **Container** | A running box made from an image. Like a cake made from a recipe. |
| **Dockerfile** | The text file with the steps to build our app image. |
| **Docker Compose** | A tool that starts several containers together from one file (`docker-compose.prod.yml`). |
| **Service (in compose)** | One container definition in that file, for example `db` or `api`. Its name is also its **address** inside the private network, so the app reaches the database at the host name `db`. |
| **Volume** | A folder that Docker keeps outside the container, so data **survives** when the container is replaced. |
| **Port** | A numbered door of a computer. "Open port" means other computers can knock on that door. |
| **Environment variable** | A setting given to a program from outside, for example a password. |
| **Secret** | A value that must stay private: passwords, keys, tokens. |
| **DNS** | The internet's phone book: it turns `lingora.live` into an address. |
| **HTTPS** | Encrypted web traffic. The padlock in the browser. |
| **Cloudflare** | A company that runs our DNS, gives us HTTPS and protects the entrance to our site. |
| **Cloudflare Tunnel** | A private pipe from our server to Cloudflare. The server opens it **outwards**, so no door needs to be open on our side. |
| **Linux user, `docker` group** | `deploy` is the normal (not admin) Linux account that runs the updates. Being in the `docker` group lets it control Docker. |
| **systemd** | The part of Linux that starts and supervises programs. |
| **systemd service** | "Run this command" as a managed job. |
| **systemd timer** | "Start that job at these times", like an alarm clock. |
| **journal** | systemd's logbook. We read it with `journalctl`. |
| **Commit / `main`** | A saved version of the code / the branch that holds the version we release. |
| **Health check** | A small address (`/health`) that answers `Healthy` when the app is working. |
| **Telemetry / OTLP** | The app sends numbers (metrics), timelines of requests (traces) and log lines to Grafana. OTLP is the format. |
| **Grafana** | A website with graphs and search over that telemetry. The package we use also contains Prometheus (metrics), Tempo (traces) and Loki (logs). |
| **Webhook** | A secret web address. Whoever posts to it can write into a Discord channel. |

---

## 3. The pieces, one by one

Files that belong to the deployment:

| File | Job |
|---|---|
| `Dockerfile` | Builds the app image (website + API in one). |
| `.dockerignore` | Lists what Docker must **not** copy into the build (`bin`, `obj`, `node_modules`, `coverage`, ...). |
| `deploy/docker-compose.prod.yml` | Defines the four containers, their settings and volumes. |
| `deploy/.env.example` | Template that lists every secret and setting. |
| `deploy/.env` | The real values. **Only on the server, git-ignored.** |
| `deploy/auto-update.sh` | The script that checks for a new commit and deploys it. |
| `psi1-update.timer` | Starts the service every minute. |
| `psi1-update.service` | Runs the script once. |
| `deploy/.deployed-commit` | Written by the script: the commit that is deployed right now. Git-ignored. |
| `deploy/grafana/` | Dashboards (`dashboards/`, `dashboards.yml`) and alert rules with the Discord contact point (`alerting/`), loaded into Grafana when it starts. |

### 3.1 The domain and the Cloudflare Tunnel

**What it does.** It makes `https://<our domain>` reach our server **without** opening any port on the server.

**How a request travels.**

1. The visitor types our domain. DNS (managed by Cloudflare) sends them to Cloudflare.
2. Cloudflare ends the HTTPS connection (the padlock is Cloudflare's certificate).
3. Cloudflare passes the request into the **tunnel**. The `tunnel` container on our server (`cloudflared`) had already opened a connection **out** to Cloudflare, and that connection is the pipe.
4. `cloudflared` hands the request to the right container over the private Docker network, depending on the hostname:
   - the app domain goes to `http://api:8080`
   - the Grafana domain goes to `http://grafana:3000`
5. The answer travels back the same way.

**Why a tunnel and not an open port?**

- Nothing on the server can be reached directly from the internet. Attackers only meet Cloudflare.
- No certificates to install or renew on our server.
- Works even if the server sits behind a router we can't configure.

**HTTPS and the app.** Inside our network the app only sees plain HTTP on port 8080. Cloudflare adds headers saying "the visitor used HTTPS". The setting `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` (in the `Dockerfile`) makes the app trust those headers. This is safe **because** the app is reachable only through the tunnel.

**What is configured in the Cloudflare dashboard (not in git):**

- The domain is added to Cloudflare and its nameservers at the registrar point to Cloudflare. The domain must show **Active**.
- A tunnel exists. Its **token** is copied into `deploy/.env` as `TUNNEL_TOKEN`.
- The tunnel has two published hostnames (called "Public hostnames" or "Published application routes" in the dashboard; menu names change over time):
  - app domain -> service `http://api:8080`
  - Grafana domain -> service `http://grafana:3000`
- WebSockets are on (needed for real-time features such as multiplayer).

The names `api` and `grafana` in those addresses are the **service names from the compose file**. If a service is renamed there, the route in Cloudflare must be changed too, otherwise visitors get a `502` error.

### 3.2 The Dockerfile: building one image

The `Dockerfile` makes **one image** that contains both the website and the API. It has three stages. Only the last stage ends up in the final image; the first two are workshops that are thrown away.

| Stage | Base image | What happens |
|---|---|---|
| 1. `client-build` | `node` | Copies the package files, runs `npm ci` (install the exact dependency versions), copies the client code and runs `npm run build`. Result: plain HTML/CSS/JS files. |
| 2. `api-build` | .NET SDK | Copies the project file and runs `dotnet restore` (download packages), then copies the code and runs `dotnet publish` (compile). Result: a ready-to-run API. |
| 3. `final` | .NET ASP.NET runtime | A small image. Copies in the compiled API and puts the client build into the `wwwroot` folder. The API serves those files, so one program handles both the website and the API. |

Details that matter:

- **Package files are copied before the code.** Docker remembers finished steps. If only the code changed, the slow download of packages is reused from memory. That's why rebuilds are fast.
- **Port 8080.** The program listens on 8080 because a non-root user may not use ports below 1024. It's a port **inside** the container; nothing is published to the server.
- **Non-root user.** The container runs as the user `app` (the .NET image already has it), not as an administrator. If someone breaks into the app, they get less power.
- **Uploads folder.** Profile pictures are saved in `/app/uploads`, owned by `app`, and declared as a volume so compose can keep them safe (see 3.3).
- **`Uploads__Path=/app/uploads`** tells the app where that folder is.
- When the API starts it **applies the database migrations and fills in the starting quizzes**, so an empty database in a new container becomes usable by itself.

### 3.3 docker-compose.prod.yml: the four containers

Compose starts these four containers on one private network. They find each other by **service name**.

```
deploy/docker-compose.prod.yml
  db       PostgreSQL 15           volume: db-data
  api      built from Dockerfile   volume: uploads
  grafana  grafana/otel-lgtm       volume: grafana-data
  tunnel   cloudflare/cloudflared
```

**`db`: the database**
- Official PostgreSQL image, database name `psi1`.
- The password comes from `POSTGRES_PASSWORD` in `.env`. It is only used the **first** time the volume is created.
- Data is kept in the volume `db-data`, so replacing the container does not delete users and quizzes.
- A **health check** runs `pg_isready` every 5 seconds. Other services wait for it.

**`api`: website + API**
- `build` with `context: ..` and `dockerfile: Dockerfile` builds the image from the repository root (the compose file lives in `deploy/`, so `..` is the root).
- `depends_on: db: condition: service_healthy` means **wait until the database really answers** before starting the app. Without it the app could start too early and fail on its first database call.
- Settings it receives:
  - `ConnectionStrings__Default`: how to reach the database. The host name is `db`, the service name.
  - `Jwt__Key`: the secret that signs login tokens (from `.env`).
  - `Jwt__Issuer` / `Jwt__Audience`: names inside the login tokens, not secret.
  - `OTEL_EXPORTER_OTLP_ENDPOINT: http://grafana:4317`: where to send traces, metrics and logs.
  - `OTEL_METRIC_EXPORT_INTERVAL: 10000`: send metrics every 10 seconds, so graphs are almost live.
- Volume `uploads` keeps profile pictures.

**`grafana`: monitoring**
- Image `grafana/otel-lgtm`: Grafana plus the tools that store traces, logs and metrics, in one container.
- Settings: admin password, anonymous access **off** (a login is required), `GF_SERVER_ROOT_URL` so links in alert messages use the real address, and `DISCORD_WEBHOOK_URL` for alerts.
- Volume `grafana-data` keeps the history.
- Three read-only mounts load **our** dashboards and alert rules from `deploy/grafana/` when it starts (see 3.6).

**`tunnel`: the connection to Cloudflare**
- Runs `cloudflared` with `TUNNEL_TOKEN`. The token tells Cloudflare which tunnel this is.
- Starts after `api` and `grafana`.

**Rules that apply to every service**

- **No `ports:` anywhere.** No service is published on the server. The only way in is the tunnel.
- **`restart: unless-stopped`.** If a container crashes or the server reboots, Docker starts it again.
- **`${NAME:?message}`.** For every secret, compose **refuses to start** if the value is missing, and prints the message. There are no unsafe defaults.
- **Volumes** are the only places where data is kept:

| Volume | Holds | Lost if... |
|---|---|---|
| `db-data` | users, quizzes, scores | someone runs `docker compose down -v` or deletes the volume |
| `uploads` | profile pictures | same |
| `grafana-data` | graphs, traces, logs history | same |

**Where does compose read `.env` from?** Compose uses the folder of the compose file as its project folder, so with `-f deploy/docker-compose.prod.yml` it automatically reads `deploy/.env`.

### 3.4 Secrets: deploy/.env

`deploy/.env` holds every secret and every setting that differs per server. It exists **only on the server**, is listed in `.gitignore`, and must never be committed or pasted into chat or pull requests. The template is `deploy/.env.example`.

| Variable | What it is |
|---|---|
| `TUNNEL_TOKEN` | Identifies our tunnel to Cloudflare. Anyone with it can run our tunnel. |
| `POSTGRES_PASSWORD` | Database password. Only applied when the database volume is first created; changing it later also needs `ALTER USER` inside the database. |
| `JWT_KEY` | Signs login tokens. At least 32 random characters. Changing it logs everyone out. |
| `GRAFANA_ADMIN_PASSWORD` | Password of the Grafana user `admin`. |
| `APP_URL` | Public address of the app. The update script uses it to check `/health`. |
| `DISCORD_WEBHOOK_URL` | Secret address of the Discord channel for alerts. |
| `GRAFANA_URL` | Public address of Grafana, used in alert links. |

Make random values with `openssl rand -base64 48`.

### 3.5 Automatic updates: script, service and timer

Three small files work as a chain: **timer -> service -> script**.

**`psi1-update.timer`: the alarm clock**

| Line | Meaning |
|---|---|
| `OnCalendar=minutely` | Fire at second 00 of every minute. |
| `Unit=psi1-update.service` | The job to start when it fires. |
| `WantedBy=timers.target` | Start this timer automatically when the server boots. |

**`psi1-update.service`: the job**

| Line | Meaning |
|---|---|
| `Wants=network-online.target` | It would be good to have the network up first (soft wish). |
| `After=network-online.target docker.service` | Start only after the network and Docker (order). |
| `Requires=docker.service` | Docker **must** be running (hard dependency). |
| `Type=oneshot` | Run once and finish. While it runs, systemd counts it as "starting", so the timer will not start a second copy. |
| `User=deploy` | Run as the normal user `deploy`, who owns the checkout and is in the `docker` group. Not as root. |
| `WorkingDirectory=/opt/psi1` | The folder where the code is checked out. |
| `ExecStart=/opt/psi1/deploy/auto-update.sh` | The script to run. |
| `TimeoutStartSec=10min` | Give up if it runs longer than 10 minutes (a first build can take several). |

**`deploy/auto-update.sh`: what it does, step by step**

Every minute the script runs these steps. It stops at the first error (`set -euo pipefail`).

1. **Take the lock.** It uses `flock` on `/tmp/psi1-update.lock`. If another run is still going (a build can take longer than a minute), this run prints "Another update is still running" and exits.
2. **Check the settings file.** If `deploy/.env` is missing it stops with an error. It reads `APP_URL` from it (removing quotes and trailing slashes). No `APP_URL` is also an error.
3. **Look for news.** `git fetch origin main` downloads the newest state of `main`. It compares the newest commit with the one saved in `deploy/.deployed-commit`.
4. **Same commit? Exit quietly.** Nothing is printed, so the journal stays readable. This is what happens in almost every run.
5. **New commit? Deploy.** It prints `New commit on main: old -> new (commit message)` and runs `git reset --hard origin/main`, which makes the checkout exactly equal to `main`. Any manual edits in `/opt/psi1` are lost; the git-ignored files (`deploy/.env`, `deploy/.deployed-commit`) are kept.
6. **Rebuild and restart.** `docker compose -f deploy/docker-compose.prod.yml up -d --build` builds the new app image and recreates only the containers whose image or settings changed. If the build fails, the script stops here, the **old containers keep running**, and the next run tries again.
7. **Remember the commit.** Only after step 6 succeeded does it write the commit into `deploy/.deployed-commit`.
8. **Clean up.** `docker image prune -f` deletes old, unused images so the disk does not fill up.
9. **Check health.** For up to 60 seconds it asks `APP_URL/health` every 3 seconds. If the answer is exactly `Healthy`, it prints `OK: <commit> is deployed and healthy.` Otherwise it prints a warning with the command for looking at the logs, and ends with an error code, so the run shows as **failed** in systemd.

Two clever details in the script:

- **Everything is inside a function `main`, and the last line is `main "$@"; exit $?`.** Step 5 replaces the script file while it is running. Bash normally reads a script bit by bit, so it could continue in the middle of the **new** file. Reading the whole function first avoids that.
- **The health check uses the public address**, so it tests the whole chain: Cloudflare, tunnel, app and database.

### 3.6 Monitoring: Grafana and Discord alerts

- The app sends **traces** (the timeline of each request, including database queries), **metrics** (numbers over time, for example completed quizzes or active lobbies) and **logs** to Grafana over OTLP.
- Open Grafana at the Grafana domain and log in as `admin` with `GRAFANA_ADMIN_PASSWORD`. Anonymous access is off.
- **Dashboards** and **alert rules** are stored as files in `deploy/grafana/` and loaded automatically when the container starts, so they are reviewed in pull requests like code. The alert rules and the Discord **contact point** are in `deploy/grafana/alerting/`: open those files to see exactly which conditions raise an alert.
- When an alert fires, Grafana posts a message to the Discord channel behind `DISCORD_WEBHOOK_URL`, with a link that uses `GRAFANA_URL`.
- Telemetry and alerts help us **notice** problems. They do not fix anything by themselves.

---

## 4. What happens after you merge a pull request

| Time | What happens |
|---|---|
| 0:00 | A pull request is merged into `main` on GitHub. |
| within 1 minute | The timer starts the service, the script runs, `git fetch` finds a new commit. |
| +0 s | `git reset --hard origin/main`. |
| +1 to 5 min | `docker compose up -d --build` builds the new image (stage 1 client, stage 2 API, stage 3 runtime) and replaces the `api` container. `db`, `grafana` and `tunnel` stay as they are unless their settings changed. The site is unavailable for a few seconds while the new `api` starts. |
| on start | The new API applies database migrations and starts answering. |
| +up to 1 min | The script calls `/health` until it gets `Healthy`. |
| done | The journal says `OK: <commit> is deployed and healthy.` |

If one more commit arrives while a build is running, nothing breaks: the next run sees it and deploys the newest one.

---

## 5. Setting up a new server from zero

You need a Linux server with systemd, Docker with the compose plugin, `git` and `curl`, and a domain on Cloudflare. Do it in this order.

**A. In Cloudflare**

1. Add the domain and change its nameservers at the registrar to Cloudflare's two. Wait until it shows **Active**.
2. Create a tunnel (in the Zero Trust area, under Networks, Tunnels). Copy its **token**.
3. Add two published hostnames: app domain -> `http://api:8080` and Grafana domain -> `http://grafana:3000`. Check that WebSockets are on.

**B. On the server**

```bash
# 1. a normal user that may use Docker
sudo adduser --disabled-password --gecos "" deploy
sudo usermod -aG docker deploy

# 2. the code, owned by that user
sudo mkdir -p /opt/psi1
sudo chown deploy:deploy /opt/psi1
sudo -u deploy git clone https://github.com/Averlingis/PSI1-projektas.git /opt/psi1
# (a private repository needs a read-only deploy key instead)

# 3. the secrets
cd /opt/psi1
sudo -u deploy cp deploy/.env.example deploy/.env
sudo -u deploy nano deploy/.env        # fill in every value, see section 3.4
sudo -u deploy chmod 600 deploy/.env   # only the owner may read it

# 4. start everything once by hand and look at it
sudo -u deploy docker compose -f deploy/docker-compose.prod.yml up -d --build
sudo -u deploy docker compose -f deploy/docker-compose.prod.yml ps

# 5. switch on the automatic updates
sudo -u deploy chmod +x deploy/auto-update.sh
sudo cp deploy/psi1-update.service deploy/psi1-update.timer /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now psi1-update.timer
```

The two `psi1-update.*` files must be copied from wherever they are stored in the repository . The service expects the checkout in `/opt/psi1` and the user `deploy`.

**C. Check that it works**

```bash
systemctl list-timers psi1-update.timer           # next run time
journalctl -u psi1-update.service -n 30 --no-pager  # what the script printed
curl https://<app domain>/health                  # should print: Healthy
```

Then open the app domain in a browser, register a user and play a quiz, and open the Grafana domain and log in.

The first timer run has no saved commit, so it deploys once more. That is harmless and it creates `deploy/.deployed-commit`.

---

## 6. Everyday commands

Run these on the server, in `/opt/psi1`. Replace `COMPOSE` with `docker compose -f deploy/docker-compose.prod.yml`.

| I want to... | Command |
|---|---|
| See which containers run | `COMPOSE ps` |
| Read the app's logs | `COMPOSE logs --tail=100 api` |
| Follow the logs live | `COMPOSE logs -f api` |
| See what the update script did | `journalctl -u psi1-update.service -n 50 --no-pager` |
| Watch the next update live | `journalctl -u psi1-update.service -f` |
| See which commit is deployed | `cat deploy/.deployed-commit` |
| Deploy right now, without waiting | `sudo systemctl start psi1-update.service` |
| **Pause** automatic updates | `sudo systemctl stop psi1-update.timer` |
| Resume automatic updates | `sudo systemctl start psi1-update.timer` |
| Restart only the app | `COMPOSE restart api` |
| Make a manual database backup | `COMPOSE exec -T db pg_dump -U postgres psi1 > backup.sql` |

**Rolling back a bad release.** The safe way is in git: `git revert <bad commit>` and merge it into `main`. The server deploys the revert like any other commit.

**Careful with manual fixes on the server.** The timer keeps resetting the checkout to `main` every time `main` changes. If you must fix something by hand, first **stop the timer** (`sudo systemctl stop psi1-update.timer`), and start it again when you are done.

**Never run `docker compose down -v`** on the server. The `-v` deletes the volumes, which means the database, the uploaded pictures and the Grafana history.

---

## 7. When something is wrong

| What you see | Likely cause | What to do |
|---|---|---|
| The site shows a Cloudflare error `1033` | The `tunnel` container is not connected | `COMPOSE ps`, then `COMPOSE logs --tail=50 tunnel`. Check `TUNNEL_TOKEN`. |
| The site shows `502 Bad Gateway` | The tunnel works but cannot reach `api`, or the hostname route points to a wrong service address | Check that `api` is running (`COMPOSE ps`, `COMPOSE logs api`). In Cloudflare the route must be `http://api:8080`. |
| "Server not found" in the browser | DNS: the domain is not Active in Cloudflare or has no record | Check the domain status and the DNS records in Cloudflare. |
| Grafana does not open | The Grafana route is missing or `grafana` is down | Check the route `http://grafana:3000` and `COMPOSE logs grafana`. |
| `docker compose` says `set X in deploy/.env` | A required secret is empty | Fill it in `deploy/.env`. |
| Update journal says `ERROR: deploy/.env is missing` or `APP_URL is not set` | Missing settings file or value | Create the file or add `APP_URL`. |
| Journal says `Another update is still running, skipping.` repeatedly | A build is slow or stuck | Wait. If it lasts more than 10 minutes systemd stops it. |
| Journal says `... deployed but /health did not answer "Healthy"` | The new version started badly, or Cloudflare or the tunnel is down | Read `COMPOSE logs --tail=100 api`. If the new commit is broken, revert it in git. Note: the commit is already marked as deployed, so the script will **not** retry it by itself. |
| Build fails (error in the journal) | The code does not compile, or `npm ci` or `dotnet restore` failed | Read the error, fix it in git. The old version keeps running meanwhile. |
| Everyone was logged out | `JWT_KEY` was changed | Expected; users log in again. |
| App cannot connect to the database | `db` is not healthy, or the database password was changed after the volume was created | `COMPOSE logs db`. A changed `POSTGRES_PASSWORD` does not change an existing database. |

---

## 8. Limits and risks we know about

Knowing the weak points is part of understanding the system.

- **The server deploys whatever is on `main`.** The script does not wait for tests to pass. Protect `main` on GitHub (pull requests required, tests required) so that only tested code gets there.
- **A bad release is not rolled back automatically.** The old container is replaced before the health check runs. If the new version is broken, the fix is a revert commit. A commit that fails the health check is not retried, because it is already saved as deployed.
- **No automatic backups.** The database and uploads live in Docker volumes on one disk. The manual `pg_dump` command above is the only backup unless the team adds one.
- **One server, one copy of the app.** If the server is down, so is the site. Some features keep their state in the app's memory (for example multiplayer lobbies), so a restart or deploy clears them.
- **Some images are not pinned to a version** (`grafana/otel-lgtm` has no tag, `cloudflared` uses `latest`). A new version can be picked up unexpectedly when the image is downloaded again. Docker normally also keeps using the base images it already downloaded when it rebuilds, so those do not update on their own either.
- **The `deploy` user can control Docker**, which is nearly the same as having administrator power on the server. Protect that account and the server's login (SSH keys, no shared passwords).

---

## 9. Practice: explain it yourself

### The two-minute explanation

> Our app runs on one Linux server as four Docker containers: the database, the app (which serves both the website and the API), Grafana for monitoring, and a Cloudflare tunnel. The server has no open ports. Visitors go to our domain at Cloudflare, which gives us DNS and HTTPS and passes the request through a tunnel that our server opened outwards to the app container.
>
> The app image is built by a three-stage Dockerfile: build the React client, publish the .NET API, and run the API with the client files inside it. A compose file starts all four containers with volumes for the data, and secrets come from a `.env` file that exists only on the server.
>
> Deployment is automatic. A systemd timer starts a script every minute. The script fetches `main`, and if there is a new commit it resets the checkout, rebuilds and restarts the containers, cleans old images, and checks that `/health` says `Healthy`. So merging a pull request into `main` is the deployment. Grafana shows traces, metrics and logs, and alerts go to Discord.

### Questions every team member should be able to answer

1. What is running on the server, and what does each container do?
2. Why does the server have no open ports? How do visitors still reach it?
3. What does Cloudflare do for us? What is a tunnel?
4. What are the three stages of the Dockerfile, and why is the client build copied into `wwwroot`?
5. What is a volume? Which data would we lose without one?
6. Why does `api` wait for `db` to be healthy?
7. Where are the passwords stored? Why are they not in git?
8. What happens, step by step, in the minute after a pull request is merged?
9. What does the timer do, and what does the service do? Why `Type=oneshot`?
10. What happens if the new version fails to build? What if it builds but `/health` fails?
11. How would you roll back a bad release? Why must you stop the timer before fixing something by hand?
12. How do we know when the site has a problem?
