-- Etapas del proceso (V16): dominio de estados, coherencia con ProcesoActivo,
-- historial y salida de la vitrina al contratar.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;
IF OBJECT_ID(N'dbo.HistorialEtapasSolicitud', N'U') IS NULL
   OR COL_LENGTH(N'dbo.PerfilesLaborales', N'FechaContratacionUtc') IS NULL
BEGIN
  PRINT 'ACEPTADO  falta V16';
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
INSERT SolicitudesTalento(EmpresaId,PerfilLaboralId,Estado) VALUES(@e,@p,N'Autorizada'); SET @s=SCOPE_IDENTITY();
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
(N'CK Contratado con proceso activo',
 N'UPDATE SolicitudesTalento SET Estado=''Contratado'' WHERE Id='+@ss),
(N'CK Entrevista con proceso cerrado',
 N'UPDATE SolicitudesTalento SET Estado=''Entrevista'',ProcesoActivo=0 WHERE Id='+@ss),
(N'CK historial con estado invalido',
 N'INSERT HistorialEtapasSolicitud(SolicitudTalentoId,EstadoAnterior,EstadoNuevo,ActorUsuarioId) VALUES('+@ss+',''Autorizada'',''Foo'','+@sa+')'),
(N'FK historial sin solicitud',
 N'INSERT HistorialEtapasSolicitud(SolicitudTalentoId,EstadoAnterior,EstadoNuevo,ActorUsuarioId) VALUES(-1,''Autorizada'',''Entrevista'','+@sa+')'),
(N'FK historial con actor inexistente',
 N'INSERT HistorialEtapasSolicitud(SolicitudTalentoId,EstadoAnterior,EstadoNuevo,ActorUsuarioId) VALUES('+@ss+',''Autorizada'',''Entrevista'',-1)'),
(N'CK historial sin cambio real',
 N'INSERT HistorialEtapasSolicitud(SolicitudTalentoId,EstadoAnterior,EstadoNuevo,ActorUsuarioId) VALUES('+@ss+',''Entrevista'',''Entrevista'','+@sa+')'),
(N'CK cierre manual sin motivo',
 N'INSERT HistorialEtapasSolicitud(SolicitudTalentoId,EstadoAnterior,EstadoNuevo,ActorUsuarioId) VALUES('+@ss+',''Autorizada'',''Cerrada'','+@sa+')'),
(N'CK no seleccionado con motivo corto',
 N'INSERT HistorialEtapasSolicitud(SolicitudTalentoId,EstadoAnterior,EstadoNuevo,ActorUsuarioId,Motivo) VALUES('+@ss+',''Entrevista'',''No seleccionado'','+@sa+',''corto'')');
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

UPDATE SolicitudesTalento SET Estado=N'Contratado',ProcesoActivo=0 WHERE Id=@s;
UPDATE PerfilesLaborales SET FechaContratacionUtc=SYSDATETIMEOFFSET() WHERE Id=@p;
INSERT HistorialEtapasSolicitud(SolicitudTalentoId,EstadoAnterior,EstadoNuevo,ActorUsuarioId)
    VALUES(@s,N'Autorizada',N'Contratado',@ua);
PRINT 'OK  Contratado cierra el proceso y queda en el historial';
IF NOT EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento=@codigo) PRINT 'OK  Perfil contratado sale de la vitrina';
ELSE PRINT 'ACEPTADO  perfil contratado sigue en la vitrina';

-- La BD valida dominio y motivo; la matriz de transiciones la aplica la API.
INSERT HistorialEtapasSolicitud(SolicitudTalentoId,EstadoAnterior,EstadoNuevo,ActorUsuarioId,Motivo)
    VALUES(@s,N'Entrevista',N'Cerrada',@ua,N'Cierre administrativo de prueba');
PRINT 'OK  Cierre con motivo se registra';

-- El vecino vuelve a publicarse (PATCH /api/vecinos/me/perfil/disponibilidad).
UPDATE PerfilesLaborales SET FechaContratacionUtc=NULL WHERE Id=@p;
IF EXISTS (SELECT 1 FROM vw_cv_ciego WHERE CodigoTalento=@codigo) PRINT 'OK  Perfil vuelve a la vitrina al quedar disponible';
ELSE PRINT 'ACEPTADO  perfil disponible no vuelve a la vitrina';

INSERT SolicitudesTalento(EmpresaId,PerfilLaboralId) VALUES(@e,@p);
PRINT 'OK  Nueva solicitud tras un proceso finalizado';
ROLLBACK TRAN;
