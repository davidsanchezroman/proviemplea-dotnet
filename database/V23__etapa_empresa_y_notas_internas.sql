-- =============================================================================
-- PROVIEMPLEA - V23: ETAPAS DE LA EMPRESA Y NOTAS INTERNAS (T-04)
-- - SolicitudesTalento.EtapaEmpresa: avance que registra la empresa sobre un caso
--   derivado (Contactado, Entrevista, Seleccionado). No es un estado nuevo: el
--   estado sigue siendo DerivadoEmpresa y la etapa se conserva al cerrar o colocar
--   (sirve de resultado en la bandeja OMIL). "No seleccionado" cierra el caso
--   (CerradoSinColocacion) y no necesita etapa propia.
-- - NotasInternasEmpresa: notas privadas de la empresa por caso; no las ve la
--   OMIL ni el vecino. La empresa se obtiene de la solicitud (3FN).
-- Compatible con SQL Server 2019. Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;   -- SolicitudesTalento tiene un índice filtrado
GO

IF COL_LENGTH(N'dbo.SolicitudesTalento', N'EtapaEmpresa') IS NULL
    ALTER TABLE dbo.SolicitudesTalento ADD EtapaEmpresa NVARCHAR(20) NULL;
GO

IF OBJECT_ID(N'CK_SolicitudesTalento_EtapaEmpresa', N'C') IS NULL
    ALTER TABLE dbo.SolicitudesTalento WITH CHECK
    ADD CONSTRAINT CK_SolicitudesTalento_EtapaEmpresa
    CHECK (EtapaEmpresa IS NULL OR (EtapaEmpresa IN (N'Contactado', N'Entrevista', N'Seleccionado')
        AND Estado IN (N'DerivadoEmpresa', N'Colocado', N'CerradoSinColocacion')));
GO

IF OBJECT_ID(N'dbo.NotasInternasEmpresa', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.NotasInternasEmpresa (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_NotasInternasEmpresa PRIMARY KEY,
        IdSolicitud INT NOT NULL,
        AutorUsuarioId INT NOT NULL,
        Texto NVARCHAR(1000) NOT NULL,
        FechaUtc DATETIMEOFFSET(7) NOT NULL
            CONSTRAINT DF_NotasInternasEmpresa_FechaUtc
            DEFAULT TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00'),
        CONSTRAINT FK_NotasInternasEmpresa_Solicitud
            FOREIGN KEY (IdSolicitud) REFERENCES dbo.SolicitudesTalento(Id),
        CONSTRAINT FK_NotasInternasEmpresa_Autor
            FOREIGN KEY (AutorUsuarioId) REFERENCES dbo.Usuarios(Id),
        CONSTRAINT CK_NotasInternasEmpresa_Texto
            CHECK (LEN(LTRIM(RTRIM(Texto))) >= 3)
    );
    CREATE INDEX IX_NotasInternasEmpresa_Solicitud_Fecha
        ON dbo.NotasInternasEmpresa(IdSolicitud, FechaUtc, Id);
END
GO
