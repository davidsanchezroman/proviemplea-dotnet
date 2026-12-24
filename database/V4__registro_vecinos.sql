-- =============================================================================
-- PROVIEMPLEA - V4: REGISTRO DE VECINOS Y COMPROBANTE DE RESIDENCIA (PB_08, RF_01)
-- - Usuarios.PasswordHash: hash de la contraseña (NULL solo en filas previas).
-- - Usuarios.EstadoValidacion: la cuenta queda 'Pendiente' hasta que la OMIL
--   la apruebe o rechace (PB_13).
-- - ComprobantesResidencia: metadatos del archivo; el archivo vive en disco.
-- Idempotente.
-- =============================================================================

USE ProviEmpleaDB;
GO

IF COL_LENGTH(N'dbo.Usuarios', N'PasswordHash') IS NULL
    ALTER TABLE dbo.Usuarios ADD PasswordHash NVARCHAR(256) NULL;
GO

IF COL_LENGTH(N'dbo.Usuarios', N'EstadoValidacion') IS NULL
    ALTER TABLE dbo.Usuarios ADD EstadoValidacion NVARCHAR(20) NOT NULL
        CONSTRAINT DF_Usuarios_EstadoValidacion DEFAULT 'Pendiente';
GO

IF OBJECT_ID(N'CK_Usuarios_EstadoValidacion', N'C') IS NULL
    ALTER TABLE dbo.Usuarios WITH CHECK
    ADD CONSTRAINT CK_Usuarios_EstadoValidacion
    CHECK (EstadoValidacion IN ('Pendiente', 'Aprobada', 'Rechazada'));
GO

IF OBJECT_ID(N'dbo.ComprobantesResidencia', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ComprobantesResidencia (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        UsuarioId INT NOT NULL,
        NombreArchivoOriginal NVARCHAR(255) NOT NULL,
        RutaAlmacenamiento NVARCHAR(400) NOT NULL,
        TipoContenido NVARCHAR(100) NOT NULL,
        TamanoBytes INT NOT NULL,
        FechaCarga DATETIME2 NOT NULL CONSTRAINT DF_ComprobantesResidencia_FechaCarga DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_ComprobantesResidencia_Usuarios FOREIGN KEY (UsuarioId) REFERENCES dbo.Usuarios(Id) ON DELETE CASCADE,
        CONSTRAINT UQ_ComprobantesResidencia_Ruta UNIQUE (RutaAlmacenamiento),
        CONSTRAINT CK_ComprobantesResidencia_TipoContenido CHECK (TipoContenido IN ('application/pdf', 'image/png', 'image/jpeg')),
        CONSTRAINT CK_ComprobantesResidencia_TamanoBytes CHECK (TamanoBytes BETWEEN 1 AND 5242880)
    );
    CREATE INDEX IX_ComprobantesResidencia_UsuarioId ON dbo.ComprobantesResidencia(UsuarioId);
END
GO
