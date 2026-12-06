-- PROVIEMPLEA - V21: une el CV ciego de develop-gm con la intermediación OMIL de develop.
-- 1. Copia HistorialEtapasSolicitud (V16) a BitacoraIntermediacion con los estados de V19.
--    La tabla de V16 queda como respaldo sin uso. Cada fila copiada lleva "[V16 #id]" en la
--    observación, lo que evita duplicarla si la migración se vuelve a aplicar.
--    Las filas sin actor (reconstruidas por V16) se atribuyen al primer administrador OMIL.
-- 2. Restituye la coherencia Estado/ProcesoActivo que tenía V16 (V18 la retiró), ahora con los
--    estados de V19.
-- 3. Vuelve a crear vw_cv_ciego como en V20, con el filtro de contratados de V16:
--    un talento colocado sale de la vitrina hasta que vuelva a publicarse.
-- Compatible con SQL Server 2019 e idempotente.
USE ProviEmpleaDB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.HistorialEtapasSolicitud', N'U') IS NOT NULL
BEGIN
    DECLARE @adminOmil INT = (
        SELECT MIN(Id) FROM dbo.Usuarios WHERE TipoUsuario = N'AdminOMIL');

    WITH Copia AS (
        SELECT
            h.Id,
            h.SolicitudTalentoId,
            COALESCE(h.ActorUsuarioId, @adminOmil) AS ActorUsuarioId,
            h.EstadoAnterior,
            h.EstadoNuevo,
            h.Motivo,
            h.FechaUtc,
            CASE e.Nuevo
                WHEN N'NuevaSolicitud' THEN N'Creacion'
                WHEN N'DerivadoEmpresa' THEN N'Derivacion'
                WHEN N'CerradoSinColocacion' THEN N'Cierre'
                ELSE N'CambioEstado'
            END AS TipoAccion,
            e.Anterior,
            e.Nuevo
        FROM dbo.HistorialEtapasSolicitud h
        CROSS APPLY (
            SELECT
                CASE h.EstadoAnterior
                    WHEN N'Pendiente OMIL' THEN N'NuevaSolicitud'
                    WHEN N'Autorizada' THEN N'EnGestion'
                    WHEN N'Entrevista' THEN N'DerivadoEmpresa'
                    WHEN N'Contratado' THEN N'Colocado'
                    WHEN N'No seleccionado' THEN N'CerradoSinColocacion'
                    WHEN N'Cerrada' THEN N'CerradoSinColocacion'
                END AS Anterior,
                CASE h.EstadoNuevo
                    WHEN N'Pendiente OMIL' THEN N'NuevaSolicitud'
                    WHEN N'Autorizada' THEN N'EnGestion'
                    WHEN N'Entrevista' THEN N'DerivadoEmpresa'
                    WHEN N'Contratado' THEN N'Colocado'
                    WHEN N'No seleccionado' THEN N'CerradoSinColocacion'
                    WHEN N'Cerrada' THEN N'CerradoSinColocacion'
                END AS Nuevo
        ) e
    )
    INSERT dbo.BitacoraIntermediacion
        (IdSolicitud, ActorUsuarioId, ActorRol, TipoAccion, EstadoAnterior, EstadoNuevo, Observacion, FechaRegistro)
    SELECT
        c.SolicitudTalentoId,
        c.ActorUsuarioId,
        CASE WHEN u.TipoUsuario = N'AdminOMIL' THEN N'AdminOMIL' ELSE N'Empresa' END,
        c.TipoAccion,
        c.Anterior,
        c.Nuevo,
        CONCAT(N'[V16 #', c.Id, N'] Etapa ', c.EstadoNuevo,
               CASE WHEN c.Motivo IS NULL THEN N'' ELSE N': ' + c.Motivo END),
        c.FechaUtc
    FROM Copia c
    JOIN dbo.Usuarios u ON u.Id = c.ActorUsuarioId
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.BitacoraIntermediacion b
        WHERE b.IdSolicitud = c.SolicitudTalentoId
          AND b.Observacion LIKE CONCAT(N'[[]V16 #', c.Id, N'] %'));
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_SolicitudesTalento_ProcesoActivo')
    ALTER TABLE dbo.SolicitudesTalento WITH CHECK ADD CONSTRAINT CK_SolicitudesTalento_ProcesoActivo
        CHECK ((ProcesoActivo = 1 AND Estado IN (N'NuevaSolicitud', N'EnGestion', N'DerivadoEmpresa'))
            OR (ProcesoActivo = 0 AND Estado IN (N'Colocado', N'CerradoSinColocacion')));
GO

