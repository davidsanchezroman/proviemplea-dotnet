-- Solicitudes OMIL: bloqueo por empresa + talento mientras el proceso siga activo.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;
BEGIN TRAN;
DECLARE @r INT,@c INT,@cat INT,@uv1 INT,@uv2 INT,@ue1 INT,@ue2 INT,@p INT,@e1 INT,@e2 INT;
INSERT Regiones(Nombre) VALUES('Test Solicitudes OMIL'); SET @r=SCOPE_IDENTITY();
INSERT Comunas(RegionId,Nombre,EsProvidencia) VALUES(@r,'Test Providencia Solicitudes',1); SET @c=SCOPE_IDENTITY();
INSERT CategoriasEmpleo(Nombre) VALUES('Test Solicitudes OMIL'); SET @cat=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,EstadoValidacion)
    VALUES('S-1','Vecino Solicitud','sol-v1@solicitudes.invalid',@c,'Vecino','Aprobada'); SET @uv1=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,EstadoValidacion)
    VALUES('S-2','Empresa Uno','sol-e1@solicitudes.invalid',@c,'Empresa','Aprobada'); SET @ue1=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,EstadoValidacion)
    VALUES('S-3','Empresa Dos','sol-e2@solicitudes.invalid',@c,'Empresa','Aprobada'); SET @ue2=SCOPE_IDENTITY();
INSERT PerfilesLaborales(UsuarioId,CarreraOcupacion,NivelEducacional) VALUES(@uv1,'Analista','Universitaria'); SET @p=SCOPE_IDENTITY();
INSERT Empresas(UsuarioId,RutEmpresa,RazonSocial,SectorIndustrialId)
    VALUES(@ue1,'S-EMP-1','Empresa Uno',@cat); SET @e1=SCOPE_IDENTITY();
INSERT Empresas(UsuarioId,RutEmpresa,RazonSocial,SectorIndustrialId)
    VALUES(@ue2,'S-EMP-2','Empresa Dos',@cat); SET @e2=SCOPE_IDENTITY();

INSERT SolicitudesTalento(EmpresaId,PerfilLaboralId) VALUES(@e1,@p);

DECLARE @t TABLE(n INT IDENTITY, prueba NVARCHAR(120), sqltxt NVARCHAR(MAX));
INSERT @t(prueba,sqltxt) VALUES
(N'UQ solicitud activa duplicada (misma empresa + talento)',
 N'INSERT SolicitudesTalento(EmpresaId,PerfilLaboralId) VALUES('+CAST(@e1 AS varchar)+','+CAST(@p AS varchar)+')');
DECLARE @i INT=1,@n INT=(SELECT COUNT(*) FROM @t),@pueba NVARCHAR(120),@s NVARCHAR(MAX);
WHILE @i<=@n BEGIN
  SELECT @pueba=prueba,@s=sqltxt FROM @t WHERE n=@i;
  SAVE TRAN sp;
  BEGIN TRY EXEC(@s); PRINT 'ACEPTADO  '+@pueba; ROLLBACK TRAN sp; END TRY
  BEGIN CATCH PRINT 'RECHAZADO '+@pueba+'  -> Msg '+CAST(ERROR_NUMBER() AS varchar); IF XACT_STATE()=1 ROLLBACK TRAN sp; END CATCH
  SET @i+=1;
END

INSERT SolicitudesTalento(EmpresaId,PerfilLaboralId) VALUES(@e2,@p);
PRINT 'OK  Otra empresa puede solicitar el mismo talento mientras existe un proceso activo';
UPDATE SolicitudesTalento SET ProcesoActivo=0, Estado=N'CerradoSinColocacion', MotivoCierre=N'Cierre de prueba de base' WHERE EmpresaId=@e1 AND PerfilLaboralId=@p;
INSERT SolicitudesTalento(EmpresaId,PerfilLaboralId) VALUES(@e1,@p);
PRINT 'OK  La empresa puede solicitar nuevamente el talento al finalizar el proceso previo';
ROLLBACK TRAN;
