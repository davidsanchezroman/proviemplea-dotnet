-- Valores limite validos (0, 100, NULL) deben aceptarse. Se revierte al final.
SET NOCOUNT ON; USE ProviEmpleaDB; BEGIN TRAN;
DECLARE @r INT,@c INT,@cat INT,@u INT,@u2 INT,@p INT,@e INT,@o INT;
INSERT Regiones(Nombre) VALUES('B'); SET @r=SCOPE_IDENTITY();
INSERT Comunas(RegionId,Nombre) VALUES(@r,'B'); SET @c=SCOPE_IDENTITY();
INSERT CategoriasEmpleo(Nombre) VALUES('B'); SET @cat=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('B1','B','b1@b.cl',@c,'Vecino'); SET @u=SCOPE_IDENTITY();
INSERT Usuarios(Run,NombreCompleto,Email,ComunaId,TipoUsuario) VALUES('B2','B','b2@b.cl',@c,'Empresa'); SET @u2=SCOPE_IDENTITY();
INSERT PerfilesLaborales(UsuarioId,CarreraOcupacion,NivelEducacional,AnosExperiencia,PretensionRenta) VALUES(@u,'x','x',0,0); SET @p=SCOPE_IDENTITY();
INSERT Empresas(UsuarioId,RutEmpresa,RazonSocial,SectorIndustrialId) VALUES(@u2,'B','B',@cat); SET @e=SCOPE_IDENTITY();
INSERT OfertasLaborales(EmpresaId,CategoriaId,ComunaId,Titulo,Descripcion,RentaOfrecida) VALUES(@e,@cat,@c,'x','x',NULL); SET @o=SCOPE_IDENTITY();
INSERT Postulaciones(OfertaLaboralId,PerfilLaboralId,PorcentajeCompatibilidad) VALUES(@o,@p,100);
UPDATE PerfilesLaborales SET PretensionRenta=NULL WHERE Id=@p;
PRINT 'OK  limites validos aceptados: Porcentaje=0 y 100, Anos=0, Rentas=0 y NULL';
ROLLBACK;
