-- =============================================================================
-- PROVIEMPLEA - V10: AUDITORÍA DE VALIDACIONES DE CUENTAS (PB_13, RF_06)
-- Cada aprobación o rechazo de un vecino o una empresa por la OMIL queda registrado
-- con el administrador, la fecha y el motivo (obligatorio al rechazar).
-- CuentaId no tiene FK: apunta a Usuarios (vecino) o Empresas según TipoCuenta, y el
-- historial debe conservarse aunque la cuenta se elimine.
-- Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

IF OBJECT_ID(N'dbo.ValidacionesCuenta', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ValidacionesCuenta (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        TipoCuenta NVARCHAR(10) NOT NULL,
        CuentaId INT NOT NULL,
        EstadoNuevo NVARCHAR(20) NOT NULL,
        Motivo NVARCHAR(500) NULL,
        AdminId INT NOT NULL,
        Fecha DATETIME2 NOT NULL CONSTRAINT DF_ValidacionesCuenta_Fecha DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_ValidacionesCuenta_Admin FOREIGN KEY (AdminId) REFERENCES dbo.Usuarios(Id),
        CONSTRAINT CK_ValidacionesCuenta_TipoCuenta CHECK (TipoCuenta IN ('Vecino', 'Empresa')),
        CONSTRAINT CK_ValidacionesCuenta_EstadoNuevo CHECK (EstadoNuevo IN ('Aprobada', 'Rechazada')),
        CONSTRAINT CK_ValidacionesCuenta_MotivoRechazo
            CHECK (EstadoNuevo = 'Aprobada' OR (Motivo IS NOT NULL AND LEN(Motivo) >= 10))
    );
    CREATE INDEX IX_ValidacionesCuenta_Cuenta ON dbo.ValidacionesCuenta(TipoCuenta, CuentaId);
END
GO
