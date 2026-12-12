#!/bin/bash
# Despliegue del piloto en Azure, paso a paso. Uso desde la raíz del repo, en Git Bash:
#   bash infra/desplegar.sh comprobar      # cuenta, herramientas y secretos; no crea nada
#   bash infra/desplegar.sh simular        # muestra qué crearía "base" (solo crea el grupo, sin costo)
#   bash infra/desplegar.sh base           # registro, base de datos, archivos y entorno
#   bash infra/desplegar.sh migrar         # aplica database/V*.sql y crea la cuenta de la API
#   bash infra/desplegar.sh apps           # construye, publica y despliega API y web
#   bash infra/desplegar.sh borrar         # elimina el grupo completo (pide escribir su nombre)
# Los secretos se generan una vez en infra/secretos.env, que git ignora. No compartir ese archivo.
set -euo pipefail
cd "$(dirname "$0")/.."

GRUPO="${GRUPO:-rg-proviemplea-piloto}"
REGION="${REGION:-southafricanorth}"
SECRETOS=infra/secretos.env
export MSYS_NO_PATHCONV=1   # Git Bash convertiría los ids de Azure ("/subscriptions/...") en rutas

falla() { echo "ERROR: $*" >&2; exit 1; }
confirmar() { read -r -p "$1 (escribir SI): " r; [ "$r" = SI ] || falla "Cancelado."; }

cuenta() {
  command -v az > /dev/null || falla "Falta Azure CLI: winget install Microsoft.AzureCLI (y abrir otra terminal)."
  az account show --query '{suscripcion:name, estado:state}' -o tsv 2> /dev/null || falla "Inicia sesión con: az login"
}

secretos() {
  if [ ! -f "$SECRETOS" ]; then
    git check-ignore -q "$SECRETOS" || falla "$SECRETOS no está ignorado por git."
    clave() { printf 'Pe1-%s' "$(openssl rand -hex 20)"; }   # cumple la complejidad de Azure SQL
    ( umask 077; cat > "$SECRETOS" <<FIN
SQL_ADMIN_PASSWORD=$(clave)
APP_DB_USER=proviemplea_app
APP_DB_PASSWORD=$(clave)
JWT_KEY=$(openssl rand -hex 48)
# Primer administrador OMIL: completar correo y RUN. Tras el primer ingreso, vaciar los tres y repetir "apps".
ADMIN_EMAIL=
ADMIN_PASSWORD=$(clave)
ADMIN_RUN=
FIN
    )
    echo "Creado $SECRETOS."
  fi
  set -a; . "./$SECRETOS"; set +a
}

salida() { az deployment group show -g "$GRUPO" -n base --query "properties.outputs.$1.value" -o tsv | tr -d '\r'; }

case "${1:-}" in
  comprobar)
    cuenta; secretos
    docker info > /dev/null 2>&1 || falla "Docker Desktop no está iniciado."
    for p in Microsoft.App Microsoft.ContainerRegistry Microsoft.Sql Microsoft.Storage Microsoft.OperationalInsights Microsoft.ManagedIdentity; do
      echo "$p: $(az provider show -n "$p" --query registrationState -o tsv)"
    done
    [ -n "$ADMIN_EMAIL" ] && [ -n "$ADMIN_RUN" ] || echo "Pendiente: ADMIN_EMAIL y ADMIN_RUN en $SECRETOS"
    ;;
  simular)
    cuenta; secretos
    az group create -n "$GRUPO" -l "$REGION" --tags proyecto=proviemplea entorno=piloto -o none
    az deployment group what-if -g "$GRUPO" -p infra/base.bicepparam
    ;;
  base)
    cuenta; secretos
    confirmar "Se crearán recursos en $GRUPO ($REGION)"
    az group create -n "$GRUPO" -l "$REGION" --tags proyecto=proviemplea entorno=piloto -o none
    for p in Microsoft.App Microsoft.ContainerRegistry Microsoft.Sql Microsoft.Storage Microsoft.OperationalInsights Microsoft.ManagedIdentity; do
      az provider register -n "$p" --wait -o none
    done
    az deployment group create -g "$GRUPO" -n base -p infra/base.bicepparam --query 'properties.outputs' -o json
    ;;
  migrar)
    cuenta; secretos
    servidor="$(salida sqlServidorNombre)"; [ -n "$servidor" ] || falla "Primero ejecuta el paso base."
    docker build -q -t proviemplea-db database > /dev/null
    ip="$(curl -sf https://api.ipify.org)" || falla "No se pudo obtener la IP pública."
    regla() { az sql server firewall-rule "$1" -g "$GRUPO" -s "$servidor" -n MigracionTemporal "${@:2}" -o none; }
    trap 'regla delete || echo "AVISO: borrar a mano la regla MigracionTemporal de $servidor" >&2' EXIT
    regla create --start-ip-address "$ip" --end-ip-address "$ip"
    DB_HOST="$(salida sqlServidor)" DB_NAME=ProviEmpleaDB DB_USER=proviemplea_admin DB_PASSWORD="$SQL_ADMIN_PASSWORD" \
      DB_CREATE_IF_MISSING=false docker run --rm -e DB_HOST -e DB_NAME -e DB_USER -e DB_PASSWORD \
      -e DB_CREATE_IF_MISSING -e APP_DB_USER -e APP_DB_PASSWORD proviemplea-db
    ;;
  apps)
    cuenta; secretos
    [ -z "$(git status --porcelain --untracked-files=no -- backend frontend infra)" ] || falla "Hay cambios sin commit en backend, frontend o infra."
    if [ -n "$ADMIN_EMAIL" ] && [ -z "$ADMIN_RUN" ]; then falla "Falta ADMIN_RUN en $SECRETOS."; fi
    registro="$(salida registroServidor)"; api="https://$(salida apiDominio)"
    VERSION="$(git rev-parse --short HEAD)"; export VERSION
    # El contexto sale del commit, no de la carpeta: los archivos sin versionar nunca se publican.
    fuente() { git -c core.autocrlf=false archive "HEAD:$1"; }
    fuente backend | docker build -t "$registro/proviemplea-api:$VERSION" -
    fuente frontend | docker build -t "$registro/proviemplea-web:$VERSION" --build-arg VITE_API_URL="$api/api" -
    az acr login -n "$(salida registroNombre)"
    docker push "$registro/proviemplea-api:$VERSION"
    docker push "$registro/proviemplea-web:$VERSION"
    az deployment group create -g "$GRUPO" -n apps -p infra/apps.bicepparam --query 'properties.outputs' -o json
    echo "Comprobando la API (el primer inicio puede tardar cerca de un minuto)..."
    curl -sf --retry 10 --retry-delay 10 --retry-all-errors "$api/api/health"; echo
    ;;
  borrar)
    cuenta
    read -r -p "Se eliminarán TODOS los recursos y datos. Escribe el nombre del grupo: " r
    [ "$r" = "$GRUPO" ] || falla "Cancelado."
    az group delete -n "$GRUPO" --yes
    ;;
  *) sed -n '2,10p' "$0"; exit 1 ;;
esac
