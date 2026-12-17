#!/usr/bin/env bash
# Stores the Postgres and RabbitMQ passwords from docker/.env as user secrets for every service,
# for running the services with `dotnet run`. Run from the repo root: bash backend/set-dev-secrets.sh
set -euo pipefail
cd "$(dirname "$0")/.."

[ -f docker/.env ] || { echo "docker/.env not found. Run: cp docker/.env.example docker/.env and set the passwords." >&2; exit 1; }
# shellcheck disable=SC1091
set -a; . docker/.env; set +a
: "${POSTGRES_PASSWORD:?POSTGRES_PASSWORD is not set in docker/.env}"
: "${RABBITMQ_PASSWORD:?RABBITMQ_PASSWORD is not set in docker/.env}"

pg() { echo "Host=localhost;Port=5432;Database=$1;Username=incidentagent;Password=$POSTGRES_PASSWORD"; }
secret() { dotnet user-secrets set "$2" "$3" --project "$1" > /dev/null; }

INCIDENTS=backend/Services/Incidents/IncidentAgent.Incidents.Api
CATALOG=backend/Services/Catalog/IncidentAgent.Catalog.Api
USERS=backend/Services/Users/IncidentAgent.Users.Api
NOTIFICATIONS=backend/Services/Notifications/IncidentAgent.Notifications

secret "$INCIDENTS" ConnectionStrings:Postgres "$(pg incidentagent_incidents)"
secret "$INCIDENTS" RabbitMq:Password "$RABBITMQ_PASSWORD"
secret "$CATALOG" ConnectionStrings:Postgres "$(pg incidentagent_catalog)"
secret "$USERS" ConnectionStrings:Postgres "$(pg incidentagent_users)"
secret "$NOTIFICATIONS" RabbitMq:Password "$RABBITMQ_PASSWORD"

echo "User secrets set for Incidents, Catalog, Users and Notifications."
