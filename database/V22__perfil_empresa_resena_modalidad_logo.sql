-- =============================================================================
-- PROVIEMPLEA - V22: PERFIL CORPORATIVO AMPLIADO (T-01, RF-EMP-01)
-- - ResenaEmpresa: presentación de la empresa (la edita el Administrador).
-- - ModalidadContratacion: Contrato directo, EST u Outsourcing.
-- - LogoArchivo: nombre generado por el servidor del logo guardado en disco.
-- TipoEmpresa (V7) se conserva sin cambios. Compatible con SQL Server 2019.
-- Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

IF COL_LENGTH(N'dbo.Empresas', N'ResenaEmpresa') IS NULL
    ALTER TABLE dbo.Empresas ADD ResenaEmpresa NVARCHAR(1000) NULL;
GO

IF COL_LENGTH(N'dbo.Empresas', N'ModalidadContratacion') IS NULL
    ALTER TABLE dbo.Empresas ADD ModalidadContratacion NVARCHAR(30) NULL;
GO

IF OBJECT_ID(N'CK_Empresas_ModalidadContratacion', N'C') IS NULL
    ALTER TABLE dbo.Empresas WITH CHECK
    ADD CONSTRAINT CK_Empresas_ModalidadContratacion
    CHECK (ModalidadContratacion IN (N'Contrato directo', N'EST', N'Outsourcing'));
GO

IF COL_LENGTH(N'dbo.Empresas', N'LogoArchivo') IS NULL
    ALTER TABLE dbo.Empresas ADD LogoArchivo NVARCHAR(100) NULL;
GO
