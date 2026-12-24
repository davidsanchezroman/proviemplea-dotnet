-- PB_10: perfil corporativo y subusuarios. Cada violación debe imprimir RECHAZADO.
-- Mensajes cortos a propósito (ver run-tests.sh). Se revierte al final.
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;

-- Catálogo V8
IF (SELECT COUNT(*) FROM CategoriasEmpleo WHERE Nombre IN (N'Salud', N'Otro', N'Construcción')) = 3
   AND (SELECT COUNT(*) FROM CategoriasEmpleo) >= 14
  PRINT 'OK  catálogo de rubros cargado'
ELSE PRINT 'ACEPTADO  catálogo de rubros incompleto';

BEGIN TRAN;
DECLARE @c INT, @cat INT, @uA INT, @uR INT, @uX INT, @e INT, @e2 INT;
SET @c = (SELECT Id FROM Comunas WHERE Nombre = N'Providencia');
SET @cat = (SELECT Id FROM CategoriasEmpleo WHERE Nombre = N'Otro');
-- Correos con dominio .invalid (reservado): no chocan con datos reales o de demo.
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('EM-1','Admin','admin@prueba05.invalid',@c,'Empresa'); SET @uA = SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('EM-2','Reclutador','rrhh@prueba05.invalid',@c,'Empresa'); SET @uR = SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('EM-3','Otra','admin@otra05.invalid',@c,'Empresa'); SET @uX = SCOPE_IDENTITY();
INSERT Empresas(UsuarioId,RutEmpresa,RazonSocial,SectorIndustrialId,TipoEmpresa,DominioCorreo)
  VALUES(@uA,'EM-76','Prueba05 SpA',@cat,'Mediana','prueba05.invalid'); SET @e = SCOPE_IDENTITY();
INSERT Empresas(UsuarioId,RutEmpresa,RazonSocial,SectorIndustrialId) VALUES(@uX,'EM-77','Otra05 Ltda',@cat); SET @e2 = SCOPE_IDENTITY();
INSERT UsuariosEmpresa(UsuarioId,EmpresaId,Rol) VALUES(@uA,@e,'Administrador'),(@uR,@e,'Reclutador');
-- Sin datos de prueba las violaciones darían falsos ACEPTADO/RECHAZADO: cortar aquí.
IF @uA IS NULL OR @uR IS NULL OR @uX IS NULL OR @e IS NULL OR @e2 IS NULL
   OR (SELECT COUNT(*) FROM UsuariosEmpresa WHERE EmpresaId = @e) <> 2
BEGIN
  PRINT 'ACEPTADO  no se pudieron crear los datos de prueba (¿datos previos en la BD?)';
  ROLLBACK; RETURN;
END
PRINT 'OK  empresa con administrador y reclutador';

DECLARE @t TABLE(n INT IDENTITY, prueba NVARCHAR(120), sqltxt NVARCHAR(MAX));
DECLARE @se VARCHAR(10) = CAST(@e AS varchar), @sx VARCHAR(10) = CAST(@uX AS varchar), @sr VARCHAR(10) = CAST(@uR AS varchar);
INSERT @t(prueba,sqltxt) VALUES
(N'CK  TipoEmpresa inválido', N'UPDATE Empresas SET TipoEmpresa=''Gigante'' WHERE Id='+@se),
(N'CK  ModalidadContratacion inválida (V22)', N'UPDATE Empresas SET ModalidadContratacion=''Honorarios'' WHERE Id='+@se),
(N'CK  Rol de usuario de empresa inválido', N'UPDATE UsuariosEmpresa SET Rol=''Dueño'' WHERE UsuarioId='+@sr),
(N'PK  Usuario en dos empresas', N'INSERT UsuariosEmpresa(UsuarioId,EmpresaId,Rol) VALUES('+@sr+','+CAST(@e2 AS varchar)+',''Reclutador'')'),
(N'FK  Miembro de empresa inexistente', N'INSERT UsuariosEmpresa(UsuarioId,EmpresaId,Rol) VALUES('+@sx+',-1,''Reclutador'')'),
(N'UQ  RutEmpresa duplicado', N'INSERT Empresas(UsuarioId,RutEmpresa,RazonSocial,SectorIndustrialId) VALUES('+@sr+',''EM-76'',''Copia'','+CAST(@cat AS varchar)+')'),
(N'DEL Borrar empresa con miembros', N'DELETE Empresas WHERE Id='+@se);

DECLARE @i INT = 1, @n INT = (SELECT COUNT(*) FROM @t), @p NVARCHAR(120), @s NVARCHAR(MAX);
WHILE @i <= @n BEGIN
  SELECT @p = prueba, @s = sqltxt FROM @t WHERE n = @i;
  BEGIN TRY EXEC sp_executesql @s; PRINT 'ACEPTADO  ' + @p; END TRY
  BEGIN CATCH PRINT 'RECHAZADO ' + @p + ' (Msg ' + CAST(ERROR_NUMBER() AS varchar) + ')'; END CATCH
  SET @i += 1;
END

-- Borrar al reclutador elimina su membresía (CASCADE)
DELETE Usuarios WHERE Id = @uR;
IF NOT EXISTS (SELECT 1 FROM UsuariosEmpresa WHERE UsuarioId = @uR)
  PRINT 'OK  CASCADE Usuario->UsuariosEmpresa'
ELSE PRINT 'ACEPTADO  quedó una membresía huérfana';
ROLLBACK;
