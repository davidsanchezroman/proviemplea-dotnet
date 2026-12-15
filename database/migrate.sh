#!/bin/bash
# Aplica en orden los scripts V<n>__*.sql que aún no figuran en dbo.__SchemaVersions.
set -euo pipefail

DB_HOST="${DB_HOST:-proviemplea-db}"
DB_NAME="${DB_NAME:-ProviEmpleaDB}"
DB_USER="${DB_USER:-sa}"
DB_PASSWORD="${DB_PASSWORD:-${MSSQL_SA_PASSWORD:?Definir DB_PASSWORD o MSSQL_SA_PASSWORD}}"
DB_CREATE_IF_MISSING="${DB_CREATE_IF_MISSING:-true}"
SQLCMD_TRUST_SERVER_CERTIFICATE="${SQLCMD_TRUST_SERVER_CERTIFICATE:-false}"

if [[ ! "$DB_NAME" =~ ^[A-Za-z0-9_]+$ ]]; then
  echo "DB_NAME solo puede contener letras ASCII, números y guion bajo." >&2
  exit 1
fi

if [[ "$DB_CREATE_IF_MISSING" != "true" && "$DB_CREATE_IF_MISSING" != "false" ]]; then
  echo "DB_CREATE_IF_MISSING debe ser true o false." >&2
  exit 1
fi

SQLCMD=(/opt/mssql-tools18/bin/sqlcmd -S "$DB_HOST" -U "$DB_USER" -P "$DB_PASSWORD" -b)
if [[ "$SQLCMD_TRUST_SERVER_CERTIFICATE" == "true" ]]; then
  SQLCMD+=(-C)
fi

q() { "${SQLCMD[@]}" -d "${1}" -h -1 -W -Q "SET NOCOUNT ON; ${2}"; }

# Azure SQL sin servidor tarda en reanudarse y rechaza las primeras conexiones.
base_inicial="$DB_NAME"
[[ "$DB_CREATE_IF_MISSING" == "true" ]] && base_inicial=master
for intento in $(seq 1 12); do
  if q "$base_inicial" "SELECT 1;" > /dev/null; then break; fi
  if [ "$intento" = 12 ]; then echo "No se pudo conectar a ${DB_HOST}." >&2; exit 1; fi
  echo "Base no disponible todavía (intento ${intento}/12); se reintenta en 10 s."
  sleep 10
done

if [[ "$DB_CREATE_IF_MISSING" == "true" ]]; then
  q master "IF DB_ID(N'${DB_NAME}') IS NULL CREATE DATABASE [${DB_NAME}];"
fi

q "$DB_NAME" "IF OBJECT_ID('dbo.__SchemaVersions','U') IS NULL
  CREATE TABLE dbo.__SchemaVersions (Version NVARCHAR(100) PRIMARY KEY, AplicadoEn DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());"

# Base creada antes de existir el control de versiones: registrar V1 como ya aplicado.
q "$DB_NAME" "IF NOT EXISTS (SELECT 1 FROM dbo.__SchemaVersions) AND OBJECT_ID('dbo.Regiones','U') IS NOT NULL
  INSERT dbo.__SchemaVersions(Version) VALUES ('V1__init_schema');"

# Los scripts se aplican siempre sobre DB_NAME. Azure SQL no admite cambiar de base con USE ni
# crearla dentro del script, así que esas líneas se omiten sin editar migraciones ya aplicadas.
preparar() {
  sed -E '/^USE [A-Za-z0-9_]+;[[:space:]]*$/d; /^IF NOT EXISTS \(SELECT name FROM sys\.databases/,/^GO[[:space:]]*$/d' "$1"
}

script_temporal="$(mktemp)"
trap 'rm -f "$script_temporal"' EXIT

applied=0
for file in $(ls /scripts/V*__*.sql | sort -V); do
  version=$(basename "$file" .sql)
  done_count=$(q "$DB_NAME" "SELECT COUNT(*) FROM dbo.__SchemaVersions WHERE Version = N'${version}';")
  if [ "$done_count" = "0" ]; then
    echo "Aplicando ${version}..."
    preparar "$file" > "$script_temporal"
    "${SQLCMD[@]}" -d "$DB_NAME" -i "$script_temporal"
    q "$DB_NAME" "INSERT dbo.__SchemaVersions(Version) VALUES (N'${version}');"
    applied=$((applied + 1))
  fi
done

# Cuenta de la API con permisos mínimos (opcional; requiere usuarios contenidos, como Azure SQL).
if [[ -n "${APP_DB_USER:-}" ]]; then
  if [[ ! "$APP_DB_USER" =~ ^[A-Za-z0-9_]+$ || ! "${APP_DB_PASSWORD:-}" =~ ^[A-Za-z0-9_.-]{16,}$ ]]; then
    echo "APP_DB_USER o APP_DB_PASSWORD inválidos (clave: 16 o más letras, números, punto, guion o guion bajo)." >&2
    exit 1
  fi
  q "$DB_NAME" "IF USER_ID(N'${APP_DB_USER}') IS NULL
      CREATE USER [${APP_DB_USER}] WITH PASSWORD = N'${APP_DB_PASSWORD}';
    ELSE
      ALTER USER [${APP_DB_USER}] WITH PASSWORD = N'${APP_DB_PASSWORD}';
    ALTER ROLE db_datareader ADD MEMBER [${APP_DB_USER}];
    ALTER ROLE db_datawriter ADD MEMBER [${APP_DB_USER}];"
  echo "Cuenta de la API lista: ${APP_DB_USER}"
fi

echo "Migraciones aplicadas en esta ejecución: ${applied}"
q "$DB_NAME" "SELECT Version + '  (' + CONVERT(varchar(19), AplicadoEn, 120) + ' UTC)' FROM dbo.__SchemaVersions ORDER BY AplicadoEn, Version;"
