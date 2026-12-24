-- PROVIEMPLEA - V20 (V18 en develop): retirar portafolio de la vitrina y persistir avisos de intermediacion.
-- Los valores existentes de PortafolioUrl se conservan en PerfilesLaborales.
-- Compatible con SQL Server 2019 e idempotente.
USE ProviEmpleaDB;
GO

IF COL_LENGTH(N'dbo.BitacoraIntermediacion', N'ObservacionTalento') IS NULL
    ALTER TABLE dbo.BitacoraIntermediacion ADD ObservacionTalento NVARCHAR(1000) NULL;
GO

IF OBJECT_ID(N'dbo.NotificacionesIntermediacion', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.NotificacionesIntermediacion (
        Id BIGINT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_NotificacionesIntermediacion PRIMARY KEY,
        IdSolicitud INT NOT NULL,
        UsuarioId INT NOT NULL,
        Tipo NVARCHAR(30) NOT NULL,
        Titulo NVARCHAR(150) NOT NULL,
        Mensaje NVARCHAR(1000) NOT NULL,
        FechaUtc DATETIMEOFFSET(7) NOT NULL
            CONSTRAINT DF_NotificacionesIntermediacion_FechaUtc
            DEFAULT TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00'),
        Leida BIT NOT NULL
            CONSTRAINT DF_NotificacionesIntermediacion_Leida DEFAULT 0,
        FechaLecturaUtc DATETIMEOFFSET(7) NULL,
        CONSTRAINT FK_NotificacionesIntermediacion_Solicitud
            FOREIGN KEY (IdSolicitud) REFERENCES dbo.SolicitudesTalento(Id),
        CONSTRAINT FK_NotificacionesIntermediacion_Usuario
            FOREIGN KEY (UsuarioId) REFERENCES dbo.Usuarios(Id),
        CONSTRAINT CK_NotificacionesIntermediacion_Tipo
            CHECK (Tipo IN (N'NuevaSolicitud', N'CambioEstado', N'ActualizacionOMIL')),
        CONSTRAINT CK_NotificacionesIntermediacion_Lectura
            CHECK ((Leida = 0 AND FechaLecturaUtc IS NULL)
                OR (Leida = 1 AND FechaLecturaUtc IS NOT NULL))
    );
    CREATE INDEX IX_NotificacionesIntermediacion_Usuario_Lectura_Fecha
        ON dbo.NotificacionesIntermediacion(UsuarioId, Leida, FechaUtc DESC, Id DESC);
    CREATE INDEX IX_NotificacionesIntermediacion_Solicitud_Fecha
        ON dbo.NotificacionesIntermediacion(IdSolicitud, FechaUtc, Id);
END
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER VIEW dbo.vw_cv_ciego
AS
SELECT
    CONCAT('TAL-', RIGHT(CONCAT('000000', p.Id), 6)) AS CodigoTalento,
    p.CarreraOcupacion COLLATE Latin1_General_CI_AI AS CarreraOcupacion,
    p.ResumenLaboral COLLATE Latin1_General_CI_AI AS ResumenLaboral,
    p.NivelEducacional COLLATE Latin1_General_CI_AI AS NivelEducacional,
    p.AnosExperiencia,
    p.CompetenciasTecnicas COLLATE Latin1_General_CI_AI AS CompetenciasTecnicas,
    COALESCE((
        SELECT STRING_AGG(
            CONVERT(NVARCHAR(MAX), CONCAT(i.Nombre, CASE WHEN i.Nivel IS NULL THEN N'' ELSE N' ' + i.Nivel END)),
            N', '
        ) WITHIN GROUP (ORDER BY i.Id)
        FROM dbo.IdiomasPerfil i
        WHERE i.PerfilLaboralId = p.Id
    ), N'') COLLATE Latin1_General_CI_AI AS Idiomas,
    COALESCE((
        SELECT i.Nombre COLLATE Latin1_General_CI_AI AS Nombre,
               i.Nivel COLLATE Latin1_General_CI_AI AS Nivel
        FROM dbo.IdiomasPerfil i
        WHERE i.PerfilLaboralId = p.Id
        ORDER BY i.Id
        FOR JSON PATH, INCLUDE_NULL_VALUES
    ), N'[]') AS IdiomasJson,
    COALESCE((
        SELECT
            a.NivelEducacional COLLATE Latin1_General_CI_AI AS NivelEducacional,
            CASE WHEN a.EnCurso = 1 THEN NULL ELSE YEAR(a.FechaTermino) END AS AnioEgreso,
            CASE WHEN a.NivelEducacional IN (N'Técnica', N'Universitaria')
                 THEN a.Titulo COLLATE Latin1_General_CI_AI END AS Carrera,
            a.EnCurso
        FROM dbo.AntecedentesEducacionales a
        WHERE a.PerfilLaboralId = p.Id
        ORDER BY a.FechaInicio DESC, a.Id DESC
        FOR JSON PATH, INCLUDE_NULL_VALUES
    ), N'[]') AS AntecedentesEducacionalesJson,
    COALESCE((
        SELECT
            e.Empresa COLLATE Latin1_General_CI_AI AS Empresa,
            e.Cargo COLLATE Latin1_General_CI_AI AS Cargo,
            YEAR(e.FechaInicio) AS AnioInicio,
            YEAR(e.FechaTermino) AS AnioTermino,
            e.Descripcion COLLATE Latin1_General_CI_AI AS Descripcion,
            e.ActualmenteTrabajando
        FROM dbo.ExperienciasLaborales e
        WHERE e.PerfilLaboralId = p.Id
        ORDER BY e.FechaInicio DESC, e.Id DESC
        FOR JSON PATH, INCLUDE_NULL_VALUES
    ), N'[]') AS ExperienciasLaboralesJson,
    COALESCE((
        SELECT c.Nombre COLLATE Latin1_General_CI_AI AS Nombre,
               c.AnioObtencion
        FROM dbo.CursosComplementarios c
        WHERE c.PerfilLaboralId = p.Id
        ORDER BY c.AnioObtencion DESC, c.Id
        FOR JSON PATH, INCLUDE_NULL_VALUES
    ), N'[]') AS CursosComplementariosJson,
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
  AND cg.Aceptado = 1;
GO
