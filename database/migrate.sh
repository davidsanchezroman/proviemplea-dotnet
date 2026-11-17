#!/bin/bash
# Aplica en orden los scripts V<n>__*.sql que aún no figuran en dbo.__SchemaVersions.
set -euo pipefail

SQLCMD=(/opt/mssql-tools18/bin/sqlcmd -S "${DB_HOST:-proviemplea-db}" -U sa -P "$MSSQL_SA_PASSWORD" -C -b)
q() { "${SQLCMD[@]}" -d "${1}" -h -1 -W -Q "SET NOCOUNT ON; ${2}"; }

q master "IF DB_ID('ProviEmpleaDB') IS NULL CREATE DATABASE ProviEmpleaDB;"
q ProviEmpleaDB "IF OBJECT_ID('dbo.__SchemaVersions','U') IS NULL
  CREATE TABLE dbo.__SchemaVersions (Version NVARCHAR(100) PRIMARY KEY, AplicadoEn DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());"

# Base creada antes de existir el control de versiones: registrar V1 como ya aplicado.
q ProviEmpleaDB "IF NOT EXISTS (SELECT 1 FROM dbo.__SchemaVersions) AND OBJECT_ID('dbo.Regiones','U') IS NOT NULL
  INSERT dbo.__SchemaVersions(Version) VALUES ('V1__init_schema');"

applied=0
for file in $(ls /scripts/V*__*.sql | sort -V); do
  version=$(basename "$file" .sql)
  done_count=$(q ProviEmpleaDB "SELECT COUNT(*) FROM dbo.__SchemaVersions WHERE Version = N'${version}';")
  if [ "$done_count" = "0" ]; then
    echo "Aplicando ${version}..."
    "${SQLCMD[@]}" -i "$file"
    q ProviEmpleaDB "INSERT dbo.__SchemaVersions(Version) VALUES (N'${version}');"
    applied=$((applied + 1))
  fi
done

echo "Migraciones aplicadas en esta ejecución: ${applied}"
q ProviEmpleaDB "SELECT Version + '  (' + CONVERT(varchar(19), AplicadoEn, 120) + ' UTC)' FROM dbo.__SchemaVersions ORDER BY AplicadoEn, Version;"
