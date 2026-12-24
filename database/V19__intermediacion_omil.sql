-- PROVIEMPLEA - V19 (V17 en develop): seguimiento de solicitudes mediante intermediacion OMIL.
-- Compatible con SQL Server 2019 e idempotente.
USE ProviEmpleaDB;
GO

IF COL_LENGTH(N'dbo.SolicitudesTalento', N'IdEjecutivoOmilAsignado') IS NULL
    ALTER TABLE dbo.SolicitudesTalento ADD IdEjecutivoOmilAsignado INT NULL;
GO

IF COL_LENGTH(N'dbo.SolicitudesTalento', N'CargoReferencia') IS NULL
    ALTER TABLE dbo.SolicitudesTalento ADD CargoReferencia NVARCHAR(150) NULL;
GO

IF COL_LENGTH(N'dbo.SolicitudesTalento', N'MensajeEmpresa') IS NULL
    ALTER TABLE dbo.SolicitudesTalento ADD MensajeEmpresa NVARCHAR(1000) NULL;
GO

IF COL_LENGTH(N'dbo.SolicitudesTalento', N'MotivoCierre') IS NULL
    ALTER TABLE dbo.SolicitudesTalento ADD MotivoCierre NVARCHAR(500) NULL;
GO

IF COL_LENGTH(N'dbo.SolicitudesTalento', N'FechaUltimaActualizacionUtc') IS NULL
BEGIN
    ALTER TABLE dbo.SolicitudesTalento
        ADD FechaUltimaActualizacionUtc DATETIMEOFFSET(7) NOT NULL
            CONSTRAINT DF_SolicitudesTalento_FechaUltimaActualizacionUtc
            DEFAULT TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00');
END
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

UPDATE dbo.SolicitudesTalento
SET FechaUltimaActualizacionUtc = COALESCE(FechaAutorizacionUtc, FechaSolicitudUtc);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = N'FK_SolicitudesTalento_EjecutivoOmil'
      AND parent_object_id = OBJECT_ID(N'dbo.SolicitudesTalento')
)
    ALTER TABLE dbo.SolicitudesTalento
        ADD CONSTRAINT FK_SolicitudesTalento_EjecutivoOmil
        FOREIGN KEY (IdEjecutivoOmilAsignado) REFERENCES dbo.Usuarios(Id);
GO

DECLARE @estadoDefault SYSNAME;
SELECT @estadoDefault = dc.name
FROM sys.default_constraints dc
JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
WHERE dc.parent_object_id = OBJECT_ID(N'dbo.SolicitudesTalento')
  AND c.name = N'Estado';
IF @estadoDefault IS NOT NULL
BEGIN
    DECLARE @dropEstadoDefault NVARCHAR(400) =
        N'ALTER TABLE dbo.SolicitudesTalento DROP CONSTRAINT ' + QUOTENAME(@estadoDefault);
    EXEC sys.sp_executesql @dropEstadoDefault;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.default_constraints dc
    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.SolicitudesTalento') AND c.name = N'Estado'
)
    ALTER TABLE dbo.SolicitudesTalento
        ADD CONSTRAINT DF_SolicitudesTalento_Estado
        DEFAULT N'NuevaSolicitud' FOR Estado;
GO

