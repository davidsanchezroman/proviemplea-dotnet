-- Pruebas de integridad: cada violacion debe imprimir RECHAZADO. Todo corre en una transaccion que se revierte.
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;
BEGIN TRAN;
DECLARE @m NVARCHAR(400),@r INT,@c INT,@cat INT,@u1 INT,@u2 INT,@u3 INT,@p1 INT,@p2 INT,@e INT,@o1 INT,@o2 INT;
-- Datos validos (deben pasar)
INSERT Regiones(Nombre) VALUES('Test RM'); SET @r=SCOPE_IDENTITY();
INSERT Comunas(RegionId,Nombre,EsProvidencia) VALUES(@r,'Test Providencia',1); SET @c=SCOPE_IDENTITY();
INSERT CategoriasEmpleo(Nombre) VALUES('Test TI'); SET @cat=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('T-1','Vecino Uno','t1@test.cl',@c,'Vecino'); SET @u1=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('T-2','Vecino Dos','t2@test.cl',@c,'Vecino'); SET @u2=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('T-3','Empresa SA','t3@test.cl',@c,'Empresa'); SET @u3=SCOPE_IDENTITY();
INSERT PerfilesLaborales(UsuarioId,CarreraOcupacion,NivelEducacional) VALUES(@u1,'Dev','Universitaria'); SET @p1=SCOPE_IDENTITY();
INSERT PerfilesLaborales(UsuarioId,CarreraOcupacion,NivelEducacional) VALUES(@u2,'QA','Tecnica'); SET @p2=SCOPE_IDENTITY();
INSERT Empresas(UsuarioId,RutEmpresa,RazonSocial,SectorIndustrialId) VALUES(@u3,'T-77','Empresa SA',@cat); SET @e=SCOPE_IDENTITY();
INSERT OfertasLaborales(EmpresaId,CategoriaId,ComunaId,Titulo,Descripcion) VALUES(@e,@cat,@c,'Oferta A','x'); SET @o1=SCOPE_IDENTITY();
INSERT OfertasLaborales(EmpresaId,CategoriaId,ComunaId,Titulo,Descripcion) VALUES(@e,@cat,@c,'Oferta B','x'); SET @o2=SCOPE_IDENTITY();
-- N:M: 2 perfiles x 2 ofertas
INSERT Postulaciones(OfertaLaboralId,PerfilLaboralId) VALUES(@o1,@p1),(@o1,@p2),(@o2,@p1),(@o2,@p2);
SET @m = 'OK  N:M 2 perfiles x 2 ofertas = ' + CAST((SELECT COUNT(*) FROM Postulaciones WHERE OfertaLaboralId IN(@o1,@o2)) AS varchar) + ' postulaciones'; PRINT @m;
SET @m = 'OK  1:N Comuna->Usuarios = ' + CAST((SELECT COUNT(*) FROM Usuarios WHERE ComunaId=@c) AS varchar) + ' ; Empresa->Ofertas = ' + CAST((SELECT COUNT(*) FROM OfertasLaborales WHERE EmpresaId=@e) AS varchar); PRINT @m;
SET @m = 'OK  defaults Postulacion: ' + (SELECT TOP 1 'Estado='+Estado+', Metodo='+MetodoEvaluacion+', %='+CAST(PorcentajeCompatibilidad AS varchar) FROM Postulaciones WHERE OfertaLaboralId=@o1); PRINT @m;
SET @m = 'OK  defaults Empresa: EstadoValidacion=' + (SELECT EstadoValidacion FROM Empresas WHERE Id=@e); PRINT @m;
-- Violaciones (deben ser rechazadas)
DECLARE @t TABLE(n INT IDENTITY, prueba NVARCHAR(120), sqltxt NVARCHAR(MAX));
DECLARE @sc VARCHAR(10)=CAST(@c AS varchar), @scat VARCHAR(10)=CAST(@cat AS varchar), @so1 VARCHAR(10)=CAST(@o1 AS varchar), @so2 VARCHAR(10)=CAST(@o2 AS varchar), @sp1 VARCHAR(10)=CAST(@p1 AS varchar);
INSERT @t(prueba,sqltxt) VALUES
(N'FK  Usuario con ComunaId inexistente', N'INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES(''T-9'',''x'',''t9@test.cl'',-1,''Vecino'')'),
(N'FK  Oferta con EmpresaId inexistente', N'INSERT OfertasLaborales(EmpresaId,CategoriaId,ComunaId,Titulo,Descripcion) VALUES(-1,'+@scat+','+@sc+',''x'',''x'')'),
(N'FK  Postulacion con PerfilId inexistente', N'INSERT Postulaciones(OfertaLaboralId,PerfilLaboralId) VALUES('+@so1+',-1)'),
(N'UQ  Postulacion duplicada (N:M)', N'INSERT Postulaciones(OfertaLaboralId,PerfilLaboralId) VALUES('+@so1+','+@sp1+')'),
(N'UQ  Run duplicado', N'INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES(''T-1'',''x'',''otro@test.cl'','+@sc+',''Vecino'')'),
(N'UQ  Email duplicado', N'INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES(''T-8'',''x'',''t1@test.cl'','+@sc+',''Vecino'')'),
(N'UQ  Segundo perfil para el mismo usuario (1:1)', N'INSERT PerfilesLaborales(UsuarioId,CarreraOcupacion,NivelEducacional) VALUES('+CAST(@u1 AS varchar)+',''x'',''x'')'),
(N'UQ  Segunda empresa para el mismo usuario (1:1)', N'INSERT Empresas(UsuarioId,RutEmpresa,RazonSocial,SectorIndustrialId) VALUES('+CAST(@u3 AS varchar)+',''T-78'',''x'','+@scat+')'),
(N'UQ  Nombre de region duplicado', N'INSERT Regiones(Nombre) VALUES(''Test RM'')'),
(N'CK  TipoUsuario invalido', N'UPDATE Usuarios SET TipoUsuario=''Hacker'' WHERE Id='+CAST(@u1 AS varchar)),
(N'CK  EstadoValidacion invalido', N'UPDATE Empresas SET EstadoValidacion=''Quizas'' WHERE Id='+CAST(@e AS varchar)),
(N'CK  Estado de postulacion invalido', N'UPDATE Postulaciones SET Estado=''Contratado'' WHERE OfertaLaboralId='+@so1),
(N'CK  MetodoEvaluacion invalido', N'UPDATE Postulaciones SET MetodoEvaluacion=''OtroModelo'' WHERE OfertaLaboralId='+@so1),
(N'NN  Usuario sin Email', N'INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES(''T-7'',''x'',NULL,'+@sc+',''Vecino'')'),
(N'DEL Borrar Region con Comunas (NO ACTION)', N'DELETE Regiones WHERE Id='+CAST(@r AS varchar)),
(N'DEL Borrar Oferta con Postulaciones (NO ACTION)', N'DELETE OfertasLaborales WHERE Id='+@so1),
(N'DEL Borrar Usuario vecino con perfil postulado', N'DELETE Usuarios WHERE Id='+CAST(@u1 AS varchar)),
(N'DEL Borrar Usuario empresa con ofertas postuladas', N'DELETE Usuarios WHERE Id='+CAST(@u3 AS varchar)),
(N'RANGO PorcentajeCompatibilidad = 150', N'UPDATE Postulaciones SET PorcentajeCompatibilidad=150 WHERE OfertaLaboralId='+@so1+' AND PerfilLaboralId='+@sp1),
(N'RANGO AnosExperiencia = -5', N'UPDATE PerfilesLaborales SET AnosExperiencia=-5 WHERE Id='+@sp1),
(N'RANGO RentaOfrecida = -1000', N'UPDATE OfertasLaborales SET RentaOfrecida=-1000 WHERE Id='+@so2);
DECLARE @i INT=1,@n INT=(SELECT COUNT(*) FROM @t),@p NVARCHAR(120),@s NVARCHAR(MAX);
WHILE @i<=@n BEGIN
  SELECT @p=prueba,@s=sqltxt FROM @t WHERE n=@i;
  SAVE TRAN sp;
  BEGIN TRY EXEC(@s); PRINT 'ACEPTADO  '+@p; ROLLBACK TRAN sp; END TRY
  BEGIN CATCH PRINT 'RECHAZADO '+@p+'  -> Msg '+CAST(ERROR_NUMBER() AS varchar); IF XACT_STATE()=1 ROLLBACK TRAN sp; END CATCH
  SET @i+=1;
END
-- CASCADE positivo: borrar usuario sin postulaciones elimina su perfil
DELETE Postulaciones WHERE PerfilLaboralId=@p2;
DELETE Usuarios WHERE Id=@u2;
SET @m = 'OK  CASCADE Usuario->Perfil: perfiles restantes del usuario borrado = ' + CAST((SELECT COUNT(*) FROM PerfilesLaborales WHERE Id=@p2) AS varchar); PRINT @m;
ROLLBACK TRAN;
SET @m = 'Transaccion revertida. Usuarios de prueba restantes = ' + CAST((SELECT COUNT(*) FROM Usuarios WHERE Run LIKE 'T-%') AS varchar); PRINT @m;
