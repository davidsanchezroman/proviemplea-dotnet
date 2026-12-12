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

if [[ "$DB_CREATE_IF_MISSING" == "true" ]]; then
  q master "IF DB_ID(N'${DB_NAME}') IS NULL CREATE DATABASE [${DB_NAME}];"
fi

q "$DB_NAME" "IF OBJECT_ID('dbo.__SchemaVersions','U') IS NULL
  CREATE TABLE dbo.__SchemaVersions (Version NVARCHAR(100) PRIMARY KEY, AplicadoEn DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());"

# Base creada antes de existir el control de versiones: registrar V1 como ya aplicado.
q "$DB_NAME" "IF NOT EXISTS (SELECT 1 FROM dbo.__SchemaVersions) AND OBJECT_ID('dbo.Regiones','U') IS NOT NULL
  INSERT dbo.__SchemaVersions(Version) VALUES ('V1__init_schema');"

applied=0
for file in $(ls /scripts/V*__*.sql | sort -V); do
  version=$(basename "$file" .sql)
  done_count=$(q "$DB_NAME" "SELECT COUNT(*) FROM dbo.__SchemaVersions WHERE Version = N'${version}';")
  if [ "$done_count" = "0" ]; then
    echo "Aplicando ${version}..."
    "${SQLCMD[@]}" -i "$file"
    q "$DB_NAME" "INSERT dbo.__SchemaVersions(Version) VALUES (N'${version}');"
    applied=$((applied + 1))
  fi
done

echo "Migraciones aplicadas en esta ejecución: ${applied}"
q "$DB_NAME" "SELECT Version + '  (' + CONVERT(varchar(19), AplicadoEn, 120) + ' UTC)' FROM dbo.__SchemaVersions ORDER BY AplicadoEn, Version;"
