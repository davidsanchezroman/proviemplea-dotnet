-- T-07: alta presencial (V26). Cada violación debe imprimir RECHAZADO. Se revierte al final.
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;
BEGIN TRAN;
DECLARE @admin INT, @c INT = (SELECT Id FROM Comunas WHERE Nombre = N'Providencia');
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('AP-0','Ejecutivo','ap0@test.cl',@c,'AdminOMIL');
SET @admin = SCOPE_IDENTITY();
BEGIN TRY
  INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario,CreadoPorAdminId)
    VALUES('AP-1','Sin correo 1',NULL,@c,'Vecino',@admin),('AP-2','Sin correo 2',NULL,@c,'Vecino',@admin);
  PRINT 'OK  varias personas sin correo';
END TRY BEGIN CATCH PRINT 'ACEPTADO  no admite dos personas sin correo'; END CATCH
IF (SELECT COUNT(*) FROM Usuarios WHERE Run IN ('AP-0','AP-1','AP-2') AND DebeCambiarClave = 0) = 3 PRINT 'OK  DebeCambiarClave es 0 por defecto'
ELSE PRINT 'ACEPTADO  DebeCambiarClave sin valor por defecto';
BEGIN TRY INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('AP-3','Duplicado','ap0@test.cl',@c,'Vecino'); PRINT 'ACEPTADO  UQ correo duplicado'; END TRY
BEGIN CATCH PRINT 'RECHAZADO UQ correo duplicado (Msg ' + CAST(ERROR_NUMBER() AS varchar) + ')'; END CATCH
BEGIN TRY INSERT Usuarios(Run,NombreCompleto,ComunaId,TipoUsuario,CreadoPorAdminId) VALUES('AP-4','Autor inexistente',@c,'Vecino',-1); PRINT 'ACEPTADO  FK autor inexistente'; END TRY
BEGIN CATCH PRINT 'RECHAZADO FK autor inexistente (Msg ' + CAST(ERROR_NUMBER() AS varchar) + ')'; END CATCH
ROLLBACK;
