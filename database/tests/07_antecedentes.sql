-- V12: multiples estudios y experiencias; nombres de instituciones/empresas privados.
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;
BEGIN TRAN;

DECLARE @r INT,@c INT,@u INT,@p INT,@codigo NVARCHAR(20),@educacion NVARCHAR(MAX),@experiencia NVARCHAR(MAX);
INSERT Regiones(Nombre) VALUES('Antecedentes Test'); SET @r=SCOPE_IDENTITY();
INSERT Comunas(RegionId,Nombre,EsProvidencia) VALUES(@r,'Antecedentes Providencia',1); SET @c=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,EstadoValidacion)
    VALUES('ANT-10000000-1','Vecino Antecedentes','antecedentes@tests.invalid',@c,'Vecino','Aprobada');
SET @u=SCOPE_IDENTITY();
INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen)
    VALUES(@u,'DatosPersonales',1,'PRIV-0.1-MUESTRA','https://example.invalid/privacidad',
           'Consentimiento de prueba de intermediacion laboral','Prueba');
INSERT PerfilesLaborales(UsuarioId,CarreraOcupacion,NivelEducacional,AnosExperiencia)
    VALUES(@u,'Analista programador','Técnica',4);
SET @p=SCOPE_IDENTITY();
SET @codigo=CONCAT('TAL-',RIGHT(CONCAT('000000',@p),6));

INSERT AntecedentesEducacionales(PerfilLaboralId,Titulo,NivelEducacional,Institucion,FechaInicio,FechaTermino)
VALUES(@p,'Analista programador','Técnica','Instituto Privado','2018-03-01','2020-12-01'),
      (@p,'Ingeniería informática','Universitaria','Universidad Privada','2022-03-01',NULL);
INSERT ExperienciasLaborales(PerfilLaboralId,Cargo,Empresa,Descripcion,FechaInicio,FechaTermino)
VALUES(@p,'Desarrollador backend','Empresa Privada A','Implementación de servicios','2021-01-01','2023-12-01'),
      (@p,'Analista de sistemas','Empresa Privada B','Análisis de sistemas','2024-01-01',NULL);

IF (SELECT COUNT(*) FROM AntecedentesEducacionales WHERE PerfilLaboralId=@p)=2
   AND (SELECT COUNT(*) FROM ExperienciasLaborales WHERE PerfilLaboralId=@p)=2
    PRINT 'OK  varios estudios y trabajos asociados al mismo perfil';
ELSE PRINT 'ACEPTADO  no se pudieron guardar antecedentes múltiples';

SELECT @educacion=AntecedentesEducacionalesJson,@experiencia=ExperienciasLaboralesJson
FROM dbo.vw_cv_ciego WHERE CodigoTalento=@codigo;
IF @educacion LIKE '%Ingeniería informática%' AND @experiencia LIKE '%Desarrollador backend%'
   AND @educacion NOT LIKE '%Universidad Privada%' AND @educacion NOT LIKE '%Instituto Privado%'
   AND @experiencia NOT LIKE '%Empresa Privada%' AND @experiencia NOT LIKE '%Implementación de servicios%'
    PRINT 'OK  vista muestra estudios/cargos sin institución ni empresa';
ELSE PRINT 'ACEPTADO  antecedentes ausentes o contienen nombres privados';

BEGIN TRY
    INSERT AntecedentesEducacionales(PerfilLaboralId,Titulo,NivelEducacional,Institucion,FechaInicio,FechaTermino)
    VALUES(@p,'Fecha inválida','Técnica','Instituto','2022-01-01','2021-01-01');
    PRINT 'ACEPTADO  término educacional anterior al inicio';
END TRY
BEGIN CATCH
    PRINT 'RECHAZADO término educacional anterior al inicio';
END CATCH

BEGIN TRY
    INSERT ExperienciasLaborales(PerfilLaboralId,Cargo,Empresa,FechaInicio,FechaTermino,ActualmenteTrabajando)
    VALUES(@p,'Cargo inválido','Empresa','2021-01-01','2022-01-01',1);
    PRINT 'ACEPTADO  trabajo actual con fecha de término';
END TRY
BEGIN CATCH
    PRINT 'RECHAZADO trabajo actual con fecha de término';
END CATCH

ROLLBACK;
