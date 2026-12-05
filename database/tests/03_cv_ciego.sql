-- PB_05: vw_cv_ciego no debe exponer PII. Cada intento de leer PII debe imprimir RECHAZADO.
-- Cualquier fuga imprime ACEPTADO (run-tests.sh lo marca como FALLO). Se revierte al final.
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;

IF OBJECT_ID(N'dbo.vw_cv_ciego', N'V') IS NULL
BEGIN PRINT 'ACEPTADO  vw_cv_ciego no existe'; RETURN; END

-- 1) Las columnas de la vista deben ser exactamente las permitidas (lista blanca)
DECLARE @extra NVARCHAR(400) = (
  SELECT STRING_AGG(c.name, ', ') FROM sys.columns c
  WHERE c.object_id = OBJECT_ID(N'dbo.vw_cv_ciego')
    AND c.name NOT IN ('CodigoTalento','CarreraOcupacion','NivelEducacional','AnosExperiencia',
                       'ResumenLaboral','CompetenciasTecnicas','Idiomas','IdiomasJson',
                       'AntecedentesEducacionalesJson','ExperienciasLaboralesJson','CursosComplementariosJson',
                       'PortafolioUrl','DiscapacidadLey21015','RangoRentaOrden','RangoRenta'));
IF @extra IS NULL PRINT 'OK  columnas de la vista: solo lista blanca'
ELSE PRINT 'ACEPTADO  columnas no permitidas en la vista: ' + @extra;

-- 2) Intentos de leer PII a traves de la vista (deben fallar)
DECLARE @t TABLE(n INT IDENTITY, col SYSNAME);
INSERT @t(col) VALUES ('Run'),('NombreCompleto'),('Email'),('Telefono'),('Direccion'),('ComunaId'),('UsuarioId'),('Id'),('PretensionRenta');
DECLARE @i INT = 1, @n INT = (SELECT COUNT(*) FROM @t), @col SYSNAME, @sql NVARCHAR(200);
WHILE @i <= @n BEGIN
  SELECT @col = col FROM @t WHERE n = @i;
  SET @sql = N'SELECT TOP 0 ' + QUOTENAME(@col) + N' FROM dbo.vw_cv_ciego';
  BEGIN TRY EXEC sp_executesql @sql; PRINT 'ACEPTADO  PII expuesta: ' + @col; END TRY
  BEGIN CATCH PRINT 'RECHAZADO PII no expuesta: ' + @col; END CATCH
  SET @i += 1;
END

-- 3) Con datos: ningun valor PII aparece en la fila; solo vecinos activos; rango de renta correcto
BEGIN TRAN;
DECLARE @r INT,@c INT,@uV INT,@uI INT,@uE INT,@uP INT,@uR INT,@uN INT,@pV INT;
INSERT Regiones(Nombre) VALUES('CVC Region'); SET @r=SCOPE_IDENTITY();
INSERT Comunas(RegionId,Nombre) VALUES(@r,'CVC Comuna'); SET @c=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,Telefono,Direccion,ComunaId,TipoUsuario,EstadoValidacion)
  VALUES('CVC-11111111-1','Nombre Secreto','secreto@cvc.invalid','+56900000001','Calle Oculta 123',@c,'Vecino','Aprobada'); SET @uV=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,Activo,EstadoValidacion)
  VALUES('CVC-22222222-2','Inactivo','inactivo@cvc.invalid',@c,'Vecino',0,'Aprobada'); SET @uI=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,EstadoValidacion)
  VALUES('CVC-33333333-3','No Vecino','admin@cvc.invalid',@c,'AdminOMIL','Aprobada'); SET @uE=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario)
  VALUES('CVC-44444444-4','Pendiente','pendiente@cvc.invalid',@c,'Vecino'); SET @uP=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,EstadoValidacion)
  VALUES('CVC-55555555-5','Rechazado','rechazado@cvc.invalid',@c,'Vecino','Rechazada'); SET @uR=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,EstadoValidacion)
  VALUES('CVC-66666666-6','Sin consentimiento','sin-consentimiento@cvc.invalid',@c,'Vecino','Aprobada'); SET @uN=SCOPE_IDENTITY();
INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen)
  VALUES(@uV,'DatosPersonales',1,'PRIV-0.1-MUESTRA','https://example.invalid/privacidad',
         'Consentimiento de prueba de intermediacion laboral','Prueba');
INSERT PerfilesLaborales(UsuarioId,CarreraOcupacion,NivelEducacional,PretensionRenta,CompetenciasTecnicas,PortafolioUrl)
  VALUES(@uV,'Analista','Universitaria',950000,'SQL, C#','https://portfolio.invalid/cvc-111111'); SET @pV=SCOPE_IDENTITY();
UPDATE PerfilesLaborales SET DiscapacidadLey21015=1 WHERE Id=@pV;
INSERT AntecedentesEducacionales(PerfilLaboralId,Titulo,NivelEducacional,Institucion,FechaInicio,FechaTermino)
  VALUES(@pV,'Analista programador','Técnica','Instituto Privado', '2018-03-01','2020-12-01');
