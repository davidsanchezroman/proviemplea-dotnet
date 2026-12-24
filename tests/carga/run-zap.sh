#!/bin/bash
# PB_19: escaneo OWASP ZAP. Pasivo (baseline) contra el frontend y activo (API scan con el OpenAPI
# de Swagger, autenticado como empresa) contra la API del stack aislado de carga, nunca contra la
# base de la demo. Requiere el stack de run-carga.sh arriba. Reportes en tests/carga/resultados/.
# Uso desde la raíz:  bash tests/carga/run-zap.sh   (FRONT=http://host.docker.internal:3000 por defecto)
# El escaneo activo ejerce cada endpoint con el token de EMPRESA, incluida la solicitud de
# anonimización: esa cuenta queda desactivada. Para repetir, usar otra (EMPRESA=rrhh02@empresa02.demo.invalid)
# o volver a sembrar con run-carga.sh.
set -uo pipefail
RAIZ="$(cd "$(dirname "$0")/../.." && pwd)"; cd "$RAIZ"
[ -f .env ] && { set -a; . ./.env; set +a; }
RESULTADOS="$(cd tests/carga && pwd -W 2>/dev/null || pwd)/resultados"; mkdir -p tests/carga/resultados
ZAP=ghcr.io/zaproxy/zaproxy:stable
CLAVE="${DEMO_SEED_PASSWORD:-CargaVitrina2026!}"

TOKEN=$(curl -s -X POST localhost:5100/api/auth/login -H 'Content-Type: application/json' \
  -d "{\"email\":\"${EMPRESA:-rrhh01@empresa01.demo.invalid}\",\"password\":\"$CLAVE\"}" | sed -n 's/.*"token":"\([^"]*\)".*/\1/p')
[ -n "$TOKEN" ] || { echo "No se pudo iniciar sesión en la API de carga (¿corrió run-carga.sh?)."; exit 1; }

echo "== ZAP baseline (pasivo) contra el frontend"
MSYS_NO_PATHCONV=1 docker run --rm -v "$RESULTADOS:/zap/wrk:rw" --add-host=host.docker.internal:host-gateway "$ZAP" \
  zap-baseline.py -t "${FRONT:-http://host.docker.internal:3000}" -r zap-front.html -w zap-front.md -I

echo "== ZAP API scan (activo) contra la API de carga"
MSYS_NO_PATHCONV=1 docker run --rm -v "$RESULTADOS:/zap/wrk:rw" --network proviemplea-carga_proviemplea-net \
  -e ZAP_AUTH_HEADER=Authorization -e ZAP_AUTH_HEADER_VALUE="Bearer $TOKEN" "$ZAP" \
  zap-api-scan.py -t http://proviemplea-carga-backend:8080/swagger/v1/swagger.json -f openapi \
  -r zap-api.html -w zap-api.md -I
