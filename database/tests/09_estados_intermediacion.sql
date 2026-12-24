-- Estados de intermediación (V19/V21), etapas de la empresa (V23) y mensajes (V24): dominio,
-- coherencia con ProcesoActivo, motivo de cierre, bitácora inmutable y salida de la vitrina al colocar.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;
IF OBJECT_ID(N'dbo.BitacoraIntermediacion', N'U') IS NULL
   OR OBJECT_ID(N'dbo.NotasInternasEmpresa', N'U') IS NULL
   OR OBJECT_ID(N'dbo.MensajesIntermediacion', N'U') IS NULL
   OR COL_LENGTH(N'dbo.PerfilesLaborales', N'FechaContratacionUtc') IS NULL
BEGIN
  PRINT 'ACEPTADO  falta V19/V21/V23/V24';
  RETURN;
END
BEGIN TRAN;
DECLARE @r INT,@c INT,@cat INT,@uv INT,@ue INT,@ua INT,@p INT,@e INT,@s INT;
INSERT Regiones(Nombre) VALUES('Test Etapas'); SET @r=SCOPE_IDENTITY();
INSERT Comunas(RegionId,Nombre,EsProvidencia) VALUES(@r,'Test Providencia Etapas',1); SET @c=SCOPE_IDENTITY();
INSERT CategoriasEmpleo(Nombre) VALUES('Test Etapas'); SET @cat=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,EstadoValidacion)
    VALUES('ET-1','Vecino Etapas','et-v@etapas.invalid',@c,'Vecino','Aprobada'); SET @uv=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,EstadoValidacion)
    VALUES('ET-2','Empresa Etapas','et-e@etapas.invalid',@c,'Empresa','Aprobada'); SET @ue=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,EstadoValidacion)
    VALUES('ET-3','Admin Etapas','et-a@etapas.invalid',@c,'AdminOMIL','Aprobada'); SET @ua=SCOPE_IDENTITY();
INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen)
    VALUES(@uv,N'DatosPersonales',1,'v1','https://example.invalid','texto','Prueba');
INSERT PerfilesLaborales(UsuarioId,CarreraOcupacion,NivelEducacional) VALUES(@uv,'Analista','Universitaria'); SET @p=SCOPE_IDENTITY();
INSERT Empresas(UsuarioId,RutEmpresa,RazonSocial,SectorIndustrialId)
    VALUES(@ue,'ET-EMP-1','Empresa Etapas',@cat); SET @e=SCOPE_IDENTITY();
INSERT SolicitudesTalento(EmpresaId,PerfilLaboralId,Estado) VALUES(@e,@p,N'EnGestion'); SET @s=SCOPE_IDENTITY();
IF @s IS NULL OR @p IS NULL
BEGIN
  PRINT 'ACEPTADO  no se crearon los datos de prueba';
  ROLLBACK TRAN;
  RETURN;
END

DECLARE @ss VARCHAR(12)=CAST(@s AS varchar),@se VARCHAR(12)=CAST(@e AS varchar),
        @sp VARCHAR(12)=CAST(@p AS varchar),@sa VARCHAR(12)=CAST(@ua AS varchar);
DECLARE @t TABLE(n INT IDENTITY, prueba NVARCHAR(120), sqltxt NVARCHAR(MAX));
INSERT @t(prueba,sqltxt) VALUES
(N'CK estado fuera de dominio',
 N'INSERT SolicitudesTalento(EmpresaId,PerfilLaboralId,Estado,ProcesoActivo) VALUES('+@se+','+@sp+',''Aprobada'',0)'),
(N'CK Colocado con proceso activo',
 N'UPDATE SolicitudesTalento SET Estado=''Colocado'' WHERE Id='+@ss),
(N'CK DerivadoEmpresa con proceso cerrado',
 N'UPDATE SolicitudesTalento SET Estado=''DerivadoEmpresa'',ProcesoActivo=0 WHERE Id='+@ss),
(N'CK cierre sin motivo',
 N'UPDATE SolicitudesTalento SET Estado=''CerradoSinColocacion'',ProcesoActivo=0 WHERE Id='+@ss),
(N'CK cierre con motivo corto',
 N'UPDATE SolicitudesTalento SET Estado=''CerradoSinColocacion'',ProcesoActivo=0,MotivoCierre=''corto'' WHERE Id='+@ss),
(N'CK etapa de empresa fuera de dominio (V23)',
 N'UPDATE SolicitudesTalento SET Estado=''DerivadoEmpresa'',EtapaEmpresa=''Contratado'' WHERE Id='+@ss),
(N'CK etapa de empresa en caso no derivado (V23)',
 N'UPDATE SolicitudesTalento SET EtapaEmpresa=''Contactado'' WHERE Id='+@ss),