CREATE OR ALTER VIEW dbo.vw_cv_ciego
AS
SELECT
    CONCAT('TAL-', RIGHT(CONCAT('000000', p.Id), 6)) AS CodigoTalento,
    p.CarreraOcupacion COLLATE Latin1_General_CI_AI AS CarreraOcupacion,
    p.ResumenLaboral COLLATE Latin1_General_CI_AI AS ResumenLaboral,
    p.NivelEducacional COLLATE Latin1_General_CI_AI AS NivelEducacional,
    p.AnosExperiencia,
    p.CompetenciasTecnicas COLLATE Latin1_General_CI_AI AS CompetenciasTecnicas,
    COALESCE((
        SELECT STRING_AGG(
            CONVERT(NVARCHAR(MAX), CONCAT(i.Nombre, CASE WHEN i.Nivel IS NULL THEN N'' ELSE N' ' + i.Nivel END)),
            N', '
        ) WITHIN GROUP (ORDER BY i.Id)
        FROM dbo.IdiomasPerfil i
        WHERE i.PerfilLaboralId = p.Id
    ), N'') COLLATE Latin1_General_CI_AI AS Idiomas,
    COALESCE((
        SELECT i.Nombre COLLATE Latin1_General_CI_AI AS Nombre,
               i.Nivel COLLATE Latin1_General_CI_AI AS Nivel
        FROM dbo.IdiomasPerfil i
        WHERE i.PerfilLaboralId = p.Id
        ORDER BY i.Id
        FOR JSON PATH, INCLUDE_NULL_VALUES
    ), N'[]') AS IdiomasJson,
    COALESCE((
        SELECT
            a.NivelEducacional COLLATE Latin1_General_CI_AI AS NivelEducacional,
            CASE WHEN a.EnCurso = 1 THEN NULL ELSE YEAR(a.FechaTermino) END AS AnioEgreso,
            CASE WHEN a.NivelEducacional IN (N'Técnica', N'Universitaria')
                 THEN a.Titulo COLLATE Latin1_General_CI_AI END AS Carrera,
            a.EnCurso
        FROM dbo.AntecedentesEducacionales a
        WHERE a.PerfilLaboralId = p.Id
        ORDER BY a.FechaInicio DESC, a.Id DESC
        FOR JSON PATH, INCLUDE_NULL_VALUES
    ), N'[]') AS AntecedentesEducacionalesJson,
    COALESCE((
        SELECT
            e.Empresa COLLATE Latin1_General_CI_AI AS Empresa,
            e.Cargo COLLATE Latin1_General_CI_AI AS Cargo,
            YEAR(e.FechaInicio) AS AnioInicio,
            YEAR(e.FechaTermino) AS AnioTermino,
            e.Descripcion COLLATE Latin1_General_CI_AI AS Descripcion,
            e.ActualmenteTrabajando
        FROM dbo.ExperienciasLaborales e
        WHERE e.PerfilLaboralId = p.Id
        ORDER BY e.FechaInicio DESC, e.Id DESC
        FOR JSON PATH, INCLUDE_NULL_VALUES
    ), N'[]') AS ExperienciasLaboralesJson,
    COALESCE((
        SELECT c.Nombre COLLATE Latin1_General_CI_AI AS Nombre,
               c.AnioObtencion
        FROM dbo.CursosComplementarios c
        WHERE c.PerfilLaboralId = p.Id
        ORDER BY c.AnioObtencion DESC, c.Id
        FOR JSON PATH, INCLUDE_NULL_VALUES
    ), N'[]') AS CursosComplementariosJson,
    CASE WHEN ci.Aceptado = 1 THEN p.DiscapacidadLey21015 ELSE NULL END AS DiscapacidadLey21015,
    CASE
        WHEN p.PretensionRenta IS NULL THEN 0
        WHEN p.PretensionRenta < 500000 THEN 1
        WHEN p.PretensionRenta < 800000 THEN 2
        WHEN p.PretensionRenta < 1200000 THEN 3
        WHEN p.PretensionRenta < 1800000 THEN 4
        ELSE 5
    END AS RangoRentaOrden,
    CASE
        WHEN p.PretensionRenta IS NULL THEN N'No informada'
        WHEN p.PretensionRenta < 500000 THEN N'Menos de $500.000'
        WHEN p.PretensionRenta < 800000 THEN N'$500.000 - $799.999'
        WHEN p.PretensionRenta < 1200000 THEN N'$800.000 - $1.199.999'
        WHEN p.PretensionRenta < 1800000 THEN N'$1.200.000 - $1.799.999'
        ELSE N'$1.800.000 o más'
    END AS RangoRenta
FROM dbo.PerfilesLaborales p
INNER JOIN dbo.Usuarios u ON u.Id = p.UsuarioId
OUTER APPLY (
    SELECT TOP (1) c.Aceptado
    FROM dbo.Consentimientos c
    WHERE c.UsuarioId = u.Id AND c.Tipo = N'DatosPersonales'
    ORDER BY c.FechaUtc DESC, c.Id DESC
) cg
OUTER APPLY (
    SELECT TOP (1) c.Aceptado
    FROM dbo.Consentimientos c
    WHERE c.UsuarioId = u.Id AND c.Tipo = N'InclusionLaboral'
    ORDER BY c.FechaUtc DESC, c.Id DESC
) ci
WHERE u.TipoUsuario = N'Vecino'
  AND u.Activo = 1
  AND u.EstadoValidacion = N'Aprobada'
  AND cg.Aceptado = 1
  -- V16/V21: un talento colocado sale de la vitrina hasta que vuelva a publicarse.
  AND p.FechaContratacionUtc IS NULL;
GO
