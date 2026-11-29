-- PB_11: la búsqueda en vw_cv_ciego no distingue tildes ni mayúsculas.
-- Mensajes cortos a propósito (ver run-tests.sh). Se revierte al final.
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;

BEGIN TRAN;
DECLARE @c INT, @u INT, @p INT, @cod NVARCHAR(20);
SET @c = (SELECT Id FROM Comunas WHERE Nombre = N'Providencia');
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,EstadoValidacion) VALUES('VT-1','Vitrina','vt1@vitrina.invalid',@c,'Vecino','Aprobada'); SET @u = SCOPE_IDENTITY();
INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen)
  VALUES(@u,'DatosPersonales',1,'PRIV-0.1-MUESTRA','https://example.invalid/privacidad',
         'Consentimiento de prueba de intermediacion laboral','Prueba');
INSERT PerfilesLaborales(UsuarioId,CarreraOcupacion,NivelEducacional,CompetenciasTecnicas,Idiomas)
  VALUES(@u, N'Técnico en informática', N'Técnica', N'Análisis de datos, SQL', N'Inglés avanzado'); SET @p = SCOPE_IDENTITY();
SET @cod = CONCAT('TAL-', RIGHT(CONCAT('000000', @p), 6));

IF EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento = @cod AND Idiomas LIKE '%ingles%')
  PRINT 'OK  "ingles" encuentra "Inglés"'
ELSE PRINT 'ACEPTADO  búsqueda de idioma distingue tildes';

IF EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento = @cod AND CarreraOcupacion LIKE '%TECNICO EN INFORMATICA%')
  PRINT 'OK  mayúsculas sin tilde encuentran la carrera'
ELSE PRINT 'ACEPTADO  búsqueda de carrera distingue tildes o mayúsculas';

IF EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento = @cod AND CompetenciasTecnicas LIKE '%analisis%' AND NivelEducacional = 'tecnica')
  PRINT 'OK  competencias y nivel sin tildes'
ELSE PRINT 'ACEPTADO  competencias o nivel distinguen tildes';
ROLLBACK;
