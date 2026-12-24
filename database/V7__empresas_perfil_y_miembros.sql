-- =============================================================================
-- PROVIEMPLEA - V7: PERFIL CORPORATIVO Y SUBUSUARIOS DE EMPRESA (PB_10, RF_03)
-- - Empresas: tipo de empresa, beneficios, dominio de correo corporativo y fecha.
-- - UsuariosEmpresa: usuarios (administrador y reclutadores de RR.HH.) de cada
--   empresa. Un usuario pertenece como máximo a una empresa.
--   FK a Empresas en NO ACTION: Usuarios -> Empresas ya es CASCADE y SQL Server
--   no admite dos rutas de cascada hacia la misma tabla.
-- Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

IF COL_LENGTH(N'dbo.Empresas', N'TipoEmpresa') IS NULL
    ALTER TABLE dbo.Empresas ADD TipoEmpresa NVARCHAR(30) NULL;
GO

IF OBJECT_ID(N'CK_Empresas_TipoEmpresa', N'C') IS NULL
    ALTER TABLE dbo.Empresas WITH CHECK
    ADD CONSTRAINT CK_Empresas_TipoEmpresa
    CHECK (TipoEmpresa IN (N'Micro', N'Pequeña', N'Mediana', N'Grande', N'Sin fines de lucro', N'Pública'));
GO

IF COL_LENGTH(N'dbo.Empresas', N'Beneficios') IS NULL
    ALTER TABLE dbo.Empresas ADD Beneficios NVARCHAR(500) NULL;
GO

IF COL_LENGTH(N'dbo.Empresas', N'DominioCorreo') IS NULL
    ALTER TABLE dbo.Empresas ADD DominioCorreo NVARCHAR(100) NULL;
GO

IF COL_LENGTH(N'dbo.Empresas', N'FechaRegistro') IS NULL
    ALTER TABLE dbo.Empresas ADD FechaRegistro DATETIME2 NOT NULL
        CONSTRAINT DF_Empresas_FechaRegistro DEFAULT SYSUTCDATETIME();
GO

IF OBJECT_ID(N'dbo.UsuariosEmpresa', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UsuariosEmpresa (
        UsuarioId INT NOT NULL,
        EmpresaId INT NOT NULL,
        Rol NVARCHAR(20) NOT NULL,
        FechaAlta DATETIME2 NOT NULL CONSTRAINT DF_UsuariosEmpresa_FechaAlta DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_UsuariosEmpresa PRIMARY KEY (UsuarioId),
        CONSTRAINT FK_UsuariosEmpresa_Usuarios FOREIGN KEY (UsuarioId) REFERENCES dbo.Usuarios(Id) ON DELETE CASCADE,
        CONSTRAINT FK_UsuariosEmpresa_Empresas FOREIGN KEY (EmpresaId) REFERENCES dbo.Empresas(Id),
        CONSTRAINT CK_UsuariosEmpresa_Rol CHECK (Rol IN ('Administrador', 'Reclutador'))
    );
    CREATE INDEX IX_UsuariosEmpresa_EmpresaId ON dbo.UsuariosEmpresa(EmpresaId);
END
GO

-- Empresas creadas antes de V7: su usuario dueño pasa a ser Administrador.
INSERT dbo.UsuariosEmpresa (UsuarioId, EmpresaId, Rol)
SELECT e.UsuarioId, e.Id, 'Administrador'
FROM dbo.Empresas e
WHERE NOT EXISTS (SELECT 1 FROM dbo.UsuariosEmpresa ue WHERE ue.UsuarioId = e.UsuarioId);
GO
