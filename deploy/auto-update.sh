#!/usr/bin/env bash
# Deploys new commits on main. Started every minute by psi1-update.timer.
#
# 1. fetch origin/main, stop if that commit is already deployed
# 2. reset the checkout to origin/main and rebuild/restart the stack
# 3. delete dangling images, so old builds don't fill the disk
# 4. wait up to 1 minute for <APP_URL>/health and report the result
set -euo pipefail

REPO_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
COMPOSE_FILE="deploy/docker-compose.prod.yml"
ENV_FILE="deploy/.env"
# commit of the last successful "docker compose up"; git-ignored, git reset keeps it
STATE_FILE="deploy/.deployed-commit"
LOCK_FILE="${LOCK_FILE:-/tmp/psi1-update.lock}"
HEALTH_TIMEOUT=60

log() { echo "[$(date '+%F %T')] $*"; } # YYYY-MM-DD HH:MM:SS + message

# Everything runs inside main(): bash reads a function completely before running it.
# "git reset" below replaces this file, and without the function bash could
# continue reading the new version from the middle.
main() {
    cd "$REPO_DIR"

    # a build can take longer than a minute, so a second run just exits
    exec 9>"$LOCK_FILE"
    if ! flock -n 9; then
        log "Another update is still running, skipping."
        exit 0
    fi

    if [[ ! -f "$ENV_FILE" ]]; then
        log "ERROR: $ENV_FILE is missing (copy deploy/.env.example)."
        exit 1
    fi
    # read APP_URL
    local app_url
    app_url="$(grep -E '^APP_URL=' "$ENV_FILE" | tail -n 1 | cut -d= -f2- | tr -d '"'"'" | sed 's:/*$::' || true)"
    if [[ -z "$app_url" ]]; then
        log "ERROR: APP_URL is not set in $ENV_FILE."
        exit 1
    fi

    git fetch --quiet origin main
    local latest deployed
    latest="$(git rev-parse origin/main)"
    deployed="$(cat "$STATE_FILE" 2>/dev/null || true)"

    if [[ "$latest" == "$deployed" ]]; then
        exit 0   # already running the latest commit; stay quiet so the journal stays readable
    fi

    log "New commit on main: ${deployed:0:7} -> ${latest:0:7} ($(git log -1 --format=%s "$latest"))"
    git reset --hard --quiet origin/main

    # if the build fails, set -e stops here: the old containers keep running
    # and the next run tries again
    docker compose -f "$COMPOSE_FILE" up -d --build
    echo "$latest" > "$STATE_FILE"

    docker image prune -f > /dev/null
    log "Removed dangling images."

    log "Waiting for $app_url/health ..."
    local deadline=$((SECONDS + HEALTH_TIMEOUT)) body
    while (( SECONDS < deadline )); do
        if body="$(curl -fsS --max-time 5 "$app_url/health" 2>/dev/null)" && [[ "$body" == "Healthy" ]]; then
            log "OK: ${latest:0:7} is deployed and healthy."
            exit 0
        fi
        sleep 3
    done

    log "WARNING: ${latest:0:7} is deployed but $app_url/health did not answer \"Healthy\" within ${HEALTH_TIMEOUT}s."
    log "Check: docker compose -f $COMPOSE_FILE logs --tail=100 api"
    exit 1
}

main "$@"; exit $?
