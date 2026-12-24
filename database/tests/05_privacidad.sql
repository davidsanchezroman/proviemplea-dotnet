-- PB_XX: estructura y restricciones de consentimiento, auditoria y anonimización.
-- Cada violación debe imprimir RECHAZADO. Se revierte al final.
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;

IF OBJECT_ID(N'dbo.Consentimientos', N'U') IS NULL
   OR OBJECT_ID(N'dbo.AuditoriaAccesoDatos', N'U') IS NULL
   OR OBJECT_ID(N'dbo.SolicitudesAnonimizacion', N'U') IS NULL
BEGIN
  PRINT 'ACEPTADO  faltan tablas de privacidad';
  RETURN;
END

BEGIN TRAN;
DECLARE @region INT, @comuna INT, @usuario INT, @run NVARCHAR(20), @email NVARCHAR(100);
SET @run = N'PR-' + RIGHT(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''), 16);
SET @email = N'privacy-' + REPLACE(CONVERT(varchar(36), NEWID()), '-', '') + N'@tests.invalid';
INSERT Regiones(Nombre) VALUES(N'Privacy Test');
SET @region = SCOPE_IDENTITY();
INSERT Comunas(RegionId,Nombre) VALUES(@region,N'Privacy Test');
SET @comuna = SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,EstadoValidacion)
  VALUES(@run,N'Usuario prueba privacidad',@email,@comuna,N'Vecino',N'Aprobada');
SET @usuario = SCOPE_IDENTITY();

INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen)
  VALUES(@usuario,N'DatosPersonales',1,N'PRIV-0.1-MUESTRA',N'https://example.invalid/privacidad',
         N'Consentimiento de prueba',N'Prueba');
INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen)
  VALUES(@usuario,N'DatosPersonales',0,N'PRIV-0.1-MUESTRA',N'https://example.invalid/privacidad',
         N'Revocación de prueba',N'Prueba');
IF (SELECT COUNT(*) FROM Consentimientos WHERE UsuarioId=@usuario AND Tipo=N'DatosPersonales') = 2
  PRINT 'OK  el historial conserva aceptacion y revocacion';
ELSE PRINT 'ACEPTADO  no se conserva historial de decisiones';

IF EXISTS (SELECT 1 FROM Consentimientos
    WHERE UsuarioId=@usuario AND Tipo=N'DatosPersonales'
      AND FechaUtc IS NOT NULL AND VersionDocumento=N'PRIV-0.1-MUESTRA')
  PRINT 'OK  consentimiento conserva fecha UTC y version documental';
ELSE PRINT 'ACEPTADO  consentimiento sin fecha UTC o version';

DECLARE @t TABLE(n INT IDENTITY, prueba NVARCHAR(120), sqltxt NVARCHAR(MAX));
DECLARE @su VARCHAR(12) = CAST(@usuario AS varchar);
INSERT @t(prueba,sqltxt) VALUES
(N'CK  tipo de consentimiento invalido',
 N'INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen) VALUES('+@su+',''Otro'',1,''v1'',''https://example.invalid'',''texto'',''Prueba'')'),
(N'FK  consentimiento sin titular',
 N'INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen) VALUES(-1,''DatosPersonales'',1,''v1'',''https://example.invalid'',''texto'',''Prueba'')'),
(N'FK  auditoria sin actor',
 N'INSERT AuditoriaAccesoDatos(ActorUsuarioId,ActorRol,Accion,Recurso,Finalidad) VALUES(-1,''Vecino'',''ConsultaPropia'',''DatosPersonales'',''Prueba'')'),
(N'CK  estado de solicitud invalido',
 N'INSERT SolicitudesAnonimizacion(UsuarioId,Estado) VALUES('+@su+',''EnCurso'')');

DECLARE @i INT=1,@n INT=(SELECT COUNT(*) FROM @t),@p NVARCHAR(120),@s NVARCHAR(MAX);
WHILE @i<=@n BEGIN
  SELECT @p=prueba,@s=sqltxt FROM @t WHERE n=@i;
  BEGIN TRY EXEC sp_executesql @s; PRINT 'ACEPTADO  '+@p; END TRY
  BEGIN CATCH PRINT 'RECHAZADO '+@p+' (Msg '+CAST(ERROR_NUMBER() AS varchar)+')'; END CATCH
  SET @i+=1;
END

INSERT AuditoriaAccesoDatos(ActorUsuarioId,ActorRol,Accion,Recurso,RecursoId,Finalidad)
  VALUES(@usuario,N'Vecino',N'ConsultaPropia',N'DatosPersonales',CAST(@usuario AS nvarchar(100)),N'Prueba');
IF EXISTS (SELECT 1 FROM AuditoriaAccesoDatos WHERE ActorUsuarioId=@usuario AND Accion=N'ConsultaPropia')
  PRINT 'OK  auditoria guarda actor, accion y recurso';
ELSE PRINT 'ACEPTADO  no se registra el evento de auditoria';

ROLLBACK;
