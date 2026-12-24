#!/bin/bash
# Ejecuta database/tests/[0-9]*.sql contra ProviEmpleaDB.
# Uso desde la raíz del repo (con el stack arriba):
#   docker compose run --rm --no-deps --entrypoint /bin/bash db-init /scripts/tests/run-tests.sh
# Sale con código 1 si un script falla o si alguna violación fue ACEPTADA.
set -uo pipefail

SQLCMD=(/opt/mssql-tools18/bin/sqlcmd -S "${DB_HOST:-proviemplea-db}" -U "${DB_USER:-sa}" -P "${DB_PASSWORD:-${MSSQL_SA_PASSWORD:?Definir DB_PASSWORD o MSSQL_SA_PASSWORD}}" -C -I -b -W -s "|")
fail=0

for file in $(ls /scripts/tests/[0-9]*.sql | sort -V); do
  name=$(basename "$file")
  echo "===== ${name}"
  if ! output=$("${SQLCMD[@]}" -i "$file" 2>&1); then
    echo "$output"
    echo "FALLO: ${name} terminó con error"
    fail=1
    continue
  fi
  echo "$output" | grep -v "Changed database context"
  # En cualquier posición: sqlcmd a veces antepone texto del script a un mensaje
  # ("SET @1ACEPTADO ..."), y buscar solo "^ACEPTADO" dejaría pasar el fallo.
  if echo "$output" | grep -q "ACEPTADO"; then
    echo "FALLO: ${name} aceptó datos que debían rechazarse"
    fail=1
  fi
  if echo "$output" | grep -qE ".(OK  |RECHAZADO )"; then
    echo "FALLO: ${name} produjo salida corrupta (texto antes de OK/RECHAZADO); revisar mensajes largos"
    echo "$output" | grep -E ".(OK  |RECHAZADO )"
    fail=1
  fi
done

if [ "$fail" -eq 0 ]; then echo "RESULTADO: OK"; else echo "RESULTADO: FALLO"; fi
exit "$fail"
