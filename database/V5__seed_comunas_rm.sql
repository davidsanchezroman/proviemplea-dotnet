-- =============================================================================
-- PROVIEMPLEA - V5: CATÁLOGO REGIÓN METROPOLITANA Y SUS 52 COMUNAS
-- Necesario para registrar usuarios (Usuarios.ComunaId es obligatorio).
-- Providencia se marca con EsProvidencia = 1. Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

SET NOCOUNT ON;

DECLARE @region NVARCHAR(100) = N'Metropolitana de Santiago';

IF NOT EXISTS (SELECT 1 FROM dbo.Regiones WHERE Nombre = @region)
    INSERT dbo.Regiones (Nombre) VALUES (@region);

DECLARE @regionId INT = (SELECT Id FROM dbo.Regiones WHERE Nombre = @region);

INSERT dbo.Comunas (RegionId, Nombre, EsProvidencia)
SELECT @regionId, c.Nombre, CASE WHEN c.Nombre = N'Providencia' THEN 1 ELSE 0 END
FROM (VALUES
    (N'Alhué'), (N'Buin'), (N'Calera de Tango'), (N'Cerrillos'), (N'Cerro Navia'),
    (N'Colina'), (N'Conchalí'), (N'Curacaví'), (N'El Bosque'), (N'El Monte'),
    (N'Estación Central'), (N'Huechuraba'), (N'Independencia'), (N'Isla de Maipo'), (N'La Cisterna'),
    (N'La Florida'), (N'La Granja'), (N'La Pintana'), (N'La Reina'), (N'Lampa'),
    (N'Las Condes'), (N'Lo Barnechea'), (N'Lo Espejo'), (N'Lo Prado'), (N'Macul'),
    (N'Maipú'), (N'María Pinto'), (N'Melipilla'), (N'Ñuñoa'), (N'Padre Hurtado'),
    (N'Paine'), (N'Pedro Aguirre Cerda'), (N'Peñaflor'), (N'Peñalolén'), (N'Pirque'),
    (N'Providencia'), (N'Pudahuel'), (N'Puente Alto'), (N'Quilicura'), (N'Quinta Normal'),
    (N'Recoleta'), (N'Renca'), (N'San Bernardo'), (N'San Joaquín'), (N'San José de Maipo'),
    (N'San Miguel'), (N'San Pedro'), (N'San Ramón'), (N'Santiago'), (N'Talagante'),
    (N'Tiltil'), (N'Vitacura')
) AS c(Nombre)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.Comunas x WHERE x.RegionId = @regionId AND x.Nombre = c.Nombre
);
GO
