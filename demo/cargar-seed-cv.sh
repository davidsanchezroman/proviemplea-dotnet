#!/bin/bash
set -euo pipefail

raiz="$(cd "$(dirname "$0")/.." && pwd)"
raiz_docker="$(cd "$raiz" && pwd -W 2>/dev/null || pwd)"
archivo_env="${SEED_ENV_FILE:-$raiz/.env}"

if [[ -f "$archivo_env" ]]; then
  set -a
  # El .env del proyecto sigue el formato compatible con shell usado por cargar-demo.sh.
  # shellcheck disable=SC1090
  . "$archivo_env"
  set +a
fi

: "${MSSQL_SA_PASSWORD:?Definir MSSQL_SA_PASSWORD en .env}"
: "${DEMO_SEED_PASSWORD:?Definir DEMO_SEED_PASSWORD al ejecutar el script}"
[[ "${DEMO_SEED_RESET:-}" == "SI" ]] || {
  echo "Este seed reemplaza los datos operativos de la BD local; confirme con DEMO_SEED_RESET=SI." >&2
  exit 1
}

backend="${SEED_BACKEND:-proviemplea-backend}"
docker inspect "$backend" >/dev/null 2>&1 || {
  echo "No se encontró $backend. Levante el stack antes del seed." >&2
  exit 1
}
[[ "$(docker inspect -f '{{.State.Running}}' "$backend")" == "true" ]] || {
  echo "$backend no está iniciado. Levante el stack antes del seed." >&2
  exit 1
}

red="$(docker inspect -f '{{range $nombre, $red := .NetworkSettings.Networks}}{{println $nombre}}{{end}}' "$backend" | head -n1 | tr -d '\r')"
[[ -n "$red" ]] || {
  echo "No se pudo identificar la red Docker de ProviEmplea." >&2
  exit 1
}

MSYS_NO_PATHCONV=1 docker run --rm --network "$red" \
  -v "${raiz_docker}:/src:ro" \
  -v proviemplea-nuget:/root/.nuget/packages \
  -e MSSQL_SA_PASSWORD \
  -e DEMO_SEED_PASSWORD \
  -e DEMO_SEED_RESET \
  -e DEMO_SEED_TALENTOS \
  -e DEMO_SEED_DB_HOST \
  -e ADMIN_EMAIL \
  -e ADMIN_PASSWORD \
  -e ADMIN_RUN \
  -e ADMIN_NOMBRE \
  mcr.microsoft.com/dotnet/sdk:8.0 \
  bash -euc 'mkdir -p /work && cp -r /src/backend /src/demo /work/ \
    && rm -rf /work/backend/bin /work/backend/obj /work/demo/Seed/bin /work/demo/Seed/obj \
    && cd /work \
    && dotnet run --project demo/Seed/ProviEmplea.DemoSeed.csproj --configuration Release'
