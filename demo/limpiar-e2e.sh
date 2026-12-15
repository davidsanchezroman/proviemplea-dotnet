#!/bin/bash
# Quita de la BD local los datos que dejan las pruebas E2E antes de una demo (BL-67, BL-75, BL-82):
# vecinos @e2e.invalid y empresas de prueba (usuarios @empresa<n>.invalid, E2E-40/41/62/63/84), con sus
# perfiles, solicitudes de talento, bitácora, mensajes, notas, avisos, consentimientos,
# validaciones y auditoría. No toca datos demo, el seed
# de CV (rrhh0X@empresa0X.demo.invalid), los vecinos 26/27 ni Andes SpA.
#
# Uso desde la raíz del repo:
#   bash demo/limpiar-e2e.sh            # solo cuenta lo que se borraría
#   bash demo/limpiar-e2e.sh --aplicar  # borra todo en una transacción
#
# ponytail: SQL directo porque la API no permite borrar usuarios con solicitudes (FK NO ACTION).
# La bitácora es append-only (TR_BitacoraIntermediacion_Inmutable): el trigger se desactiva SOLO
# dentro de la transacción y se reactiva antes del COMMIT; si algo falla, XACT_ABORT revierte todo,
# incluido el DISABLE. Usar únicamente en la BD local de demo, nunca en una base real.
# Los PDF de comprobante y los logos quedan huérfanos en el volumen (inofensivos).
# Las E2E vuelven a crear estos datos: correr al final, justo antes de la demo.
set -euo pipefail
FILTRO="
SET NOCOUNT ON; SET XACT_ABORT ON; SET QUOTED_IDENTIFIER ON;  -- índice filtrado de SolicitudesTalento
DECLARE @u TABLE (Id INT PRIMARY KEY);
INSERT @u SELECT Id FROM dbo.Usuarios WHERE Email LIKE '%@e2e.invalid' AND TipoUsuario = 'Vecino';
DECLARE @eu TABLE (Id INT PRIMARY KEY);
INSERT @eu SELECT Id FROM dbo.Usuarios WHERE TipoUsuario = 'Empresa'
  AND Email LIKE '%@empresa[0-9]%.invalid' AND Email NOT LIKE '%@empresa%.%.invalid';  -- sin subdominio: excluye el seed
DECLARE @e TABLE (Id INT PRIMARY KEY, IdTexto VARCHAR(20));
INSERT @e SELECT Id, CAST(Id AS VARCHAR(20)) FROM dbo.Empresas
  WHERE UsuarioId IN (SELECT Id FROM @eu) OR Id IN (SELECT EmpresaId FROM dbo.UsuariosEmpresa WHERE UsuarioId IN (SELECT Id FROM @eu));
DECLARE @todos TABLE (Id INT PRIMARY KEY, IdTexto VARCHAR(20));
INSERT @todos SELECT Id, CAST(Id AS VARCHAR(20)) FROM @u UNION SELECT Id, CAST(Id AS VARCHAR(20)) FROM @eu;
DECLARE @p TABLE (Id INT PRIMARY KEY, Codigo VARCHAR(10));
INSERT @p SELECT Id, 'TAL-' + RIGHT('000000' + CAST(Id AS VARCHAR(10)), 6)
  FROM dbo.PerfilesLaborales WHERE UsuarioId IN (SELECT Id FROM @u);
DECLARE @s TABLE (Id INT PRIMARY KEY, IdTexto VARCHAR(20));
INSERT @s SELECT Id, CAST(Id AS VARCHAR(20)) FROM dbo.SolicitudesTalento
  WHERE PerfilLaboralId IN (SELECT Id FROM @p) OR EmpresaId IN (SELECT Id FROM @e);
"
CONTEO="
SELECT 'Vecinos @e2e.invalid' AS Dato, COUNT(*) AS Filas FROM @u
UNION ALL SELECT 'Usuarios de empresas de prueba', COUNT(*) FROM @eu
UNION ALL SELECT 'Empresas de prueba', COUNT(*) FROM @e
UNION ALL SELECT 'Solicitudes de talento', COUNT(*) FROM @s
UNION ALL SELECT 'Bitácora', COUNT(*) FROM dbo.BitacoraIntermediacion WHERE IdSolicitud IN (SELECT Id FROM @s) OR ActorUsuarioId IN (SELECT Id FROM @todos)
UNION ALL SELECT 'Mensajes y notas', (SELECT COUNT(*) FROM dbo.MensajesIntermediacion WHERE IdSolicitud IN (SELECT Id FROM @s))
  + (SELECT COUNT(*) FROM dbo.NotasInternasEmpresa WHERE IdSolicitud IN (SELECT Id FROM @s))
