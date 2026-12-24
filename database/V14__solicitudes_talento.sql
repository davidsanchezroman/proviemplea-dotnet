-- PROVIEMPLEA - V14: solicitudes de información de talentos a la OMIL.
-- Una empresa puede tener como máximo una solicitud activa por talento.
-- Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

IF OBJECT_ID(N'dbo.SolicitudesTalento', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SolicitudesTalento (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SolicitudesTalento PRIMARY KEY,
        EmpresaId INT NOT NULL,
        PerfilLaboralId INT NOT NULL,
        FechaSolicitudUtc DATETIMEOFFSET(7) NOT NULL
            CONSTRAINT DF_SolicitudesTalento_FechaSolicitudUtc
            DEFAULT TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00'),
        Estado NVARCHAR(30) NOT NULL
            CONSTRAINT DF_SolicitudesTalento_Estado DEFAULT N'Pendiente OMIL',
        ProcesoActivo BIT NOT NULL
            CONSTRAINT DF_SolicitudesTalento_ProcesoActivo DEFAULT 1,
        CONSTRAINT FK_SolicitudesTalento_Empresas
            FOREIGN KEY (EmpresaId) REFERENCES dbo.Empresas(Id),
        CONSTRAINT FK_SolicitudesTalento_Perfiles
            FOREIGN KEY (PerfilLaboralId) REFERENCES dbo.PerfilesLaborales(Id)
    );
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.SolicitudesTalento')
      AND name = N'UX_SolicitudesTalento_Empresa_Perfil_Activo'
)
BEGIN
    CREATE UNIQUE INDEX UX_SolicitudesTalento_Empresa_Perfil_Activo
        ON dbo.SolicitudesTalento(EmpresaId, PerfilLaboralId)
        WHERE ProcesoActivo = 1;
END
GO
