#!/bin/bash
# Ejecuta las pruebas E2E (Playwright + Chromium) contra el stack local.
# Uso desde la raíz del repo, en Git Bash:  bash e2e/run-e2e.sh [args de playwright]
# Requisitos: Node 22, stack arriba (docker compose up -d) y datos de demo.
set -euo pipefail

cd "$(dirname "$0")"

if ! curl -sf localhost:5000/api/health >/dev/null; then
  echo "La API no responde en localhost:5000. Levanta el stack: docker compose up -d --build" >&2
  exit 1
fi

# Carga los datos de demo si falta la empresa aprobada (el script es idempotente).
codigo=$(curl -s -o /dev/null -w '%{http_code}' -X POST localhost:5000/api/auth/login \
  -H 'Content-Type: application/json' -d '{"email":"rrhh@andesdemo.cl","password":"Demo2026!"}')
if [ "$codigo" = "401" ]; then
  echo "Cargando datos de demo..."
  (cd .. && bash demo/cargar-demo.sh >/dev/null)
fi
# Ese login de comprobación consume un intento del límite (10/min por IP).

npm ci --no-audit --no-fund --silent
npx playwright install chromium >/dev/null
npx playwright test "$@"
echo "Reporte HTML: e2e/playwright-report/index.html (npx playwright show-report desde e2e/)"
