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
INSERT PerfilesLaborales(UsuarioId,CarreraOcupacion,ResumenLaboral,NivelEducacional,CompetenciasTecnicas,DiscapacidadLey21015)
  VALUES(@u, N'Técnico en informática', N'Experiencia en desarrollo', N'Técnica', N'Análisis de datos, SQL', 1); SET @p = SCOPE_IDENTITY();
SET @cod = CONCAT('TAL-', RIGHT(CONCAT('000000', @p), 6));
INSERT IdiomasPerfil(PerfilLaboralId,Nombre,Nivel) VALUES(@p,N'Inglés',N'Avanzado');
INSERT AntecedentesEducacionales(PerfilLaboralId,Titulo,NivelEducacional,Institucion,FechaInicio,FechaTermino,EnCurso)
  VALUES(@p,N'Técnico en informática',N'Técnica',N'Institución privada','2018-03-01','2020-12-01',0);
INSERT ExperienciasLaborales(PerfilLaboralId,Cargo,Empresa,Descripcion,FechaInicio,FechaTermino,ActualmenteTrabajando)
  VALUES(@p,N'Analista',N'Empresa visible',N'Funciones de análisis','2021-01-01','2023-12-01',0);
INSERT CursosComplementarios(PerfilLaboralId,Nombre,AnioObtencion)
  VALUES(@p,N'Curso de SQL',2023);

IF EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento = @cod AND Idiomas LIKE '%ingles%')
  PRINT 'OK  "ingles" encuentra "Inglés"'
ELSE PRINT 'ACEPTADO  búsqueda de idioma distingue tildes';

IF EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento = @cod AND CarreraOcupacion LIKE '%TECNICO EN INFORMATICA%')
  PRINT 'OK  mayúsculas sin tilde encuentran la carrera'
ELSE PRINT 'ACEPTADO  búsqueda de carrera distingue tildes o mayúsculas';

IF EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento = @cod AND CompetenciasTecnicas LIKE '%analisis%' AND NivelEducacional = 'tecnica')
  PRINT 'OK  competencias y nivel sin tildes'
ELSE PRINT 'ACEPTADO  competencias o nivel distinguen tildes';

IF EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento = @cod
  AND ResumenLaboral = N'Experiencia en desarrollo'
  AND JSON_VALUE(IdiomasJson, '$[0].Nombre') = N'Inglés'
  AND JSON_VALUE(IdiomasJson, '$[0].Nivel') = N'Avanzado'
  AND JSON_VALUE(AntecedentesEducacionalesJson, '$[0].Carrera') = N'Técnico en informática'
  AND JSON_VALUE(AntecedentesEducacionalesJson, '$[0].AnioEgreso') = N'2020'
  AND JSON_VALUE(ExperienciasLaboralesJson, '$[0].Empresa') = N'Empresa visible'
  AND JSON_VALUE(ExperienciasLaboralesJson, '$[0].Descripcion') = N'Funciones de análisis'
  AND JSON_VALUE(CursosComplementariosJson, '$[0].Nombre') = N'Curso de SQL')
  PRINT 'OK  CV ciego contiene campos acordados';
ELSE PRINT 'ACEPTADO  faltan campos acordados en el CV ciego';

IF NOT EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento = @cod AND DiscapacidadLey21015 IS NOT NULL)
  PRINT 'OK  discapacidad oculta sin consentimiento explicito';
ELSE PRINT 'ACEPTADO  se expone discapacidad sin consentimiento';

INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen)
  VALUES(@u,'InclusionLaboral',1,'PRIV-0.1-MUESTRA','https://example.invalid/privacidad',
         'Consentimiento diferenciado de prueba','Prueba');
IF EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento = @cod AND DiscapacidadLey21015 = 1)
  PRINT 'OK  discapacidad visible con consentimiento vigente';
ELSE PRINT 'ACEPTADO  consentimiento vigente no permite mostrar discapacidad';

INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen)
  VALUES(@u,'InclusionLaboral',0,'PRIV-0.1-MUESTRA','https://example.invalid/privacidad',
         'Revocacion de prueba','Prueba');
IF NOT EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento = @cod AND DiscapacidadLey21015 IS NOT NULL)
  PRINT 'OK  discapacidad vuelve a ocultarse al revocar';
ELSE PRINT 'ACEPTADO  la revocacion no oculta discapacidad';

IF EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento = @cod
  AND AntecedentesEducacionalesJson NOT LIKE '%Institución privada%')
  PRINT 'OK  institucion educacional no se expone';
ELSE PRINT 'ACEPTADO  institucion educacional visible en la vista';

BEGIN TRY
  INSERT CursosComplementarios(PerfilLaboralId,Nombre,AnioObtencion)
    VALUES(@p,N'Curso con año inválido',1800);
  PRINT 'ACEPTADO  año de curso complementario fuera de rango';
END TRY
BEGIN CATCH
  PRINT 'RECHAZADO año de curso complementario fuera de rango';
END CATCH
ROLLBACK;
