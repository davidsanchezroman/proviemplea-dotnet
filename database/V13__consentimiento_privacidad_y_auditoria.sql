-- PROVIEMPLEA - V13: consentimientos, derechos del titular y auditoria de accesos.
-- Los valores anteriores de inclusion no prueban consentimiento y quedan sin informar.
-- La configuracion documental inicial es una muestra; no debe habilitarse en produccion.
USE ProviEmpleaDB;
GO

IF OBJECT_ID(N'dbo.Consentimientos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Consentimientos (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        UsuarioId INT NOT NULL,
        Tipo NVARCHAR(30) NOT NULL,
        Aceptado BIT NOT NULL,
        VersionDocumento NVARCHAR(80) NOT NULL,
        UrlDocumento NVARCHAR(500) NOT NULL,
        TextoConsentimiento NVARCHAR(2000) NOT NULL,
        FechaUtc DATETIME2(7) NOT NULL CONSTRAINT DF_Consentimientos_FechaUtc DEFAULT SYSUTCDATETIME(),
        Origen NVARCHAR(40) NOT NULL,
        CONSTRAINT FK_Consentimientos_Usuarios FOREIGN KEY (UsuarioId)
            REFERENCES dbo.Usuarios(Id) ON DELETE NO ACTION,
        CONSTRAINT CK_Consentimientos_Tipo CHECK (Tipo IN (N'DatosPersonales', N'InclusionLaboral'))
    );
    CREATE INDEX IX_Consentimientos_Usuario_Tipo_Fecha
        ON dbo.Consentimientos(UsuarioId, Tipo, FechaUtc DESC, Id DESC);

END
GO

IF OBJECT_ID(N'dbo.AuditoriaAccesoDatos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditoriaAccesoDatos (
        Id BIGINT IDENTITY(1,1) PRIMARY KEY,
        ActorUsuarioId INT NOT NULL,
        ActorRol NVARCHAR(20) NOT NULL,
        Accion NVARCHAR(40) NOT NULL,
        Recurso NVARCHAR(60) NOT NULL,
        RecursoId NVARCHAR(100) NULL,
        Finalidad NVARCHAR(120) NOT NULL,
        FechaUtc DATETIME2(7) NOT NULL CONSTRAINT DF_AuditoriaAccesoDatos_FechaUtc DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_AuditoriaAccesoDatos_Actor FOREIGN KEY (ActorUsuarioId)
            REFERENCES dbo.Usuarios(Id) ON DELETE NO ACTION
    );
    CREATE INDEX IX_AuditoriaAccesoDatos_Fecha ON dbo.AuditoriaAccesoDatos(FechaUtc DESC, Id DESC);
    CREATE INDEX IX_AuditoriaAccesoDatos_Recurso ON dbo.AuditoriaAccesoDatos(Recurso, RecursoId, FechaUtc DESC);
END
GO

IF OBJECT_ID(N'dbo.SolicitudesAnonimizacion', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SolicitudesAnonimizacion (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        UsuarioId INT NOT NULL,
        Estado NVARCHAR(20) NOT NULL CONSTRAINT DF_SolicitudesAnonimizacion_Estado DEFAULT N'Pendiente',
        FechaSolicitudUtc DATETIME2(7) NOT NULL CONSTRAINT DF_SolicitudesAnonimizacion_Fecha DEFAULT SYSUTCDATETIME(),
        FechaResolucionUtc DATETIME2(7) NULL,
        AdminId INT NULL,
        MotivoResolucion NVARCHAR(500) NULL,
        CONSTRAINT FK_SolicitudesAnonimizacion_Usuario FOREIGN KEY (UsuarioId)
            REFERENCES dbo.Usuarios(Id) ON DELETE NO ACTION,
        CONSTRAINT FK_SolicitudesAnonimizacion_Admin FOREIGN KEY (AdminId)
            REFERENCES dbo.Usuarios(Id) ON DELETE NO ACTION,
        CONSTRAINT CK_SolicitudesAnonimizacion_Estado
            CHECK (Estado IN (N'Pendiente', N'Completada', N'Rechazada'))
    );
    CREATE INDEX IX_SolicitudesAnonimizacion_Estado_Fecha
        ON dbo.SolicitudesAnonimizacion(Estado, FechaSolicitudUtc);
END
GO

-- No se infiere consentimiento de datos sensibles a partir del valor historico.
DECLARE @restriccionDefault SYSNAME;
SELECT @restriccionDefault = dc.name
FROM sys.default_constraints dc
JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
WHERE dc.parent_object_id = OBJECT_ID(N'dbo.PerfilesLaborales')
  AND c.name = N'DiscapacidadLey21015';
IF @restriccionDefault IS NOT NULL
BEGIN
    DECLARE @sql NVARCHAR(300) =
        N'ALTER TABLE dbo.PerfilesLaborales DROP CONSTRAINT ' + QUOTENAME(@restriccionDefault);
    EXEC sys.sp_executesql @sql;
END
GO

ALTER TABLE dbo.PerfilesLaborales ALTER COLUMN DiscapacidadLey21015 BIT NULL;
GO

-- No inferir aceptacion de los valores guardados antes de esta migracion.
UPDATE p
SET DiscapacidadLey21015 = NULL
FROM dbo.PerfilesLaborales p
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.Consentimientos c
    WHERE c.UsuarioId = p.UsuarioId
      AND c.Tipo = N'InclusionLaboral'
      AND c.Aceptado = 1
);
GO

IF COL_LENGTH(N'dbo.Usuarios', N'FechaUltimaActividadUtc') IS NULL
BEGIN
    ALTER TABLE dbo.Usuarios ADD FechaUltimaActividadUtc DATETIME2(7) NULL;
    CREATE INDEX IX_Usuarios_FechaUltimaActividadUtc
        ON dbo.Usuarios(FechaUltimaActividadUtc);
END
GO

ALTER TABLE dbo.Usuarios ALTER COLUMN ComunaId INT NULL;
GO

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
  AND cg.Aceptado = 1;
GO
