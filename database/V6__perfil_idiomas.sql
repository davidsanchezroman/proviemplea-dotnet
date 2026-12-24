-- =============================================================================
-- PROVIEMPLEA - V6: IDIOMAS Y FECHA DE ACTUALIZACIÓN DEL PERFIL (PB_09, RF_02)
-- - PerfilesLaborales.Idiomas: RF_04 los usa como filtro de la vitrina.
-- - PerfilesLaborales.FechaActualizacion: última edición del perfil.
-- - vw_cv_ciego expone Idiomas (dato profesional, sin PII).
-- Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

IF COL_LENGTH(N'dbo.PerfilesLaborales', N'Idiomas') IS NULL
    ALTER TABLE dbo.PerfilesLaborales ADD Idiomas NVARCHAR(600) NULL;
GO

IF COL_LENGTH(N'dbo.PerfilesLaborales', N'FechaActualizacion') IS NULL
    ALTER TABLE dbo.PerfilesLaborales ADD FechaActualizacion DATETIME2 NOT NULL
        CONSTRAINT DF_PerfilesLaborales_FechaActualizacion DEFAULT SYSUTCDATETIME();
GO

CREATE OR ALTER VIEW dbo.vw_cv_ciego
AS
SELECT
    CONCAT('TAL-', RIGHT(CONCAT('000000', p.Id), 6)) AS CodigoTalento,
    p.CarreraOcupacion,
    p.NivelEducacional,
    p.AnosExperiencia,
    p.CompetenciasTecnicas,
    p.Idiomas,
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
  AND u.Activo = 1;
GO