INSERT ExperienciasLaborales(PerfilLaboralId,Cargo,Empresa,Descripcion,FechaInicio,FechaTermino)
  VALUES(@pV,'Desarrollador backend','Empresa Reservada','Implementación de servicios', '2021-01-01','2024-12-01');
INSERT PerfilesLaborales(UsuarioId,CarreraOcupacion,NivelEducacional)
  VALUES(@uI,'x','x'),(@uE,'x','x'),(@uP,'x','x'),(@uR,'x','x'),(@uN,'x','x');

DECLARE @cod NVARCHAR(20) = CONCAT('TAL-', RIGHT(CONCAT('000000', @pV), 6));
DECLARE @fila NVARCHAR(MAX) = (SELECT * FROM dbo.vw_cv_ciego WHERE CodigoTalento = @cod FOR JSON PATH);
IF @fila IS NULL PRINT 'ACEPTADO  el vecino activo no aparece en la vista'
ELSE IF @fila LIKE '%CVC-11111111%' OR @fila LIKE '%Nombre Secreto%' OR @fila LIKE '%secreto@cvc.invalid%'
     OR @fila LIKE '%56900000001%' OR @fila LIKE '%Calle Oculta%' OR @fila LIKE '%950000%'
     OR @fila LIKE '%Instituto Privado%'
  PRINT 'ACEPTADO  la fila contiene PII o renta exacta: ' + @fila
-- Mensaje corto: sqlcmd puede mezclar texto del script en la salida tras un PRINT largo.
ELSE PRINT 'OK  fila sin PII (' + @cod + ')';

IF EXISTS (SELECT 1 FROM dbo.vw_cv_ciego
    WHERE CodigoTalento = @cod AND PortafolioUrl = N'https://portfolio.invalid/cvc-111111')
  PRINT 'OK  la vitrina publica el portafolio opcional';
ELSE PRINT 'ACEPTADO  el portafolio del perfil no aparece en la vista';

IF EXISTS (SELECT 1 FROM dbo.vw_cv_ciego
    WHERE CodigoTalento = @cod
      AND AntecedentesEducacionalesJson LIKE '%Analista programador%'
      AND ExperienciasLaboralesJson LIKE '%Desarrollador backend%')
  PRINT 'OK  la vitrina publica estudios y cargos anonimizados'
ELSE PRINT 'ACEPTADO  faltan antecedentes anonimizados en la vista';

IF (SELECT COUNT(*) FROM dbo.vw_cv_ciego v JOIN PerfilesLaborales p ON v.CodigoTalento = CONCAT('TAL-', RIGHT(CONCAT('000000', p.Id), 6))
    WHERE p.UsuarioId IN (@uI,@uE)) = 0
  PRINT 'OK  vecinos inactivos y usuarios no vecinos quedan fuera'
ELSE PRINT 'ACEPTADO  la vista incluye inactivos o no vecinos';

IF (SELECT COUNT(*) FROM dbo.vw_cv_ciego v JOIN PerfilesLaborales p ON v.CodigoTalento = CONCAT('TAL-', RIGHT(CONCAT('000000', p.Id), 6))
    WHERE p.UsuarioId IN (@uP,@uR)) = 0
  PRINT 'OK  vecinos pendientes y rechazados quedan fuera'
ELSE PRINT 'ACEPTADO  la vista incluye vecinos no aprobados por la OMIL';

IF (SELECT RangoRenta FROM dbo.vw_cv_ciego WHERE CodigoTalento = @cod) = N'$800.000 - $1.199.999'
  PRINT 'OK  renta 950000 se muestra como rango $800.000 - $1.199.999'
ELSE PRINT 'ACEPTADO  rango de renta incorrecto';

IF (SELECT DiscapacidadLey21015 FROM dbo.vw_cv_ciego WHERE CodigoTalento = @cod) IS NULL
  PRINT 'OK  inclusion laboral no se expone sin consentimiento diferenciado'
ELSE PRINT 'ACEPTADO  inclusion laboral expuesta sin consentimiento';

INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen)
  VALUES(@uV,'InclusionLaboral',1,'PRIV-0.1-MUESTRA','https://example.invalid/privacidad',
         'Consentimiento de prueba de inclusion laboral','Prueba');
IF (SELECT DiscapacidadLey21015 FROM dbo.vw_cv_ciego WHERE CodigoTalento = @cod) = 1
  PRINT 'OK  inclusion laboral solo se expone tras consentimiento diferenciado'
ELSE PRINT 'ACEPTADO  inclusion laboral no se expone pese al consentimiento diferenciado';

IF (SELECT COUNT(*) FROM dbo.vw_cv_ciego v
    JOIN PerfilesLaborales p ON v.CodigoTalento = CONCAT('TAL-', RIGHT(CONCAT('000000', p.Id), 6))
    WHERE p.UsuarioId IN (@uI,@uE,@uP,@uR,@uN)) = 0
  PRINT 'OK  perfiles sin consentimiento general vigente no aparecen en la vista'
ELSE PRINT 'ACEPTADO  perfil sin consentimiento general vigente aparece en la vista';
ROLLBACK;
