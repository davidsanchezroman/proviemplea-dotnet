#!/bin/bash
# PB_19 (RNF_02): levanta el stack aislado de carga, siembra TALENTOS perfiles y corre k6
# (50 usuarios, p95 < 1,2 s). Informa además cuántas filas de auditoría escribe cada búsqueda (BL-47).
# Uso desde la raíz:  bash tests/carga/run-carga.sh
#   TALENTOS=5000 (por defecto) · SIN_SEED=1 reutiliza los datos · DURACION=2m · BAJAR=SI borra el stack al final
# No toca la base de la demo: project, contenedores, volúmenes y puertos propios (compose.carga.yml).
set -euo pipefail
RAIZ="$(cd "$(dirname "$0")/../.." && pwd)"; cd "$RAIZ"
[ -f .env ] && { set -a; . ./.env; set +a; }
: "${MSSQL_SA_PASSWORD:?Definir MSSQL_SA_PASSWORD en .env}"
export DEMO_SEED_PASSWORD="${DEMO_SEED_PASSWORD:-CargaVitrina2026!}"
RESULTADOS="$RAIZ/tests/carga/resultados"; mkdir -p "$RESULTADOS"
COMPOSE=(docker compose -p proviemplea-carga -f docker-compose.yml -f tests/carga/compose.carga.yml)
RED=proviemplea-carga_proviemplea-net
sql() { MSYS_NO_PATHCONV=1 docker exec proviemplea-carga-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa \
  -P "$MSSQL_SA_PASSWORD" -C -h -1 -W -Q "SET NOCOUNT ON; $1" | tr -d '\r'; }

echo "== Stack aislado (API en localhost:5100)"
"${COMPOSE[@]}" up -d --build sqlserver db-init backend || {
  # El volumen guarda la clave SA con que se creó: tras rotarla en .env, la base no acepta la nueva (BL-105).
  echo "La base de carga no arrancó. Si se rotó MSSQL_SA_PASSWORD, recrea el volumen (datos desechables):"
  echo "  docker compose -p proviemplea-carga -f docker-compose.yml -f tests/carga/compose.carga.yml down -v"
  exit 1; }
for _ in $(seq 60); do curl -sf localhost:5100/api/health > /dev/null && break; sleep 3; done
curl -sf localhost:5100/api/health > /dev/null || { echo "La API de carga no respondió."; exit 1; }

if [ -z "${SIN_SEED:-}" ]; then
  echo "== Seed de ${TALENTOS:=5000} perfiles (base de carga, desechable)"
  # ponytail: el seed escribe directo en la BD (incluidos los consentimientos) porque el límite de
  # 10 logins/min hace inviable cargar 5.000 vecinos por la API. Válido solo en esta base desechable.
  SEED_BACKEND=proviemplea-carga-backend DEMO_SEED_DB_HOST=proviemplea-carga-db \
    DEMO_SEED_TALENTOS="$TALENTOS" DEMO_SEED_RESET=SI bash demo/cargar-seed-cv.sh | tail -n 3
fi
echo "  perfiles en la vitrina: $(sql 'SELECT COUNT(*) FROM ProviEmpleaDB.dbo.vw_cv_ciego')"

AUDITORIA_ANTES=$(sql 'SELECT COUNT(*) FROM ProviEmpleaDB.dbo.AuditoriaAccesoDatos')
echo "== k6: 50 usuarios durante ${DURACION:-2m}"
set +e
MSYS_NO_PATHCONV=1 docker run --rm --network "$RED" -v "$(cd tests/carga && pwd -W 2>/dev/null || pwd):/carga" \
  -e API=http://proviemplea-carga-backend:8080 -e EMAIL=rrhh01@empresa01.demo.invalid -e CLAVE="$DEMO_SEED_PASSWORD" \
  -e DURACION="${DURACION:-2m}" grafana/k6 run --summary-export /carga/resultados/k6-resumen.json /carga/vitrina.k6.js \
  | tee "$RESULTADOS/k6-salida.txt"
ESTADO=${PIPESTATUS[0]}
set -e

AUDITORIA=$(( $(sql 'SELECT COUNT(*) FROM ProviEmpleaDB.dbo.AuditoriaAccesoDatos') - AUDITORIA_ANTES ))
PETICIONES=$(tr -d '[:space:]' < "$RESULTADOS/k6-resumen.json" | grep -o '"http_reqs":{"count":[0-9]*' | grep -o '[0-9]*$')
echo "== Auditoría (BL-47): $AUDITORIA filas nuevas para ${PETICIONES:-?} peticiones" | tee -a "$RESULTADOS/k6-salida.txt"

[ "${BAJAR:-}" = SI ] && "${COMPOSE[@]}" down -v
exit "$ESTADO"
