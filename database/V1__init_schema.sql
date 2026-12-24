-- =============================================================================
-- PROVIEMPLEA - SCRIPT DDL COMPLETO Y NORMALIZADO (SQL SERVER 2022)
-- MÓDULOS: CATÁLOGOS, NÚCLEO, OPERATIVO Y AUDITORÍA OMIL
-- =============================================================================

USE master;
GO

IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = N'ProviEmpleaDB')
BEGIN
    CREATE DATABASE ProviEmpleaDB;
END
GO

USE ProviEmpleaDB;
GO

-- -----------------------------------------------------------------------------
-- MÓDULO 1: TABLAS MAESTRAS Y CATÁLOGOS
-- -----------------------------------------------------------------------------

-- 1.1 Regiones
CREATE TABLE Regiones (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Nombre NVARCHAR(100) NOT NULL UNIQUE
);
GO

-- 1.2 Comunas
CREATE TABLE Comunas (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    RegionId INT NOT NULL,
    Nombre NVARCHAR(100) NOT NULL,
    EsProvidencia BIT NOT NULL DEFAULT 0, -- Permite priorizar/identificar vecinos de la comuna
    CONSTRAINT FK_Comunas_Regiones FOREIGN KEY (RegionId) REFERENCES Regiones(Id)
);
GO

-- 1.3 Categorías / Rubros de Empleo
CREATE TABLE CategoriasEmpleo (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Nombre NVARCHAR(100) NOT NULL UNIQUE,
    Descripcion NVARCHAR(250) NULL
);
GO

-- -----------------------------------------------------------------------------
-- MÓDULO 2: NÚCLEO Y PERFILES DE USUARIO
-- -----------------------------------------------------------------------------

-- 2.1 Usuarios (Autenticación y PII)
CREATE TABLE Usuarios (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Run NVARCHAR(20) NOT NULL UNIQUE,
    NombreCompleto NVARCHAR(150) NOT NULL,
    Email NVARCHAR(100) NOT NULL UNIQUE,
    Telefono NVARCHAR(20) NULL,
    Direccion NVARCHAR(250) NULL,
    ComunaId INT NOT NULL,
    TipoUsuario NVARCHAR(20) NOT NULL CHECK (TipoUsuario IN ('Vecino', 'Empresa', 'AdminOMIL')),
    FechaRegistro DATETIME NOT NULL DEFAULT GETDATE(),
    Activo BIT NOT NULL DEFAULT 1,
    CONSTRAINT FK_Usuarios_Comunas FOREIGN KEY (ComunaId) REFERENCES Comunas(Id)
);
GO

-- 2.2 PerfilesLaborales (Base para el CV Ciego - Sin PII)
CREATE TABLE PerfilesLaborales (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    UsuarioId INT NOT NULL UNIQUE,
    CarreraOcupacion NVARCHAR(100) NOT NULL,
    NivelEducacional NVARCHAR(50) NOT NULL,
    AnosExperiencia INT NOT NULL DEFAULT 0,
    PretensionRenta DECIMAL(18,2) NULL,
    CompetenciasTecnicas NVARCHAR(MAX) NULL,
    DiscapacidadLey21015 BIT NOT NULL DEFAULT 0,
    CONSTRAINT FK_PerfilesLaborales_Usuarios FOREIGN KEY (UsuarioId) REFERENCES Usuarios(Id) ON DELETE CASCADE
);
GO

-- 2.3 Empresas
CREATE TABLE Empresas (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    UsuarioId INT NOT NULL UNIQUE,
    RutEmpresa NVARCHAR(20) NOT NULL UNIQUE,
    RazonSocial NVARCHAR(150) NOT NULL,
    SectorIndustrialId INT NOT NULL,
    EstadoValidacion NVARCHAR(20) NOT NULL CHECK (EstadoValidacion IN ('Pendiente', 'Aprobada', 'Rechazada')) DEFAULT 'Pendiente',
    CONSTRAINT FK_Empresas_Usuarios FOREIGN KEY (UsuarioId) REFERENCES Usuarios(Id) ON DELETE CASCADE,
    CONSTRAINT FK_Empresas_Categorias FOREIGN KEY (SectorIndustrialId) REFERENCES CategoriasEmpleo(Id)
);
GO

-- -----------------------------------------------------------------------------
-- MÓDULO 3: OPERACIÓN, OFERTAS E INTEGRACIÓN IA (PB_17)
-- -----------------------------------------------------------------------------

-- 3.1 Ofertas Laborales
CREATE TABLE OfertasLaborales (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    EmpresaId INT NOT NULL,
    CategoriaId INT NOT NULL,
    ComunaId INT NOT NULL,
    Titulo NVARCHAR(150) NOT NULL,
    Descripcion NVARCHAR(MAX) NOT NULL,
    RentaOfrecida DECIMAL(18,2) NULL,
    Activa BIT NOT NULL DEFAULT 1,
    FechaPublicacion DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_OfertasLaborales_Empresas FOREIGN KEY (EmpresaId) REFERENCES Empresas(Id) ON DELETE CASCADE,
    CONSTRAINT FK_OfertasLaborales_Categorias FOREIGN KEY (CategoriaId) REFERENCES CategoriasEmpleo(Id),
    CONSTRAINT FK_OfertasLaborales_Comunas FOREIGN KEY (ComunaId) REFERENCES Comunas(Id)
);
GO

-- 3.2 Postulaciones y Matching con IA Gemini / Fallback (PB_17)
CREATE TABLE Postulaciones (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    OfertaLaboralId INT NOT NULL,
    PerfilLaboralId INT NOT NULL,
    FechaPostulacion DATETIME NOT NULL DEFAULT GETDATE(),
    
    -- Campos específicos para el cálculo y auditoría de IA (PB_17)
    PorcentajeCompatibilidad DECIMAL(5,2) NOT NULL DEFAULT 0.00,
    MetodoEvaluacion NVARCHAR(30) NOT NULL CHECK (MetodoEvaluacion IN ('GeminiAI', 'FallbackLocal')) DEFAULT 'GeminiAI',
    DetalleAnalisisJson NVARCHAR(MAX) NULL,
    
    Estado NVARCHAR(30) NOT NULL CHECK (Estado IN ('Postulado', 'EnRevision', 'Preseleccionado', 'Rechazado')) DEFAULT 'Postulado',
    ComentariosOMIL NVARCHAR(MAX) NULL,

    CONSTRAINT FK_Postulaciones_Ofertas FOREIGN KEY (OfertaLaboralId) REFERENCES OfertasLaborales(Id),
    CONSTRAINT FK_Postulaciones_Perfiles FOREIGN KEY (PerfilLaboralId) REFERENCES PerfilesLaborales(Id),
    CONSTRAINT UQ_Postulacion_Unica UNIQUE (OfertaLaboralId, PerfilLaboralId)
);
GO

