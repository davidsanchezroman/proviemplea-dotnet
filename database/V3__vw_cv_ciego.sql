-- =============================================================================
-- PROVIEMPLEA - V3: VISTA ANONIMIZADA vw_cv_ciego (PB_05)
-- Expone solo el código de talento y datos laborales. Sin PII: no incluye Run,
-- NombreCompleto, Email, Telefono, Direccion, Comuna ni UsuarioId.
-- Solo vecinos activos. La renta se muestra por rango, no el monto exacto.
-- Idempotente: CREATE OR ALTER.
-- =============================================================================

USE ProviEmpleaDB;
GO

CREATE OR ALTER VIEW dbo.vw_cv_ciego
AS
SELECT
    CONCAT('TAL-', RIGHT(CONCAT('000000', p.Id), 6)) AS CodigoTalento,
    p.CarreraOcupacion,
    p.NivelEducacional,
    p.AnosExperiencia,
    p.CompetenciasTecnicas,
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
