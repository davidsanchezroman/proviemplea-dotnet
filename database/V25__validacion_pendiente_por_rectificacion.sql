-- =============================================================================
-- PROVIEMPLEA - V25: HISTORIAL DE VALIDACIÓN ADMITE "PENDIENTE" (T-06)
-- Cuando la OMIL rectifica la comuna de un vecino aprobado, la cuenta vuelve a
-- Pendiente para revalidar su residencia. Ese cambio debe quedar en el mismo
-- historial que ve la OMIL en la ficha (quién, cuándo y por qué), por eso
-- EstadoNuevo admite 'Pendiente'. CK_ValidacionesCuenta_MotivoRechazo ya exige
-- un motivo de 10 o más caracteres para todo estado distinto de 'Aprobada'.
-- Compatible con SQL Server 2019. Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

IF EXISTS (SELECT 1 FROM sys.check_constraints
           WHERE name = N'CK_ValidacionesCuenta_EstadoNuevo'
             AND definition NOT LIKE N'%Pendiente%')
    ALTER TABLE dbo.ValidacionesCuenta DROP CONSTRAINT CK_ValidacionesCuenta_EstadoNuevo;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_ValidacionesCuenta_EstadoNuevo')
    ALTER TABLE dbo.ValidacionesCuenta ADD CONSTRAINT CK_ValidacionesCuenta_EstadoNuevo
        CHECK (EstadoNuevo IN ('Aprobada', 'Rechazada', 'Pendiente'));
GO
