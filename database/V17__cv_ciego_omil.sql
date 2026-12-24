-- PROVIEMPLEA - V17: contenido del CV ciego definido con la OMIL.
-- Los idiomas anteriores se conservan como nombre sin inventar un nivel.
USE ProviEmpleaDB;
GO

IF COL_LENGTH(N'dbo.PerfilesLaborales', N'ResumenLaboral') IS NULL
    ALTER TABLE dbo.PerfilesLaborales ADD ResumenLaboral NVARCHAR(1200) NULL;
GO

ALTER TABLE dbo.PerfilesLaborales ALTER COLUMN Idiomas NVARCHAR(MAX) NULL;
GO

IF OBJECT_ID(N'dbo.IdiomasPerfil', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.IdiomasPerfil (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_IdiomasPerfil PRIMARY KEY,
        PerfilLaboralId INT NOT NULL,
        Nombre NVARCHAR(50) NOT NULL,
        Nivel NVARCHAR(40) NULL,
        CONSTRAINT FK_IdiomasPerfil_PerfilesLaborales FOREIGN KEY (PerfilLaboralId)
            REFERENCES dbo.PerfilesLaborales(Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_IdiomasPerfil_PerfilLaboralId_Id
        ON dbo.IdiomasPerfil(PerfilLaboralId, Id);
END
GO

IF OBJECT_ID(N'dbo.CursosComplementarios', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CursosComplementarios (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CursosComplementarios PRIMARY KEY,
        PerfilLaboralId INT NOT NULL,
        Nombre NVARCHAR(150) NOT NULL,
        AnioObtencion INT NOT NULL,
        CONSTRAINT FK_CursosComplementarios_PerfilesLaborales FOREIGN KEY (PerfilLaboralId)
            REFERENCES dbo.PerfilesLaborales(Id) ON DELETE CASCADE,
        CONSTRAINT CK_CursosComplementarios_Anio CHECK (AnioObtencion BETWEEN 1900 AND 2100)
    );
    CREATE INDEX IX_CursosComplementarios_PerfilLaboralId_Anio
        ON dbo.CursosComplementarios(PerfilLaboralId, AnioObtencion DESC, Id);
END
GO

-- Mantiene los datos históricos disponibles sin asumir cuál era su nivel.
IF COL_LENGTH(N'dbo.PerfilesLaborales', N'Idiomas') IS NOT NULL
BEGIN
    DECLARE @PerfilesConIdiomasLegados TABLE (PerfilLaboralId INT PRIMARY KEY);

    INSERT @PerfilesConIdiomasLegados(PerfilLaboralId)
    SELECT DISTINCT p.Id
    FROM dbo.PerfilesLaborales p
    CROSS APPLY STRING_SPLIT(COALESCE(p.Idiomas, N''), N',') s
    WHERE LEN(LTRIM(RTRIM(s.value))) BETWEEN 2 AND 50
      AND NOT EXISTS (
          SELECT 1 FROM dbo.IdiomasPerfil i WHERE i.PerfilLaboralId = p.Id
      );

    INSERT dbo.IdiomasPerfil(PerfilLaboralId, Nombre)
    SELECT p.Id, LTRIM(RTRIM(s.value))
    FROM dbo.PerfilesLaborales p
    CROSS APPLY STRING_SPLIT(COALESCE(p.Idiomas, N''), N',') s
    WHERE LEN(LTRIM(RTRIM(s.value))) BETWEEN 2 AND 50
      AND EXISTS (
          SELECT 1 FROM @PerfilesConIdiomasLegados m WHERE m.PerfilLaboralId = p.Id
      );

    UPDATE p
    SET Idiomas = NULL
    FROM dbo.PerfilesLaborales p
    WHERE EXISTS (
        SELECT 1 FROM @PerfilesConIdiomasLegados m WHERE m.PerfilLaboralId = p.Id
    );
END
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
  AND cg.Aceptado = 1
  -- V16: un talento contratado sale de la vitrina hasta que vuelva a publicarse.
  AND p.FechaContratacionUtc IS NULL;
GO
