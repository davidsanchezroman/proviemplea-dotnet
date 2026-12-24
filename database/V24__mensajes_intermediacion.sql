-- =============================================================================
-- PROVIEMPLEA - V24: MENSAJES EMPRESA <-> OMIL POR CASO (T-05, RF_09)
-- Conversación de cada solicitud entre la empresa y la OMIL. El vecino no
-- participa. LeidoUtc lo fija el otro rol al abrir la conversación.
-- La API filtra los mensajes OMIL -> empresa con DetectorPii: la empresa nunca
-- recibe nombre, correo ni teléfono del vecino.
-- Compatible con SQL Server 2019. Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.MensajesIntermediacion', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MensajesIntermediacion (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_MensajesIntermediacion PRIMARY KEY,
        IdSolicitud INT NOT NULL,
        RemitenteUsuarioId INT NOT NULL,
        RolRemitente NVARCHAR(20) NOT NULL,
        Contenido NVARCHAR(2000) NOT NULL,
        FechaEnvioUtc DATETIMEOFFSET(7) NOT NULL
            CONSTRAINT DF_MensajesIntermediacion_FechaEnvioUtc
            DEFAULT TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00'),
        LeidoUtc DATETIMEOFFSET(7) NULL,
        CONSTRAINT FK_MensajesIntermediacion_Solicitud
            FOREIGN KEY (IdSolicitud) REFERENCES dbo.SolicitudesTalento(Id),
        CONSTRAINT FK_MensajesIntermediacion_Remitente
            FOREIGN KEY (RemitenteUsuarioId) REFERENCES dbo.Usuarios(Id),
        CONSTRAINT CK_MensajesIntermediacion_RolRemitente
            CHECK (RolRemitente IN (N'Empresa', N'AdminOMIL')),
        CONSTRAINT CK_MensajesIntermediacion_Contenido
            CHECK (LEN(LTRIM(RTRIM(Contenido))) >= 2)
    );
    CREATE INDEX IX_MensajesIntermediacion_Solicitud_Fecha
        ON dbo.MensajesIntermediacion(IdSolicitud, FechaEnvioUtc, Id);
END
GO
