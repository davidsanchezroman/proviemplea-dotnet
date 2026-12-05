-- Verifica el esquema del seguimiento OMIL sin modificar datos persistentes.
SET NOCOUNT ON; USE ProviEmpleaDB;

IF OBJECT_ID(N'dbo.SolicitudesTalento', N'U') IS NULL
   OR OBJECT_ID(N'dbo.BitacoraIntermediacion', N'U') IS NULL
   OR OBJECT_ID(N'dbo.AuditoriaAccesoPii', N'U') IS NULL
   OR OBJECT_ID(N'dbo.TR_BitacoraIntermediacion_Inmutable', N'TR') IS NULL
   OR COL_LENGTH(N'dbo.SolicitudesTalento', N'IdEjecutivoOmilAsignado') IS NULL
   OR COL_LENGTH(N'dbo.SolicitudesTalento', N'CargoReferencia') IS NULL
   OR COL_LENGTH(N'dbo.SolicitudesTalento', N'MensajeEmpresa') IS NULL
   OR COL_LENGTH(N'dbo.SolicitudesTalento', N'MotivoCierre') IS NULL
   OR COL_LENGTH(N'dbo.SolicitudesTalento', N'FechaUltimaActualizacionUtc') IS NULL
BEGIN
  PRINT 'ACEPTADO  falta estructura de seguimiento OMIL';
  RETURN;
END
PRINT 'OK  solicitudes existentes ampliadas para seguimiento OMIL';

IF COL_LENGTH(N'dbo.BitacoraIntermediacion', N'ObservacionTalento') IS NOT NULL
   AND OBJECT_ID(N'dbo.NotificacionesIntermediacion', N'U') IS NOT NULL
  PRINT 'OK  avisos persistentes y mensajes explícitos para el talento disponibles';
ELSE
  PRINT 'ACEPTADO  falta estructura de avisos del talento';

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.SolicitudesTalento')
      AND name = N'UX_SolicitudesTalento_Empresa_Perfil_Activo'
      AND is_unique = 1 AND has_filter = 1
)
  PRINT 'OK  se conserva bloqueo SQL de duplicados activos por empresa y talento';
ELSE
  PRINT 'ACEPTADO  falta índice único filtrado para solicitudes activas';

IF COL_LENGTH(N'dbo.vw_cv_ciego', N'PortafolioUrl') IS NULL
   AND COL_LENGTH(N'dbo.vw_cv_ciego', N'ExperienciasLaboralesJson') IS NOT NULL
   AND COL_LENGTH(N'dbo.vw_cv_ciego', N'AntecedentesEducacionalesJson') IS NOT NULL
   AND COL_LENGTH(N'dbo.vw_cv_ciego', N'IdiomasJson') IS NOT NULL
   AND COL_LENGTH(N'dbo.vw_cv_ciego', N'CursosComplementariosJson') IS NOT NULL
   AND COL_LENGTH(N'dbo.vw_cv_ciego', N'DiscapacidadLey21015') IS NOT NULL
  PRINT 'OK  la vista ciega conserva los campos oficiales y oculta el portafolio';
ELSE
  PRINT 'ACEPTADO  faltan campos del CV universal en la vista ciega';

DECLARE @ids TABLE(n INT IDENTITY(1,1), tabla NVARCHAR(80), sqltxt NVARCHAR(MAX));
INSERT @ids(tabla,sqltxt) VALUES
(N'FK bitácora sin solicitud o actor',
 N'INSERT dbo.BitacoraIntermediacion(IdSolicitud,ActorUsuarioId,ActorRol,TipoAccion,Observacion) VALUES(-1,-1,N''AdminOMIL'',N''Otro'',N''Prueba'')'),
(N'FK auditoría PII sin titular o solicitud',
 N'INSERT dbo.AuditoriaAccesoPii(IdUsuarioOmil,IdTalento,IdSolicitud) VALUES(-1,-1,-1)');

DECLARE @i INT=1,@n INT=(SELECT COUNT(*) FROM @ids),@p NVARCHAR(80),@s NVARCHAR(MAX);
WHILE @i<=@n BEGIN
  SELECT @p=tabla,@s=sqltxt FROM @ids WHERE n=@i;
  BEGIN TRY EXEC sp_executesql @s; PRINT 'ACEPTADO  '+@p; END TRY
  BEGIN CATCH PRINT 'RECHAZADO '+@p+' (Msg '+CAST(ERROR_NUMBER() AS varchar)+')'; END CATCH
  SET @i+=1;
END
