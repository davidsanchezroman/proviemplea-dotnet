-- PB_08: registro de vecinos y comprobantes. Cada violación debe imprimir RECHAZADO.
-- Se revierte al final.
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;

-- Catálogo V5
DECLARE @nRM INT = (SELECT COUNT(*) FROM Comunas c JOIN Regiones r ON r.Id = c.RegionId WHERE r.Nombre = N'Metropolitana de Santiago');
DECLARE @nProv INT = (SELECT COUNT(*) FROM Comunas WHERE Nombre = N'Providencia' AND EsProvidencia = 1);
IF @nRM = 52 AND @nProv = 1 PRINT 'OK  catálogo RM: 52 comunas, Providencia marcada'
ELSE PRINT 'ACEPTADO  catálogo RM incompleto: ' + CAST(@nRM AS varchar) + ' comunas, Providencia=' + CAST(@nProv AS varchar);
-- Codificación: Ñuñoa debe tener 5 caracteres y empezar con Ñ (U+00D1). Se evita escribir
-- la Ñ aquí para no depender de cómo sqlcmd lea este archivo.
IF EXISTS (SELECT 1 FROM Comunas WHERE LEN(Nombre) = 5 AND UNICODE(Nombre) = 209 AND UNICODE(SUBSTRING(Nombre,3,1)) = 241)
  PRINT 'OK  tildes y eñes guardadas correctamente (Ñuñoa)'
ELSE PRINT 'ACEPTADO  nombres con Ñ/tildes mal codificados';

BEGIN TRAN;
DECLARE @m NVARCHAR(400), @c INT, @u INT;
SET @c = (SELECT Id FROM Comunas WHERE Nombre = N'Providencia');
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,PasswordHash)
  VALUES('RV-1','Vecino Registro','rv1@test.cl',@c,'Vecino','hash'); SET @u = SCOPE_IDENTITY();
SET @m = 'OK  default EstadoValidacion de usuario = ' + (SELECT EstadoValidacion FROM Usuarios WHERE Id = @u); PRINT @m;
INSERT ComprobantesResidencia(UsuarioId,NombreArchivoOriginal,RutaAlmacenamiento,TipoContenido,TamanoBytes)
  VALUES(@u,'boleta.pdf','rv-1.pdf','application/pdf',1024);
PRINT 'OK  comprobante válido aceptado (PDF, 1 KB)';

DECLARE @t TABLE(n INT IDENTITY, prueba NVARCHAR(120), sqltxt NVARCHAR(MAX));
DECLARE @su VARCHAR(10) = CAST(@u AS varchar);
INSERT @t(prueba,sqltxt) VALUES
(N'CK  EstadoValidacion de usuario inválido', N'UPDATE Usuarios SET EstadoValidacion=''Quizas'' WHERE Id='+@su),
(N'CK  Comprobante con tipo no permitido (exe)', N'INSERT ComprobantesResidencia(UsuarioId,NombreArchivoOriginal,RutaAlmacenamiento,TipoContenido,TamanoBytes) VALUES('+@su+',''x.exe'',''rv-2.exe'',''application/x-msdownload'',10)'),
(N'CK  Comprobante de 0 bytes', N'INSERT ComprobantesResidencia(UsuarioId,NombreArchivoOriginal,RutaAlmacenamiento,TipoContenido,TamanoBytes) VALUES('+@su+',''x.pdf'',''rv-3.pdf'',''application/pdf'',0)'),
(N'CK  Comprobante mayor a 5 MB', N'INSERT ComprobantesResidencia(UsuarioId,NombreArchivoOriginal,RutaAlmacenamiento,TipoContenido,TamanoBytes) VALUES('+@su+',''x.pdf'',''rv-4.pdf'',''application/pdf'',5242881)'),
(N'FK  Comprobante con UsuarioId inexistente', N'INSERT ComprobantesResidencia(UsuarioId,NombreArchivoOriginal,RutaAlmacenamiento,TipoContenido,TamanoBytes) VALUES(-1,''x.pdf'',''rv-5.pdf'',''application/pdf'',10)'),
(N'UQ  Ruta de almacenamiento duplicada', N'INSERT ComprobantesResidencia(UsuarioId,NombreArchivoOriginal,RutaAlmacenamiento,TipoContenido,TamanoBytes) VALUES('+@su+',''y.pdf'',''rv-1.pdf'',''application/pdf'',10)');

DECLARE @i INT = 1, @n INT = (SELECT COUNT(*) FROM @t), @p NVARCHAR(120), @s NVARCHAR(MAX);
WHILE @i <= @n BEGIN
  SELECT @p = prueba, @s = sqltxt FROM @t WHERE n = @i;
  BEGIN TRY EXEC sp_executesql @s; PRINT 'ACEPTADO  ' + @p; END TRY
  BEGIN CATCH PRINT 'RECHAZADO ' + @p + ' (Msg ' + CAST(ERROR_NUMBER() AS varchar) + ')'; END CATCH
  SET @i += 1;
END

-- Borrar el usuario elimina sus comprobantes (CASCADE)
DELETE Usuarios WHERE Id = @u;
IF NOT EXISTS (SELECT 1 FROM ComprobantesResidencia WHERE UsuarioId = @u)
  PRINT 'OK  CASCADE Usuario->Comprobantes'
ELSE PRINT 'ACEPTADO  quedaron comprobantes huérfanos';
ROLLBACK;
