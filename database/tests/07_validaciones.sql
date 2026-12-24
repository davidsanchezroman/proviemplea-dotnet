-- PB_13: auditoría de validaciones de cuentas. Cada violación debe imprimir RECHAZADO.
-- Mensajes cortos a propósito (ver run-tests.sh). Se revierte al final.
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;

BEGIN TRAN;
DECLARE @c INT, @admin INT, @vecino INT;
SET @c = (SELECT Id FROM Comunas WHERE Nombre = N'Providencia');
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('VAL-1','Admin OMIL','admin@val07.invalid',@c,'AdminOMIL'); SET @admin = SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('VAL-2','Vecino','vecino@val07.invalid',@c,'Vecino'); SET @vecino = SCOPE_IDENTITY();
IF @admin IS NULL OR @vecino IS NULL
BEGIN
  PRINT 'ACEPTADO  no se pudieron crear los datos de prueba';
  ROLLBACK; RETURN;
END

INSERT ValidacionesCuenta(TipoCuenta,CuentaId,EstadoNuevo,AdminId) VALUES('Vecino',@vecino,'Aprobada',@admin);
INSERT ValidacionesCuenta(TipoCuenta,CuentaId,EstadoNuevo,Motivo,AdminId) VALUES('Vecino',@vecino,'Rechazada',N'Comprobante ilegible',@admin);
INSERT ValidacionesCuenta(TipoCuenta,CuentaId,EstadoNuevo,Motivo,AdminId) VALUES('Vecino',@vecino,'Pendiente',N'Comuna rectificada por la OMIL',@admin);
PRINT 'OK  aprobación sin motivo, rechazo y vuelta a Pendiente con motivo (V25)';

DECLARE @t TABLE(n INT IDENTITY, prueba NVARCHAR(120), sqltxt NVARCHAR(MAX));
DECLARE @sa VARCHAR(10) = CAST(@admin AS varchar), @sv VARCHAR(10) = CAST(@vecino AS varchar);
INSERT @t(prueba,sqltxt) VALUES
(N'CK  TipoCuenta inválido', N'INSERT ValidacionesCuenta(TipoCuenta,CuentaId,EstadoNuevo,AdminId) VALUES(''Otro'','+@sv+',''Aprobada'','+@sa+')'),
(N'CK  EstadoNuevo desconocido', N'INSERT ValidacionesCuenta(TipoCuenta,CuentaId,EstadoNuevo,Motivo,AdminId) VALUES(''Vecino'','+@sv+',''Suspendida'',''Motivo suficiente'','+@sa+')'),
(N'CK  Pendiente sin motivo', N'INSERT ValidacionesCuenta(TipoCuenta,CuentaId,EstadoNuevo,AdminId) VALUES(''Vecino'','+@sv+',''Pendiente'','+@sa+')'),
(N'CK  Rechazo sin motivo', N'INSERT ValidacionesCuenta(TipoCuenta,CuentaId,EstadoNuevo,AdminId) VALUES(''Vecino'','+@sv+',''Rechazada'','+@sa+')'),
(N'CK  Rechazo con motivo corto', N'INSERT ValidacionesCuenta(TipoCuenta,CuentaId,EstadoNuevo,Motivo,AdminId) VALUES(''Vecino'','+@sv+',''Rechazada'',''no'','+@sa+')'),
(N'FK  Admin inexistente', N'INSERT ValidacionesCuenta(TipoCuenta,CuentaId,EstadoNuevo,AdminId) VALUES(''Vecino'','+@sv+',''Aprobada'',-1)');

DECLARE @i INT = 1, @n INT = (SELECT COUNT(*) FROM @t), @p NVARCHAR(120), @s NVARCHAR(MAX);
WHILE @i <= @n BEGIN
  SELECT @p = prueba, @s = sqltxt FROM @t WHERE n = @i;
  BEGIN TRY EXEC sp_executesql @s; PRINT 'ACEPTADO  ' + @p; END TRY
  BEGIN CATCH PRINT 'RECHAZADO ' + @p + ' (Msg ' + CAST(ERROR_NUMBER() AS varchar) + ')'; END CATCH
  SET @i += 1;
END
ROLLBACK;
