-- Contacto del talento a la empresa (V27). Cada violación debe imprimir RECHAZADO. Se revierte al final.
SET NOCOUNT ON; SET XACT_ABORT OFF; USE ProviEmpleaDB;
BEGIN TRAN;
DECLARE @c INT = (SELECT Id FROM Comunas WHERE Nombre = N'Providencia'), @r INT = (SELECT MIN(Id) FROM CategoriasEmpleo);
DECLARE @admin INT, @v INT, @u INT, @p INT, @e INT, @s INT;
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('CE-0','Ejecutivo','ce0@test.cl',@c,'AdminOMIL'); SET @admin = SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('CE-1','Talento','ce1@test.cl',@c,'Vecino'); SET @v = SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('CE-2','Empresa','ce2@test.cl',@c,'Empresa'); SET @u = SCOPE_IDENTITY();
INSERT PerfilesLaborales(UsuarioId,CarreraOcupacion,NivelEducacional) VALUES(@v,'Analista','Universitaria'); SET @p = SCOPE_IDENTITY();
INSERT Empresas(UsuarioId,RutEmpresa,RazonSocial,SectorIndustrialId) VALUES(@u,'CE-EMP-1','Empresa Contacto',@r); SET @e = SCOPE_IDENTITY();
INSERT SolicitudesTalento(EmpresaId,PerfilLaboralId,Estado) VALUES(@e,@p,N'EnGestion'); SET @s = SCOPE_IDENTITY();
IF @s IS NULL PRINT 'ACEPTADO  no se crearon los datos de prueba';

BEGIN TRY
  INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen)
    VALUES(@v,N'ContactoEmpresas',1,'T','https://t.test','Texto','Prueba');
  PRINT 'OK  autorizacion ContactoEmpresas';
END TRY BEGIN CATCH PRINT 'ACEPTADO  no admite ContactoEmpresas'; END CATCH
BEGIN TRY
  INSERT Consentimientos(UsuarioId,Tipo,Aceptado,VersionDocumento,UrlDocumento,TextoConsentimiento,Origen)
    VALUES(@v,N'Otro',1,'T','https://t.test','Texto','Prueba');
  PRINT 'ACEPTADO  CK tipo de autorizacion desconocido';
END TRY BEGIN CATCH PRINT 'RECHAZADO CK tipo de autorizacion (Msg ' + CAST(ERROR_NUMBER() AS varchar) + ')'; END CATCH

BEGIN TRY UPDATE SolicitudesTalento SET ContactoCompartidoUtc = SYSDATETIMEOFFSET(), ContactoCompartidoPorId = @admin WHERE Id = @s; PRINT 'ACEPTADO  CK contacto antes de derivar'; END TRY
BEGIN CATCH PRINT 'RECHAZADO CK contacto antes de derivar (Msg ' + CAST(ERROR_NUMBER() AS varchar) + ')'; END CATCH
BEGIN TRY UPDATE SolicitudesTalento SET Estado = N'DerivadoEmpresa', ContactoCompartidoUtc = SYSDATETIMEOFFSET() WHERE Id = @s; PRINT 'ACEPTADO  CK contacto sin responsable'; END TRY
BEGIN CATCH PRINT 'RECHAZADO CK contacto sin responsable (Msg ' + CAST(ERROR_NUMBER() AS varchar) + ')'; END CATCH
BEGIN TRY UPDATE SolicitudesTalento SET Estado = N'DerivadoEmpresa', ContactoCompartidoUtc = SYSDATETIMEOFFSET(), ContactoCompartidoPorId = @admin WHERE Id = @s; PRINT 'OK  contacto compartido al derivar'; END TRY
BEGIN CATCH PRINT 'ACEPTADO  no permite compartir al derivar'; END CATCH
ROLLBACK;
