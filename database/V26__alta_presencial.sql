-- =============================================================================
-- PROVIEMPLEA - V26: ALTA PRESENCIAL POR LA OMIL (T-07)
-- - Usuarios.Email admite NULL: una persona atendida en la oficina puede no tener
--   correo. Sin correo no puede ingresar y la OMIL gestiona su perfil.
--   El UNIQUE original solo admitiría un NULL: se cambia por un índice único filtrado.
-- - Usuarios.DebeCambiarClave: clave temporal entregada por la OMIL; la API no
--   permite usar la cuenta hasta cambiarla.
-- - Usuarios.CreadoPorAdminId: ejecutivo que creó la cuenta (NULL = registro propio).
-- - Consentimientos.Respaldo: dónde quedó el documento firmado (NULL = aceptado en línea).
-- Desde esta versión, todo INSERT/UPDATE/DELETE en Usuarios exige QUOTED_IDENTIFIER ON
-- (por el índice filtrado); en sqlcmd se activa con -I.
-- Compatible con SQL Server 2019. Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- V1 creó el UNIQUE sin nombre: hay que buscarlo.
DECLARE @unico SYSNAME = (
    SELECT TOP (1) k.name
    FROM sys.key_constraints k
    JOIN sys.index_columns ic ON ic.object_id = k.parent_object_id AND ic.index_id = k.unique_index_id
    JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE k.parent_object_id = OBJECT_ID(N'dbo.Usuarios') AND k.type = 'UQ' AND c.name = N'Email');
IF @unico IS NOT NULL
BEGIN
    DECLARE @sql NVARCHAR(400) = N'ALTER TABLE dbo.Usuarios DROP CONSTRAINT ' + QUOTENAME(@unico) + N';';
    EXEC sp_executesql @sql;
END
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Usuarios') AND name = N'Email' AND is_nullable = 0)
    ALTER TABLE dbo.Usuarios ALTER COLUMN Email NVARCHAR(100) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Usuarios') AND name = N'UX_Usuarios_Email')
    CREATE UNIQUE INDEX UX_Usuarios_Email ON dbo.Usuarios(Email) WHERE Email IS NOT NULL;
GO

IF COL_LENGTH(N'dbo.Usuarios', N'DebeCambiarClave') IS NULL
    ALTER TABLE dbo.Usuarios ADD DebeCambiarClave BIT NOT NULL
        CONSTRAINT DF_Usuarios_DebeCambiarClave DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.Usuarios', N'CreadoPorAdminId') IS NULL
    ALTER TABLE dbo.Usuarios ADD CreadoPorAdminId INT NULL
        CONSTRAINT FK_Usuarios_CreadoPorAdmin FOREIGN KEY REFERENCES dbo.Usuarios(Id);
GO

IF COL_LENGTH(N'dbo.Consentimientos', N'Respaldo') IS NULL
    ALTER TABLE dbo.Consentimientos ADD Respaldo NVARCHAR(200) NULL;
GO
