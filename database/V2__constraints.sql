-- =============================================================================
-- PROVIEMPLEA - V2: RESTRICCIONES DE RANGO EN COLUMNAS NUMÉRICAS
-- Idempotente: cada CHECK se crea solo si no existe.
-- WITH CHECK valida las filas existentes y deja la restricción como confiable.
-- =============================================================================

USE ProviEmpleaDB;
GO

-- Porcentaje de compatibilidad IA (PB_17): 0 a 100
IF OBJECT_ID(N'CK_Postulaciones_PorcentajeCompatibilidad', N'C') IS NULL
    ALTER TABLE Postulaciones WITH CHECK
    ADD CONSTRAINT CK_Postulaciones_PorcentajeCompatibilidad
    CHECK (PorcentajeCompatibilidad BETWEEN 0 AND 100);
GO

-- Años de experiencia: no negativos
IF OBJECT_ID(N'CK_PerfilesLaborales_AnosExperiencia', N'C') IS NULL
    ALTER TABLE PerfilesLaborales WITH CHECK
    ADD CONSTRAINT CK_PerfilesLaborales_AnosExperiencia
    CHECK (AnosExperiencia >= 0);
GO

-- Pretensión de renta: no negativa (NULL permitido)
IF OBJECT_ID(N'CK_PerfilesLaborales_PretensionRenta', N'C') IS NULL
    ALTER TABLE PerfilesLaborales WITH CHECK
    ADD CONSTRAINT CK_PerfilesLaborales_PretensionRenta
    CHECK (PretensionRenta >= 0);
GO

-- Renta ofrecida: no negativa (NULL permitido)
IF OBJECT_ID(N'CK_OfertasLaborales_RentaOfrecida', N'C') IS NULL
    ALTER TABLE OfertasLaborales WITH CHECK
    ADD CONSTRAINT CK_OfertasLaborales_RentaOfrecida
    CHECK (RentaOfrecida >= 0);
GO
