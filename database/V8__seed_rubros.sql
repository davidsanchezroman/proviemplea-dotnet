-- =============================================================================
-- PROVIEMPLEA - V8: CATÁLOGO DE RUBROS (CategoriasEmpleo)
-- Necesario para registrar empresas (Empresas.SectorIndustrialId es obligatorio)
-- y, más adelante, para clasificar ofertas. Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

SET NOCOUNT ON;

INSERT dbo.CategoriasEmpleo (Nombre, Descripcion)
SELECT r.Nombre, r.Descripcion
FROM (VALUES
    (N'Tecnología e informática',     N'Desarrollo de software, soporte TI, redes y datos'),
    (N'Comercio y retail',            N'Tiendas, ventas y supermercados'),
    (N'Salud',                        N'Clínicas, centros médicos y farmacias'),
    (N'Educación',                    N'Colegios, institutos y capacitación'),
    (N'Construcción',                 N'Obras, ingeniería y mantención'),
    (N'Servicios financieros',        N'Bancos, seguros y contabilidad'),
    (N'Gastronomía y turismo',        N'Restaurantes, hotelería y turismo'),
    (N'Transporte y logística',       N'Bodegas, distribución y transporte'),
    (N'Manufactura e industria',      N'Producción y procesos industriales'),
    (N'Administración y oficina',     N'Gestión administrativa y secretariado'),
    (N'Atención al cliente',          N'Call center, recepción y servicio al cliente'),
    (N'Servicios profesionales',      N'Consultoría, legal, marketing y diseño'),
    (N'Sector público',               N'Organismos del Estado y municipios'),
    (N'Otro',                         N'Rubros no listados')
) AS r(Nombre, Descripcion)
WHERE NOT EXISTS (SELECT 1 FROM dbo.CategoriasEmpleo c WHERE c.Nombre = r.Nombre);
GO
