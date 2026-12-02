-- PROVIEMPLEA - V15: fecha de autorización de liberación de contacto.
-- Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

IF COL_LENGTH(N'dbo.SolicitudesTalento', N'FechaAutorizacionUtc') IS NULL
    ALTER TABLE dbo.SolicitudesTalento ADD FechaAutorizacionUtc DATETIMEOFFSET(7) NULL;
GO