IF OBJECT_ID(N'dbo.BitacoraIntermediacion', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BitacoraIntermediacion (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_BitacoraIntermediacion PRIMARY KEY,
        IdSolicitud INT NOT NULL,
        ActorUsuarioId INT NOT NULL,
        ActorRol NVARCHAR(20) NOT NULL,
        TipoAccion NVARCHAR(30) NOT NULL,
        EstadoAnterior NVARCHAR(30) NULL,
        EstadoNuevo NVARCHAR(30) NULL,
        Observacion NVARCHAR(1500) NOT NULL,
        FechaRegistro DATETIMEOFFSET(7) NOT NULL
            CONSTRAINT DF_BitacoraIntermediacion_FechaRegistro
            DEFAULT TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00'),
        CONSTRAINT FK_BitacoraIntermediacion_Solicitud
            FOREIGN KEY (IdSolicitud) REFERENCES dbo.SolicitudesTalento(Id),
        CONSTRAINT FK_BitacoraIntermediacion_Actor
            FOREIGN KEY (ActorUsuarioId) REFERENCES dbo.Usuarios(Id),
        CONSTRAINT CK_BitacoraIntermediacion_ActorRol
            CHECK (ActorRol IN (N'Empresa', N'AdminOMIL')),
        CONSTRAINT CK_BitacoraIntermediacion_TipoAccion
            CHECK (TipoAccion IN (
                N'Creacion', N'CambioEstado', N'Llamada', N'Correo',
                N'WhatsApp', N'Derivacion', N'Cierre', N'Otro'
            ))
    );
    CREATE INDEX IX_BitacoraIntermediacion_Solicitud_Fecha
        ON dbo.BitacoraIntermediacion(IdSolicitud, FechaRegistro, Id);
END
GO

IF OBJECT_ID(N'dbo.AuditoriaAccesoPii', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditoriaAccesoPii (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditoriaAccesoPii PRIMARY KEY,
        IdUsuarioOmil INT NOT NULL,
        IdTalento INT NOT NULL,
        IdSolicitud INT NOT NULL,
        FechaAcceso DATETIMEOFFSET(7) NOT NULL
            CONSTRAINT DF_AuditoriaAccesoPii_FechaAcceso
            DEFAULT TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00'),
        CONSTRAINT FK_AuditoriaAccesoPii_UsuarioOmil
            FOREIGN KEY (IdUsuarioOmil) REFERENCES dbo.Usuarios(Id),
        CONSTRAINT FK_AuditoriaAccesoPii_Talento
            FOREIGN KEY (IdTalento) REFERENCES dbo.PerfilesLaborales(Id),
        CONSTRAINT FK_AuditoriaAccesoPii_Solicitud
            FOREIGN KEY (IdSolicitud) REFERENCES dbo.SolicitudesTalento(Id)
    );
    CREATE INDEX IX_AuditoriaAccesoPii_Solicitud_Fecha
        ON dbo.AuditoriaAccesoPii(IdSolicitud, FechaAcceso);
END
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER TRIGGER dbo.TR_BitacoraIntermediacion_Inmutable
ON dbo.BitacoraIntermediacion
AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted) OR EXISTS (SELECT 1 FROM deleted)
        THROW 51000, 'La bitacora de intermediacion es append-only.', 1;
END
GO

IF COL_LENGTH(N'dbo.PerfilesLaborales', N'PortafolioUrl') IS NULL
    ALTER TABLE dbo.PerfilesLaborales ADD PortafolioUrl NVARCHAR(500) NULL;
GO

UPDATE dbo.SolicitudesTalento
SET Estado = CASE
    WHEN Estado = N'Pendiente OMIL' THEN N'NuevaSolicitud'
    WHEN Estado = N'Autorizada' THEN N'EnGestion'
    ELSE Estado
END
WHERE Estado IN (N'Pendiente OMIL', N'Autorizada');
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_SolicitudesTalento_Estado'
      AND parent_object_id = OBJECT_ID(N'dbo.SolicitudesTalento')
)
    ALTER TABLE dbo.SolicitudesTalento
        ADD CONSTRAINT CK_SolicitudesTalento_Estado
        CHECK (Estado IN (
            N'NuevaSolicitud', N'EnGestion', N'DerivadoEmpresa',
            N'Colocado', N'CerradoSinColocacion'
        ));
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_SolicitudesTalento_MotivoCierre'
      AND parent_object_id = OBJECT_ID(N'dbo.SolicitudesTalento')
)
    ALTER TABLE dbo.SolicitudesTalento
        ADD CONSTRAINT CK_SolicitudesTalento_MotivoCierre
        CHECK (Estado <> N'CerradoSinColocacion'
            OR (MotivoCierre IS NOT NULL AND LEN(LTRIM(RTRIM(MotivoCierre))) >= 10));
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
    p.PortafolioUrl COLLATE Latin1_General_CI_AI AS PortafolioUrl,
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
