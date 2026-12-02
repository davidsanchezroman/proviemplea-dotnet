-- PROVIEMPLEA - V16: etapas del proceso de selección (RF_08 / PB_16).
-- Estados de SolicitudesTalento: Pendiente OMIL -> Autorizada -> Entrevista ->
-- Contratado | No seleccionado | Cerrada (los tres últimos cierran el proceso).
-- Historial de etapas en tabla propia, marca de contratación en el perfil y
-- vitrina sin perfiles contratados. La matriz de transiciones la aplica la API.
-- Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

-- 1. No mapear a ciegas: si hay estados desconocidos, abortar la migración.
IF EXISTS (
    SELECT 1 FROM dbo.SolicitudesTalento
    WHERE Estado NOT IN (N'Pendiente OMIL', N'Autorizada', N'Entrevista',
                         N'Contratado', N'No seleccionado', N'Cerrada')
)
    RAISERROR(N'V16: SolicitudesTalento tiene estados desconocidos; revisar antes de migrar.', 16, 1);
GO

-- 2. Procesos ya finalizados con un estado intermedio pasan a Cerrada.
UPDATE dbo.SolicitudesTalento
SET Estado = N'Cerrada'
WHERE ProcesoActivo = 0
  AND Estado IN (N'Pendiente OMIL', N'Autorizada', N'Entrevista');
GO

-- 3. Dominio de estados y coherencia con ProcesoActivo.
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_SolicitudesTalento_Estado')
    ALTER TABLE dbo.SolicitudesTalento WITH CHECK ADD CONSTRAINT CK_SolicitudesTalento_Estado
        CHECK (Estado IN (N'Pendiente OMIL', N'Autorizada', N'Entrevista',
                          N'Contratado', N'No seleccionado', N'Cerrada'));
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_SolicitudesTalento_ProcesoActivo')
    ALTER TABLE dbo.SolicitudesTalento WITH CHECK ADD CONSTRAINT CK_SolicitudesTalento_ProcesoActivo
        CHECK ((ProcesoActivo = 1 AND Estado IN (N'Pendiente OMIL', N'Autorizada', N'Entrevista'))
            OR (ProcesoActivo = 0 AND Estado IN (N'Contratado', N'No seleccionado', N'Cerrada')));
GO

-- 4. Marca de contratación: NULL = disponible en la vitrina.
IF COL_LENGTH(N'dbo.PerfilesLaborales', N'FechaContratacionUtc') IS NULL
    ALTER TABLE dbo.PerfilesLaborales ADD FechaContratacionUtc DATETIMEOFFSET(7) NULL;
GO

-- 5. Historial de etapas (EstadoAnterior NULL = creación de la solicitud;
--    ActorUsuarioId NULL = fila reconstruida por esta migración).
IF OBJECT_ID(N'dbo.HistorialEtapasSolicitud', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HistorialEtapasSolicitud (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_HistorialEtapasSolicitud PRIMARY KEY,
        SolicitudTalentoId INT NOT NULL,
        EstadoAnterior NVARCHAR(30) NULL,
        EstadoNuevo NVARCHAR(30) NOT NULL,
        ActorUsuarioId INT NULL,
        Motivo NVARCHAR(500) NULL,
        FechaUtc DATETIMEOFFSET(7) NOT NULL
            CONSTRAINT DF_HistorialEtapasSolicitud_FechaUtc
            DEFAULT TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00'),
        CONSTRAINT FK_HistorialEtapasSolicitud_Solicitudes
            FOREIGN KEY (SolicitudTalentoId) REFERENCES dbo.SolicitudesTalento(Id),
        CONSTRAINT FK_HistorialEtapasSolicitud_Usuarios
            FOREIGN KEY (ActorUsuarioId) REFERENCES dbo.Usuarios(Id),
        CONSTRAINT CK_HistorialEtapasSolicitud_EstadoAnterior
            CHECK (EstadoAnterior IS NULL OR EstadoAnterior IN (N'Pendiente OMIL', N'Autorizada',
                   N'Entrevista', N'Contratado', N'No seleccionado', N'Cerrada')),
        CONSTRAINT CK_HistorialEtapasSolicitud_EstadoNuevo
            CHECK (EstadoNuevo IN (N'Pendiente OMIL', N'Autorizada', N'Entrevista',
                   N'Contratado', N'No seleccionado', N'Cerrada')),
        CONSTRAINT CK_HistorialEtapasSolicitud_CambioReal
            CHECK (EstadoAnterior IS NULL OR EstadoAnterior <> EstadoNuevo),
        CONSTRAINT CK_HistorialEtapasSolicitud_Motivo
            CHECK (EstadoNuevo NOT IN (N'Cerrada', N'No seleccionado')
                OR ActorUsuarioId IS NULL
                OR (Motivo IS NOT NULL AND LEN(LTRIM(RTRIM(Motivo))) >= 10))
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE object_id = OBJECT_ID(N'dbo.HistorialEtapasSolicitud')
                 AND name = N'IX_HistorialEtapasSolicitud_Solicitud')
    CREATE INDEX IX_HistorialEtapasSolicitud_Solicitud
        ON dbo.HistorialEtapasSolicitud(SolicitudTalentoId, FechaUtc);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE object_id = OBJECT_ID(N'dbo.HistorialEtapasSolicitud')
                 AND name = N'IX_HistorialEtapasSolicitud_EstadoNuevo')
    CREATE INDEX IX_HistorialEtapasSolicitud_EstadoNuevo
        ON dbo.HistorialEtapasSolicitud(EstadoNuevo, FechaUtc)
        INCLUDE (SolicitudTalentoId);
GO

