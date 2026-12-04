#!/bin/bash
# Quita de la BD local los datos que dejan las pruebas E2E antes de una demo (BL-67, BL-75):
# vecinos @e2e.invalid (ya rechazados), sus perfiles, solicitudes de talento con su historial,
# consentimientos, validaciones y auditoría. No toca datos demo, los vecinos 26/27 ni Andes SpA.
# Solo vecinos: las empresas de prueba (rrhh@empresa*.invalid, E2E-40/41) no aparecen en la demo.
#
# Uso desde la raíz del repo:
#   bash demo/limpiar-e2e.sh            # solo cuenta lo que se borraría
#   bash demo/limpiar-e2e.sh --aplicar  # borra todo en una transacción
#
# ponytail: SQL directo porque la API no permite borrar usuarios con solicitudes (FK NO ACTION).
# Los PDF de comprobante quedan huérfanos en el volumen comprobantes_data (inofensivos).
# Las E2E vuelven a crear estos datos: correr al final, justo antes de la demo.
set -euo pipefail

FILTRO="
SET NOCOUNT ON; SET XACT_ABORT ON;
DECLARE @u TABLE (Id INT PRIMARY KEY);
INSERT @u SELECT Id FROM dbo.Usuarios WHERE Email LIKE '%@e2e.invalid' AND TipoUsuario = 'Vecino';
DECLARE @p TABLE (Id INT PRIMARY KEY, Codigo VARCHAR(10));
INSERT @p SELECT Id, 'TAL-' + RIGHT('000000' + CAST(Id AS VARCHAR(10)), 6)
  FROM dbo.PerfilesLaborales WHERE UsuarioId IN (SELECT Id FROM @u);
DECLARE @s TABLE (Id INT PRIMARY KEY, IdTexto VARCHAR(20));
INSERT @s SELECT Id, CAST(Id AS VARCHAR(20)) FROM dbo.SolicitudesTalento WHERE PerfilLaboralId IN (SELECT Id FROM @p);
"

CONTEO="
SELECT 'Vecinos @e2e.invalid' AS Dato, COUNT(*) AS Filas FROM @u
UNION ALL SELECT 'Solicitudes de talento', COUNT(*) FROM @s
UNION ALL SELECT '  de ellas Contratado', COUNT(*) FROM dbo.SolicitudesTalento WHERE Id IN (SELECT Id FROM @s) AND Estado = 'Contratado'
UNION ALL SELECT 'Historial de etapas', COUNT(*) FROM dbo.HistorialEtapasSolicitud WHERE SolicitudTalentoId IN (SELECT Id FROM @s)
UNION ALL SELECT 'Postulaciones', COUNT(*) FROM dbo.Postulaciones WHERE PerfilLaboralId IN (SELECT Id FROM @p)
UNION ALL SELECT 'Auditoría (actor, talento o solicitud E2E)', COUNT(*) FROM dbo.AuditoriaAccesoDatos
  WHERE ActorUsuarioId IN (SELECT Id FROM @u) OR RecursoId IN (SELECT Codigo FROM @p)
     OR (Recurso = 'SolicitudTalento' AND RecursoId IN (SELECT IdTexto FROM @s))
UNION ALL SELECT 'Consentimientos', COUNT(*) FROM dbo.Consentimientos WHERE UsuarioId IN (SELECT Id FROM @u)
UNION ALL SELECT 'Validaciones OMIL', COUNT(*) FROM dbo.ValidacionesCuenta WHERE TipoCuenta = 'Vecino' AND CuentaId IN (SELECT Id FROM @u);
"

BORRADO="
BEGIN TRAN;
DELETE FROM dbo.HistorialEtapasSolicitud WHERE SolicitudTalentoId IN (SELECT Id FROM @s);
DELETE FROM dbo.SolicitudesTalento WHERE Id IN (SELECT Id FROM @s);
DELETE FROM dbo.Postulaciones WHERE PerfilLaboralId IN (SELECT Id FROM @p);
DELETE FROM dbo.AuditoriaAccesoDatos WHERE ActorUsuarioId IN (SELECT Id FROM @u) OR RecursoId IN (SELECT Codigo FROM @p)
  OR (Recurso = 'SolicitudTalento' AND RecursoId IN (SELECT IdTexto FROM @s));
DELETE FROM dbo.Consentimientos WHERE UsuarioId IN (SELECT Id FROM @u);
DELETE FROM dbo.SolicitudesAnonimizacion WHERE UsuarioId IN (SELECT Id FROM @u);
DELETE FROM dbo.ValidacionesCuenta WHERE TipoCuenta = 'Vecino' AND CuentaId IN (SELECT Id FROM @u);
-- Perfil, antecedentes, experiencias, cursos, idiomas y comprobantes caen por ON DELETE CASCADE.
DELETE FROM dbo.Usuarios WHERE Id IN (SELECT Id FROM @u);
COMMIT;
SELECT 'Listo: datos E2E eliminados' AS Resultado;
"

sql() {
  MSYS_NO_PATHCONV=1 docker exec -i proviemplea-db bash -c \
    '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -d ProviEmpleaDB -b -W -s " | " -Q "$(cat)"' <<< "$1"
}

if [ "${1:-}" = "--aplicar" ]; then
  sql "$FILTRO $CONTEO $BORRADO"
else
  sql "$FILTRO $CONTEO"
  echo "Nada se borró. Para borrar: bash demo/limpiar-e2e.sh --aplicar"
fi
