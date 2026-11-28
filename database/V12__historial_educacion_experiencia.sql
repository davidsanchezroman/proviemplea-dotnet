-- =============================================================================
-- PROVIEMPLEA - V12: HISTORIAL MULTIPLE DE ESTUDIOS Y EXPERIENCIAS (RF_02)
-- Los nombres de instituciones y empresas son privados del vecino. La vista solo
-- publica títulos/cargos, descripción y años, sin identificadores personales.
-- Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

IF OBJECT_ID(N'dbo.AntecedentesEducacionales', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AntecedentesEducacionales (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        PerfilLaboralId INT NOT NULL,
        Titulo NVARCHAR(120) NOT NULL,
        NivelEducacional NVARCHAR(20) NOT NULL,
        Institucion NVARCHAR(120) NOT NULL,
        FechaInicio DATE NOT NULL,
        FechaTermino DATE NULL,
        EnCurso BIT NOT NULL DEFAULT 0,
        CONSTRAINT FK_AntecedentesEducacionales_Perfil
            FOREIGN KEY (PerfilLaboralId) REFERENCES dbo.PerfilesLaborales(Id) ON DELETE CASCADE,
        CONSTRAINT CK_AntecedentesEducacionales_Nivel
            CHECK (NivelEducacional IN (N'Básica', N'Media', N'Técnica', N'Universitaria', N'Postgrado')),
        CONSTRAINT CK_AntecedentesEducacionales_Fechas
            CHECK (FechaTermino IS NULL OR FechaTermino >= FechaInicio),
        CONSTRAINT CK_AntecedentesEducacionales_EnCurso
            CHECK (EnCurso = 0 OR FechaTermino IS NULL)
    );
    CREATE INDEX IX_AntecedentesEducacionales_Perfil_Fecha
        ON dbo.AntecedentesEducacionales(PerfilLaboralId, FechaInicio DESC);
END
GO

IF OBJECT_ID(N'dbo.ExperienciasLaborales', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExperienciasLaborales (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        PerfilLaboralId INT NOT NULL,
        Cargo NVARCHAR(120) NOT NULL,
        Empresa NVARCHAR(120) NOT NULL,
        Descripcion NVARCHAR(1200) NULL,
        FechaInicio DATE NOT NULL,
        FechaTermino DATE NULL,
        ActualmenteTrabajando BIT NOT NULL DEFAULT 0,
        CONSTRAINT FK_ExperienciasLaborales_Perfil
            FOREIGN KEY (PerfilLaboralId) REFERENCES dbo.PerfilesLaborales(Id) ON DELETE CASCADE,
        CONSTRAINT CK_ExperienciasLaborales_Fechas
            CHECK (FechaTermino IS NULL OR FechaTermino >= FechaInicio),
        CONSTRAINT CK_ExperienciasLaborales_Actual
            CHECK (ActualmenteTrabajando = 0 OR FechaTermino IS NULL)
    );
    CREATE INDEX IX_ExperienciasLaborales_Perfil_Fecha
        ON dbo.ExperienciasLaborales(PerfilLaboralId, FechaInicio DESC);
END
GO

CREATE OR ALTER VIEW dbo.vw_cv_ciego
AS
SELECT
    CONCAT('TAL-', RIGHT(CONCAT('000000', p.Id), 6)) AS CodigoTalento,
    p.CarreraOcupacion     COLLATE Latin1_General_CI_AI AS CarreraOcupacion,
    p.NivelEducacional     COLLATE Latin1_General_CI_AI AS NivelEducacional,
    p.AnosExperiencia,
    p.CompetenciasTecnicas COLLATE Latin1_General_CI_AI AS CompetenciasTecnicas,
    p.Idiomas              COLLATE Latin1_General_CI_AI AS Idiomas,
    COALESCE((
        SELECT
            a.Titulo COLLATE Latin1_General_CI_AI AS Titulo,
            a.NivelEducacional COLLATE Latin1_General_CI_AI AS NivelEducacional,
            YEAR(a.FechaInicio) AS AnioInicio,
            YEAR(a.FechaTermino) AS AnioTermino,
            a.EnCurso
        FROM dbo.AntecedentesEducacionales AS a
        WHERE a.PerfilLaboralId = p.Id
        ORDER BY a.FechaInicio DESC, a.Id DESC
        FOR JSON PATH, INCLUDE_NULL_VALUES
    ), N'[]') AS AntecedentesEducacionalesJson,
    COALESCE((
        SELECT
            e.Cargo COLLATE Latin1_General_CI_AI AS Cargo,
            YEAR(e.FechaInicio) AS AnioInicio,
            YEAR(e.FechaTermino) AS AnioTermino,
            e.ActualmenteTrabajando
        FROM dbo.ExperienciasLaborales AS e
        WHERE e.PerfilLaboralId = p.Id
        ORDER BY e.FechaInicio DESC, e.Id DESC
        FOR JSON PATH, INCLUDE_NULL_VALUES
    ), N'[]') AS ExperienciasLaboralesJson,
    p.DiscapacidadLey21015,
    CASE
        WHEN p.PretensionRenta IS NULL      THEN 0
        WHEN p.PretensionRenta <  500000    THEN 1
        WHEN p.PretensionRenta <  800000    THEN 2
        WHEN p.PretensionRenta < 1200000    THEN 3
        WHEN p.PretensionRenta < 1800000    THEN 4
        ELSE 5
    END AS RangoRentaOrden,
    CASE
        WHEN p.PretensionRenta IS NULL      THEN N'No informada'
        WHEN p.PretensionRenta <  500000    THEN N'Menos de $500.000'
        WHEN p.PretensionRenta <  800000    THEN N'$500.000 - $799.999'
        WHEN p.PretensionRenta < 1200000    THEN N'$800.000 - $1.199.999'
        WHEN p.PretensionRenta < 1800000    THEN N'$1.200.000 - $1.799.999'
        ELSE N'$1.800.000 o más'
    END AS RangoRenta
FROM dbo.PerfilesLaborales AS p
INNER JOIN dbo.Usuarios AS u ON u.Id = p.UsuarioId
WHERE u.TipoUsuario = 'Vecino'
  AND u.Activo = 1
  AND u.EstadoValidacion = 'Aprobada';
GO