-- 6. Reconstruir el historial de las solicitudes existentes (sin actor).
INSERT dbo.HistorialEtapasSolicitud(SolicitudTalentoId, EstadoAnterior, EstadoNuevo, FechaUtc)
SELECT s.Id, NULL, N'Pendiente OMIL', s.FechaSolicitudUtc
FROM dbo.SolicitudesTalento s
WHERE NOT EXISTS (SELECT 1 FROM dbo.HistorialEtapasSolicitud h
                  WHERE h.SolicitudTalentoId = s.Id AND h.EstadoAnterior IS NULL);
GO

INSERT dbo.HistorialEtapasSolicitud(SolicitudTalentoId, EstadoAnterior, EstadoNuevo, FechaUtc)
SELECT s.Id, N'Pendiente OMIL', N'Autorizada', s.FechaAutorizacionUtc
FROM dbo.SolicitudesTalento s
WHERE s.FechaAutorizacionUtc IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM dbo.HistorialEtapasSolicitud h
                  WHERE h.SolicitudTalentoId = s.Id AND h.EstadoNuevo = N'Autorizada');
GO

INSERT dbo.HistorialEtapasSolicitud(SolicitudTalentoId, EstadoAnterior, EstadoNuevo, Motivo, FechaUtc)
SELECT s.Id,
       CASE WHEN s.FechaAutorizacionUtc IS NULL THEN N'Pendiente OMIL' ELSE N'Autorizada' END,
       s.Estado,
       N'Estado registrado antes del historial de etapas (V16).',
       TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')
FROM dbo.SolicitudesTalento s
WHERE s.ProcesoActivo = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.HistorialEtapasSolicitud h
                  WHERE h.SolicitudTalentoId = s.Id AND h.EstadoNuevo = s.Estado);
GO

-- 7. Vitrina: definición de V13 sin perfiles contratados.
CREATE OR ALTER VIEW dbo.vw_cv_ciego
AS
SELECT
    CONCAT('TAL-', RIGHT(CONCAT('000000', p.Id), 6)) AS CodigoTalento,
    p.CarreraOcupacion COLLATE Latin1_General_CI_AI AS CarreraOcupacion,
    p.NivelEducacional COLLATE Latin1_General_CI_AI AS NivelEducacional,
    p.AnosExperiencia,
    p.CompetenciasTecnicas COLLATE Latin1_General_CI_AI AS CompetenciasTecnicas,
    p.Idiomas COLLATE Latin1_General_CI_AI AS Idiomas,
    COALESCE((
        SELECT a.Titulo COLLATE Latin1_General_CI_AI AS Titulo,
               a.NivelEducacional COLLATE Latin1_General_CI_AI AS NivelEducacional,
               YEAR(a.FechaInicio) AS AnioInicio,
               YEAR(a.FechaTermino) AS AnioTermino,
               a.EnCurso
        FROM dbo.AntecedentesEducacionales a
        WHERE a.PerfilLaboralId = p.Id
        ORDER BY a.FechaInicio DESC, a.Id DESC
        FOR JSON PATH, INCLUDE_NULL_VALUES
    ), N'[]') AS AntecedentesEducacionalesJson,
    COALESCE((
        SELECT e.Cargo COLLATE Latin1_General_CI_AI AS Cargo,
               YEAR(e.FechaInicio) AS AnioInicio,
               YEAR(e.FechaTermino) AS AnioTermino,
               e.ActualmenteTrabajando
        FROM dbo.ExperienciasLaborales e
        WHERE e.PerfilLaboralId = p.Id
        ORDER BY e.FechaInicio DESC, e.Id DESC
        FOR JSON PATH, INCLUDE_NULL_VALUES
    ), N'[]') AS ExperienciasLaboralesJson,
    CASE WHEN ci.Aceptado = 1 THEN p.DiscapacidadLey21015 ELSE NULL END AS DiscapacidadLey21015,
    CASE
        WHEN p.PretensionRenta IS NULL THEN 0
        WHEN p.PretensionRenta < 500000 THEN 1
        WHEN p.PretensionRenta < 800000 THEN 2
        WHEN p.PretensionRenta < 1200000 THEN 3
        WHEN p.PretensionRenta < 1800000 THEN 4
        ELSE 5
    END AS RangoRentaOrden,
    CASE
        WHEN p.PretensionRenta IS NULL THEN N'No informada'
        WHEN p.PretensionRenta < 500000 THEN N'Menos de $500.000'
        WHEN p.PretensionRenta < 800000 THEN N'$500.000 - $799.999'
        WHEN p.PretensionRenta < 1200000 THEN N'$800.000 - $1.199.999'
        WHEN p.PretensionRenta < 1800000 THEN N'$1.200.000 - $1.799.999'
        ELSE N'$1.800.000 o más'
    END AS RangoRenta
FROM dbo.PerfilesLaborales p
INNER JOIN dbo.Usuarios u ON u.Id = p.UsuarioId
OUTER APPLY (
    SELECT TOP (1) c.Aceptado
    FROM dbo.Consentimientos c
    WHERE c.UsuarioId = u.Id AND c.Tipo = N'DatosPersonales'
    ORDER BY c.FechaUtc DESC, c.Id DESC
) cg
OUTER APPLY (
    SELECT TOP (1) c.Aceptado
    FROM dbo.Consentimientos c
    WHERE c.UsuarioId = u.Id AND c.Tipo = N'InclusionLaboral'
    ORDER BY c.FechaUtc DESC, c.Id DESC
) ci
WHERE u.TipoUsuario = N'Vecino'
  AND u.Activo = 1
  AND u.EstadoValidacion = N'Aprobada'
  AND cg.Aceptado = 1
  AND p.FechaContratacionUtc IS NULL;
GO
