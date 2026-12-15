-- =============================================================================
-- PROVIEMPLEA - V27: ENTREGA DEL CONTACTO DEL TALENTO A LA EMPRESA DERIVADA
-- - Consentimientos.Tipo admite 'ContactoEmpresas': autorización separada, voluntaria
--   y revocable para entregar nombre, correo y teléfono a las empresas a las que la
--   OMIL derive al talento.
-- - SolicitudesTalento.ContactoCompartidoUtc / ContactoCompartidoPorId: cuándo y qué
--   ejecutivo compartió el contacto. Los datos no se copian: se leen de Usuarios solo
--   mientras el caso siga derivado y la autorización vigente.
-- Compatible con SQL Server 2019. Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF EXISTS (SELECT 1 FROM sys.check_constraints
           WHERE name = N'CK_Consentimientos_Tipo' AND definition NOT LIKE N'%ContactoEmpresas%')
    ALTER TABLE dbo.Consentimientos DROP CONSTRAINT CK_Consentimientos_Tipo;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Consentimientos_Tipo')
    ALTER TABLE dbo.Consentimientos ADD CONSTRAINT CK_Consentimientos_Tipo
        CHECK (Tipo IN (N'DatosPersonales', N'InclusionLaboral', N'ContactoEmpresas'));
GO

IF COL_LENGTH(N'dbo.SolicitudesTalento', N'ContactoCompartidoUtc') IS NULL
    ALTER TABLE dbo.SolicitudesTalento ADD ContactoCompartidoUtc DATETIMEOFFSET(7) NULL;
GO

IF COL_LENGTH(N'dbo.SolicitudesTalento', N'ContactoCompartidoPorId') IS NULL
    ALTER TABLE dbo.SolicitudesTalento ADD ContactoCompartidoPorId INT NULL
        CONSTRAINT FK_SolicitudesTalento_ContactoCompartidoPor FOREIGN KEY REFERENCES dbo.Usuarios(Id);
GO

-- Fecha y responsable van juntos, y solo desde la derivación.
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_SolicitudesTalento_ContactoCompartido')
    ALTER TABLE dbo.SolicitudesTalento ADD CONSTRAINT CK_SolicitudesTalento_ContactoCompartido CHECK (
        (ContactoCompartidoUtc IS NULL AND ContactoCompartidoPorId IS NULL)
        OR (ContactoCompartidoUtc IS NOT NULL AND ContactoCompartidoPorId IS NOT NULL
            AND Estado IN (N'DerivadoEmpresa', N'Colocado', N'CerradoSinColocacion')));
GO
