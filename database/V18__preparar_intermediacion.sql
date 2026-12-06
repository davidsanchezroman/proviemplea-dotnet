-- PROVIEMPLEA - V18: prepara las etapas de V16 (PB_16) para la intermediación OMIL de V19.
-- V19 (V17 en develop) traduce Pendiente OMIL/Autorizada y crea su CHECK de estados solo si no
-- existe; el de V16 tiene el mismo nombre y rechazaría los estados nuevos. Aquí se retiran los
-- CHECK de V16 y se traducen las etapas que V19 no conoce:
--   Entrevista -> DerivadoEmpresa, Contratado -> Colocado,
--   No seleccionado / Cerrada -> CerradoSinColocacion (con motivo de cierre).
-- HistorialEtapasSolicitud queda intacta como respaldo; V21 la copia a BitacoraIntermediacion.
-- Compatible con SQL Server 2019 e idempotente.
USE ProviEmpleaDB;
GO

-- Requerido para modificar una tabla con índice filtrado (UX_SolicitudesTalento_Empresa_Perfil_Activo).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_SolicitudesTalento_ProcesoActivo')
    ALTER TABLE dbo.SolicitudesTalento DROP CONSTRAINT CK_SolicitudesTalento_ProcesoActivo;
GO

-- Solo el CHECK de V16 (incluye 'Entrevista'); el de V19 no se toca si ya existe.
IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_SolicitudesTalento_Estado'
      AND parent_object_id = OBJECT_ID(N'dbo.SolicitudesTalento')
      AND definition LIKE N'%Entrevista%'
)
    ALTER TABLE dbo.SolicitudesTalento DROP CONSTRAINT CK_SolicitudesTalento_Estado;
GO

IF COL_LENGTH(N'dbo.SolicitudesTalento', N'MotivoCierre') IS NULL
    ALTER TABLE dbo.SolicitudesTalento ADD MotivoCierre NVARCHAR(500) NULL;
GO

-- El motivo de cierre (V19 exige 10 caracteres o más) se toma del último cambio registrado en el historial de V16.
UPDATE s
SET MotivoCierre = CASE
        WHEN LEN(LTRIM(RTRIM(h.Motivo))) >= 10 THEN LTRIM(RTRIM(h.Motivo))
        ELSE CASE s.Estado WHEN N'No seleccionado' THEN N'No seleccionado (etapa V16).'
                      ELSE N'Cerrada en el proceso de etapas (V16).' END
    END,
    Estado = N'CerradoSinColocacion'
FROM dbo.SolicitudesTalento s
OUTER APPLY (
    SELECT TOP (1) he.Motivo
    FROM dbo.HistorialEtapasSolicitud he
    WHERE he.SolicitudTalentoId = s.Id AND he.EstadoNuevo = s.Estado
    ORDER BY he.FechaUtc DESC, he.Id DESC
) h
WHERE s.Estado IN (N'No seleccionado', N'Cerrada');
GO

UPDATE dbo.SolicitudesTalento SET Estado = N'DerivadoEmpresa' WHERE Estado = N'Entrevista';
UPDATE dbo.SolicitudesTalento SET Estado = N'Colocado' WHERE Estado = N'Contratado';
GO