UNION ALL SELECT 'Avisos al vecino', COUNT(*) FROM dbo.NotificacionesIntermediacion WHERE IdSolicitud IN (SELECT Id FROM @s) OR UsuarioId IN (SELECT Id FROM @u)
UNION ALL SELECT 'Auditoría', COUNT(*) FROM dbo.AuditoriaAccesoDatos
  WHERE ActorUsuarioId IN (SELECT Id FROM @todos) OR RecursoId IN (SELECT Codigo FROM @p)
     OR (Recurso = 'SolicitudTalento' AND RecursoId IN (SELECT IdTexto FROM @s))
     OR (Recurso = 'Empresa' AND RecursoId IN (SELECT IdTexto FROM @e))
     OR (Recurso IN ('Vecino', 'DatosPersonales') AND RecursoId IN (SELECT IdTexto FROM @todos))
UNION ALL SELECT 'Consentimientos', COUNT(*) FROM dbo.Consentimientos WHERE UsuarioId IN (SELECT Id FROM @todos)
UNION ALL SELECT 'Validaciones OMIL', COUNT(*) FROM dbo.ValidacionesCuenta
  WHERE (TipoCuenta = 'Vecino' AND CuentaId IN (SELECT Id FROM @u)) OR (TipoCuenta = 'Empresa' AND CuentaId IN (SELECT Id FROM @e));
"
BORRADO="
BEGIN TRAN;
DISABLE TRIGGER dbo.TR_BitacoraIntermediacion_Inmutable ON dbo.BitacoraIntermediacion;
DELETE FROM dbo.BitacoraIntermediacion WHERE IdSolicitud IN (SELECT Id FROM @s) OR ActorUsuarioId IN (SELECT Id FROM @todos);
ENABLE TRIGGER dbo.TR_BitacoraIntermediacion_Inmutable ON dbo.BitacoraIntermediacion;
DELETE FROM dbo.AuditoriaAccesoPii WHERE IdSolicitud IN (SELECT Id FROM @s) OR IdTalento IN (SELECT Id FROM @p);
DELETE FROM dbo.MensajesIntermediacion WHERE IdSolicitud IN (SELECT Id FROM @s) OR RemitenteUsuarioId IN (SELECT Id FROM @todos);
DELETE FROM dbo.NotasInternasEmpresa WHERE IdSolicitud IN (SELECT Id FROM @s) OR AutorUsuarioId IN (SELECT Id FROM @todos);
DELETE FROM dbo.NotificacionesIntermediacion WHERE IdSolicitud IN (SELECT Id FROM @s) OR UsuarioId IN (SELECT Id FROM @u);
DELETE FROM dbo.HistorialEtapasSolicitud WHERE SolicitudTalentoId IN (SELECT Id FROM @s);
DELETE FROM dbo.SolicitudesTalento WHERE Id IN (SELECT Id FROM @s);
DELETE FROM dbo.Postulaciones WHERE PerfilLaboralId IN (SELECT Id FROM @p);
DELETE FROM dbo.AuditoriaAccesoDatos WHERE ActorUsuarioId IN (SELECT Id FROM @todos) OR RecursoId IN (SELECT Codigo FROM @p)
  OR (Recurso = 'SolicitudTalento' AND RecursoId IN (SELECT IdTexto FROM @s))
  OR (Recurso = 'Empresa' AND RecursoId IN (SELECT IdTexto FROM @e))
  OR (Recurso IN ('Vecino', 'DatosPersonales') AND RecursoId IN (SELECT IdTexto FROM @todos));
DELETE FROM dbo.Consentimientos WHERE UsuarioId IN (SELECT Id FROM @todos);
DELETE FROM dbo.SolicitudesAnonimizacion WHERE UsuarioId IN (SELECT Id FROM @todos);
DELETE FROM dbo.ValidacionesCuenta
  WHERE (TipoCuenta = 'Vecino' AND CuentaId IN (SELECT Id FROM @u)) OR (TipoCuenta = 'Empresa' AND CuentaId IN (SELECT Id FROM @e));
DELETE FROM dbo.UsuariosEmpresa WHERE EmpresaId IN (SELECT Id FROM @e) OR UsuarioId IN (SELECT Id FROM @eu);
DELETE FROM dbo.Empresas WHERE Id IN (SELECT Id FROM @e);
-- Perfil, antecedentes, experiencias, cursos, idiomas y comprobantes caen por ON DELETE CASCADE.
DELETE FROM dbo.Usuarios WHERE Id IN (SELECT Id FROM @todos);
COMMIT;
SELECT 'Listo: datos E2E eliminados' AS Resultado;
"
sql() {
  MSYS_NO_PATHCONV=1 docker exec -i proviemplea-db bash -c \
    '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -I -d ProviEmpleaDB -b -W -s " | " -Q "$(cat)"' <<< "$1"
}

if [ "${1:-}" = "--aplicar" ]; then
  sql "$FILTRO $CONTEO $BORRADO"
else
  sql "$FILTRO $CONTEO"
  echo "Nada se borró. Para borrar: bash demo/limpiar-e2e.sh --aplicar"
fi