(N'CK nota interna vacía (V23)',
 N'INSERT NotasInternasEmpresa(IdSolicitud,AutorUsuarioId,Texto) VALUES('+@ss+','+@sa+',''  '')'),
(N'CK mensaje con rol de vecino (V24)',
 N'INSERT MensajesIntermediacion(IdSolicitud,RemitenteUsuarioId,RolRemitente,Contenido) VALUES('+@ss+','+@sa+',''Vecino'',''Hola equipo'')'),
(N'CK mensaje vacío (V24)',
 N'INSERT MensajesIntermediacion(IdSolicitud,RemitenteUsuarioId,RolRemitente,Contenido) VALUES('+@ss+','+@sa+',''AdminOMIL'','' '')'),
(N'CK bitácora con tipo de acción inválido',
 N'INSERT BitacoraIntermediacion(IdSolicitud,ActorUsuarioId,ActorRol,TipoAccion,Observacion) VALUES('+@ss+','+@sa+',''AdminOMIL'',''Foo'',''Prueba'')');
DECLARE @i INT=1,@n INT=(SELECT COUNT(*) FROM @t),@pueba NVARCHAR(120),@sql NVARCHAR(MAX);
WHILE @i<=@n BEGIN
  SELECT @pueba=prueba,@sql=sqltxt FROM @t WHERE n=@i;
  SAVE TRAN sp;
  BEGIN TRY EXEC(@sql); PRINT 'ACEPTADO  '+@pueba; ROLLBACK TRAN sp; END TRY
  BEGIN CATCH PRINT 'RECHAZADO '+@pueba+'  -> Msg '+CAST(ERROR_NUMBER() AS varchar); IF XACT_STATE()=1 ROLLBACK TRAN sp; END CATCH
  SET @i+=1;
END

DECLARE @codigo NVARCHAR(20)=CONCAT('TAL-', RIGHT(CONCAT('000000', @p), 6));
IF EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento=@codigo) PRINT 'OK  Perfil disponible aparece en la vitrina';
ELSE PRINT 'ACEPTADO  perfil disponible no aparece en la vitrina';

-- La etapa que registró la empresa se conserva al colocar (V23): no debe bloquear el cierre.
UPDATE SolicitudesTalento SET Estado=N'DerivadoEmpresa',EtapaEmpresa=N'Seleccionado' WHERE Id=@s;
UPDATE SolicitudesTalento SET Estado=N'Colocado',ProcesoActivo=0 WHERE Id=@s;
UPDATE PerfilesLaborales SET FechaContratacionUtc=SYSDATETIMEOFFSET() WHERE Id=@p;
PRINT 'OK  Colocado cierra el proceso';
IF NOT EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento=@codigo) PRINT 'OK  Perfil colocado sale de la vitrina';
ELSE PRINT 'ACEPTADO  perfil colocado sigue en la vitrina';

-- El vecino vuelve a publicarse (PATCH /api/vecinos/me/perfil/disponibilidad).
UPDATE PerfilesLaborales SET FechaContratacionUtc=NULL WHERE Id=@p;
IF EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento=@codigo) PRINT 'OK  Perfil vuelve a la vitrina al quedar disponible';
ELSE PRINT 'ACEPTADO  perfil disponible no vuelve a la vitrina';

INSERT SolicitudesTalento(EmpresaId,PerfilLaboralId) VALUES(@e,@p);
PRINT 'OK  Nueva solicitud tras un proceso finalizado';
ROLLBACK TRAN;

-- El THROW del trigger deja la transacción no confirmable: se prueba en una transacción aparte.
BEGIN TRAN;
DECLARE @sb INT=(SELECT TOP (1) Id FROM SolicitudesTalento ORDER BY Id),
        @ab INT=(SELECT TOP (1) Id FROM Usuarios WHERE TipoUsuario=N'AdminOMIL' ORDER BY Id);
IF @sb IS NULL OR @ab IS NULL PRINT 'ACEPTADO  sin datos para probar la bitácora inmutable';
ELSE BEGIN
  INSERT BitacoraIntermediacion(IdSolicitud,ActorUsuarioId,ActorRol,TipoAccion,Observacion)
      VALUES(@sb,@ab,N'AdminOMIL',N'Otro',N'Prueba de inmutabilidad');
  BEGIN TRY
    UPDATE BitacoraIntermediacion SET Observacion=N'x' WHERE Id=SCOPE_IDENTITY();
    PRINT 'ACEPTADO  Trigger bitácora inmutable';
  END TRY
  BEGIN CATCH PRINT 'RECHAZADO Trigger bitácora inmutable  -> Msg '+CAST(ERROR_NUMBER() AS varchar); END CATCH
END
IF @@TRANCOUNT>0 ROLLBACK TRAN;
