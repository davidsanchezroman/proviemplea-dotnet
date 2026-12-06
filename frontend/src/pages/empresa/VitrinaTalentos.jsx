// =============================================
// PROVIEMPLEA - VITRINA DE TALENTOS
// archivo: src/pages/empresa/VitrinaTalentos.jsx
// descripción: CV Ciego de talentos disponibles.
// Las empresas buscan candidatos por habilidades
// sin ver datos personales identificables.
// =============================================

import { useState, useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { empresaService, vitrinaService } from '../../services/api';
import SolicitarIntermediacionModal from '../../components/empresa/SolicitarIntermediacionModal';
import { Search, Eye, Users, Briefcase, ChevronLeft, ChevronRight } from 'lucide-react';

const TAMANO_PAGINA = 50;
const NIVELES_EDUCACION_VITRINA = ['Básica', 'Media', 'Técnica', 'Universitaria', 'Postgrado'];

const VitrinaTalentos = () => {
    const [talentos, setTalentos] = useState([]);
    const [loading, setLoading] = useState(true);
    const [busqueda, setBusqueda] = useState('');
    const [paginacion, setPaginacion] = useState({ pagina: 1, totalPaginas: 1, totalResultados: 0 });
    const [opcionesCompetencias, setOpcionesCompetencias] = useState([]);
    const [opcionesIdiomas, setOpcionesIdiomas] = useState([]);
    const [solicitudesActivas, setSolicitudesActivas] = useState(new Set());
    const [cargandoSolicitudes, setCargandoSolicitudes] = useState(true);
    const [errorSolicitudes, setErrorSolicitudes] = useState('');
    const [talentoSeleccionado, setTalentoSeleccionado] = useState(null);
    const [filtros, setFiltros] = useState({
        nivelEducacional: '',
        competencias: [],
        idiomas: [],
        anosExperienciaMinimo: '',
        rentaMaxima: '',
        incluirRentaNoInformada: true,
        soloLey21015: false,
    });
    const [error, setError] = useState('');
    const [mensaje, setMensaje] = useState('');
    const navigate = useNavigate();

    const cargarSolicitudesActivas = async () => {
        try {
            const respuesta = await empresaService.getTodasIntermediaciones();
            const solicitudes = respuesta.data.resultados || [];
            setSolicitudesActivas(new Set(
                solicitudes
                    .filter(item => !['Colocado', 'CerradoSinColocacion'].includes(item.estado))
                    .map(item => item.codigoTalento)
            ));
        } catch (err) {
            setErrorSolicitudes(err.response?.data?.detail || 'No se pudo verificar el estado de tus solicitudes.');
        } finally {
            setCargandoSolicitudes(false);
        }
    };

    const cargar = async (params = {}, pagina = 1) => {
        try {
            const res = await vitrinaService.getTalentos({
                ...params,
                pagina,
                tamanoPagina: TAMANO_PAGINA,
            });
            const resultados = res.data.resultados || [];
            setTalentos(resultados);
            setPaginacion({
                pagina: res.data.pagina || pagina,
                totalPaginas: res.data.totalPaginas || 1,
                totalResultados: res.data.totalResultados || 0,
            });
            setOpcionesCompetencias(prev => [...new Set([
                ...prev,
                ...resultados.flatMap(talento => talento.competencias || []),
            ])].sort((a, b) => a.localeCompare(b, 'es-CL')));
            setOpcionesIdiomas(prev => [...new Set([
                ...prev,
                ...resultados.flatMap(talento => (talento.idiomas || []).map(idioma => idioma.nombre)),
            ])].sort((a, b) => a.localeCompare(b, 'es-CL')));
        } catch (err) {
            setTalentos([]);
            setPaginacion({ pagina: 1, totalPaginas: 1, totalResultados: 0 });
            setError(err.response?.data?.detail || err.response?.data?.title || 'No fue posible cargar la vitrina de talentos.');
        } finally {
            setLoading(false);
        }
    };

    const parametrosBusqueda = () => ({
            carrera: busqueda.trim() || undefined,
            nivelEducacional: filtros.nivelEducacional || undefined,
            competencias: filtros.competencias,
            idiomas: filtros.idiomas,
            anosExperienciaMinimo: filtros.anosExperienciaMinimo
                ? Number(filtros.anosExperienciaMinimo) : undefined,
            rentaMaxima: filtros.rentaMaxima ? Number(filtros.rentaMaxima) : undefined,
            incluirRentaNoInformada: filtros.rentaMaxima
                ? filtros.incluirRentaNoInformada : undefined,
            soloLey21015: filtros.soloLey21015 || undefined,
        });

    const handleBuscar = (pagina = 1) => {
        setLoading(true);
        setError('');
        cargar(parametrosBusqueda(), pagina);
    };

    const alternarOpcion = (campo, opcion) => {
        setFiltros(actuales => {
            const seleccionadas = actuales[campo];
            const yaSeleccionada = seleccionadas.includes(opcion);
            if (!yaSeleccionada && seleccionadas.length >= 5) return actuales;
            return {
                ...actuales,
                [campo]: yaSeleccionada
                    ? seleccionadas.filter(valor => valor !== opcion)
                    : [...seleccionadas, opcion],
            };
        });
    };

    const limpiarFiltros = () => {
        setBusqueda('');
        setFiltros({
            nivelEducacional: '',
            competencias: [],
            idiomas: [],
            anosExperienciaMinimo: '',
            rentaMaxima: '',
            incluirRentaNoInformada: true,
            soloLey21015: false,
        });
        setLoading(true);
        setError('');
        cargar({}, 1);
    };

    const marcarSolicitudActiva = (codigoTalento) => {
        setSolicitudesActivas(prev => new Set([...prev, codigoTalento]));
    };

    const handleSolicitudCreada = (solicitud) => {
        if (solicitud?.codigoTalento) marcarSolicitudActiva(solicitud.codigoTalento);
        setError('');
        setMensaje(`La solicitud ${solicitud?.id ? `#${solicitud.id} ` : ''}quedó enviada a la OMIL. El equipo municipal coordinará el contacto.`);
        setTalentoSeleccionado(null);
        setCargandoSolicitudes(true);
        setErrorSolicitudes('');
        cargarSolicitudesActivas();
    };

    useEffect(() => {
        let activo = true;
        vitrinaService.getTalentos({ pagina: 1, tamanoPagina: TAMANO_PAGINA })
            .then(respuesta => {
                if (!activo) return;
                const resultados = respuesta.data.resultados || [];
                setTalentos(resultados);
                setPaginacion({
                    pagina: respuesta.data.pagina || 1,
                    totalPaginas: respuesta.data.totalPaginas || 1,
                    totalResultados: respuesta.data.totalResultados || 0,
                });
                setOpcionesCompetencias(prev => [...new Set([
                    ...prev,
                    ...resultados.flatMap(talento => talento.competencias || []),
                ])].sort((a, b) => a.localeCompare(b, 'es-CL')));
                setOpcionesIdiomas(prev => [...new Set([
                    ...prev,
                    ...resultados.flatMap(talento => (talento.idiomas || []).map(idioma => idioma.nombre)),
                ])].sort((a, b) => a.localeCompare(b, 'es-CL')));
            })
            .catch(err => {
                if (!activo) return;
                setTalentos([]);
                setPaginacion({ pagina: 1, totalPaginas: 1, totalResultados: 0 });
                setError(err.response?.data?.detail || err.response?.data?.title || 'No fue posible cargar la vitrina de talentos.');
            })
            .finally(() => {
                if (activo) setLoading(false);
            });

        empresaService.getTodasIntermediaciones()
            .then(respuesta => {
                if (!activo) return;
                const solicitudes = respuesta.data.resultados || [];
                setSolicitudesActivas(new Set(
                    solicitudes
                        .filter(item => !['Colocado', 'CerradoSinColocacion'].includes(item.estado))
                        .map(item => item.codigoTalento)
                ));
            })
            .catch(err => {
                if (activo) setErrorSolicitudes(err.response?.data?.detail || 'No se pudo verificar el estado de tus solicitudes.');
            })
            .finally(() => {
                if (activo) setCargandoSolicitudes(false);
            });

        return () => { activo = false; };
    }, []);

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 space-y-6">

                        {/* Header */}
                        <div>
                            <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>
                                Vitrina de Talentos
                            </h1>
                            <p className="text-slate-500 text-sm mt-1">
                                Perfiles laborales de vecinos de Providencia — sin datos personales identificables.
                            </p>
                        </div>

                        {/* Banner CV Ciego */}
                        <div className="bg-[#0F243E] rounded-2xl p-5 flex items-start gap-4">
                            <div className="w-10 h-10 rounded-xl flex items-center justify-center shrink-0"
                                style={{ backgroundColor: 'rgba(65,152,180,0.3)' }}>
                                <Eye className="w-5 h-5" style={{ color: '#4198B4' }} />
                            </div>
                            <div>
                                <p className="font-bold text-white text-sm">CV Ciego activado</p>
                                <p className="text-slate-300 text-xs mt-1 leading-relaxed">
                                    Los perfiles no muestran nombre, foto, edad, género ni dirección.
                                    Para contactar a un talento debes solicitar intermediación a la OMIL Municipal.
                                </p>
                            </div>
                        </div>

                        {/* Buscador y filtros */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-5 space-y-4">
                            <div className="flex gap-3">
                                <div className="flex-1 relative">
                                    <Search className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-slate-400" />
                                    <input
                                        type="text"
                                        value={busqueda}
                                        onChange={e => setBusqueda(e.target.value)}
                                        placeholder="Buscar por carrera o especialidad..."
                                        className="w-full pl-10 pr-4 py-2.5 text-sm border border-slate-200
                      rounded-xl outline-none transition-all focus:border-[#4198B4]
                      focus:ring-2 focus:ring-[#4198B4]/20"
                                        onKeyDown={e => e.key === 'Enter' && handleBuscar()}
                                    />
                                </div>
                                <button onClick={() => handleBuscar(1)}
                                    className="px-5 py-2.5 rounded-xl text-white text-sm font-bold
                    transition-opacity hover:opacity-90"
                                    style={{ backgroundColor: '#4198B4' }}>
                                    Buscar
                                </button>
                            </div>

                            <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
                                <select
                                value={filtros.nivelEducacional}
                                onChange={e => setFiltros({ ...filtros, nivelEducacional: e.target.value })}
                                    className="px-3 py-2 text-xs border border-slate-200 rounded-xl outline-none
                    text-slate-600 focus:border-[#4198B4]">
                                    <option value="">Nivel educacional</option>
                                    {NIVELES_EDUCACION_VITRINA.map(nivel => (
                                        <option key={nivel} value={nivel}>{nivel}</option>
                                    ))}
                                </select>
                                <label className="flex items-center gap-2 rounded-xl border border-slate-200 px-3 py-2 text-xs font-semibold text-slate-600">
                                    <input
                                        type="number"
                                        min="0"
                                        max="60"
                                        value={filtros.anosExperienciaMinimo}
                                        onChange={e => setFiltros({ ...filtros, anosExperienciaMinimo: e.target.value })}
                                        className="w-16 border-0 bg-transparent p-0 text-xs outline-none focus:ring-0"
                                        aria-label="Años mínimos de experiencia"
                                    />
                                    Años mínimos de experiencia
                                </label>
                                <label className="flex items-center gap-2 rounded-xl border border-slate-200 px-3 py-2 text-xs font-semibold text-slate-600">
                                    <span>Renta máxima</span>
                                    <input
                                        type="number"
                                        min="0"
                                        max="100000000"
                                        step="10000"
                                        value={filtros.rentaMaxima}
                                        onChange={e => setFiltros({ ...filtros, rentaMaxima: e.target.value })}
                                        className="min-w-0 flex-1 border-0 bg-transparent p-0 text-xs outline-none focus:ring-0"
                                        aria-label="Renta máxima en pesos"
                                        placeholder="CLP"
                                    />
                                </label>
                                <div className="flex flex-col justify-center gap-2 rounded-xl border border-slate-200 px-3 py-2">
                                    <label className="flex items-center gap-2 text-xs font-semibold text-slate-600">
                                        <input
                                            type="checkbox"
                                            checked={filtros.soloLey21015}
                                            onChange={e => setFiltros({ ...filtros, soloLey21015: e.target.checked })}
                                            className="rounded border-slate-300 text-[#287A96] focus:ring-[#4198B4]"
                                        />
                                        Solo perfiles con marca Ley 21.015
                                    </label>
                                    {filtros.rentaMaxima && (
                                        <label className="flex items-center gap-2 text-xs text-slate-500">
                                            <input
                                                type="checkbox"
                                                checked={filtros.incluirRentaNoInformada}
                                                onChange={e => setFiltros({ ...filtros, incluirRentaNoInformada: e.target.checked })}
                                                className="rounded border-slate-300 text-[#287A96] focus:ring-[#4198B4]"
                                            />
                                            Incluir perfiles sin renta informada
                                        </label>
                                    )}
                                </div>
                                {[
                                    { campo: 'competencias', titulo: 'Competencias técnicas', opciones: opcionesCompetencias },
                                    { campo: 'idiomas', titulo: 'Idiomas', opciones: opcionesIdiomas },
                                ].map(({ campo, titulo, opciones }) => (
                                    <fieldset key={campo} className="rounded-xl border border-slate-200 px-3 py-2">
                                        <legend className="px-1 text-xs font-semibold text-slate-600">
                                            {titulo} · hasta 5
                                        </legend>
                                        <div className="max-h-28 space-y-1 overflow-y-auto">
                                            {opciones.length ? opciones.map(opcion => (
                                                <label key={opcion} className="flex items-center gap-2 text-xs text-slate-600">
                                                    <input
                                                        type="checkbox"
                                                        checked={filtros[campo].includes(opcion)}
                                                        disabled={!filtros[campo].includes(opcion) && filtros[campo].length >= 5}
                                                        onChange={() => alternarOpcion(campo, opcion)}
                                                        className="rounded border-slate-300 text-[#287A96] focus:ring-[#4198B4]"
                                                    />
                                                    <span>{opcion}</span>
                                                </label>
                                            )) : (
                                                <p className="text-xs text-slate-400">
                                                    {loading ? 'Cargando opciones…' : 'No hay opciones disponibles.'}
                                                </p>
                                            )}
                                        </div>
                                    </fieldset>
                                ))}
                                <div className="flex flex-wrap items-center gap-2">
                                    <button onClick={() => handleBuscar(1)}
                                        className="rounded-xl px-4 py-2 text-xs font-bold text-white transition-opacity hover:opacity-90"
                                        style={{ backgroundColor: '#4198B4' }}>
                                        Aplicar filtros
                                    </button>
                                    <button onClick={limpiarFiltros}
                                    className="px-3 py-2 text-xs font-semibold text-slate-500 hover:text-slate-700
                    border border-slate-200 rounded-xl transition-colors">
                                    Limpiar filtros
                                    </button>
                                </div>
                            </div>
                        </div>

                        {error && (
                            <div role="alert" className="rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                                {error}
                            </div>
                        )}
                        {mensaje && (
                            <div role="status" className="rounded-xl border border-green-200 bg-green-50 p-4 text-sm text-green-800">
                                {mensaje}
                            </div>
                        )}
                        {errorSolicitudes && (
                            <div role="status" className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900">
                                {errorSolicitudes} Puedes enviar una solicitud; el servidor impedirá duplicados activos.
                            </div>
                        )}

                        {/* Grid de talentos */}
                        {loading ? (
                            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
                                {[1, 2, 3, 4, 5, 6].map(i => (
                                    <div key={i} className="bg-white rounded-2xl border border-slate-100 p-5 animate-pulse">
                                        <div className="h-4 bg-slate-100 rounded w-1/3 mb-3" />
                                        <div className="h-3 bg-slate-100 rounded w-2/3 mb-2" />
                                        <div className="h-3 bg-slate-100 rounded w-1/2" />
                                    </div>
                                ))}
                            </div>
                        ) : talentos.length === 0 ? (
                            <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-16 text-center">
                                <Users className="w-12 h-12 text-slate-200 mx-auto mb-4" />
                                <h3 className="font-bold text-slate-700 mb-2">Sin resultados</h3>
                                <p className="text-sm text-slate-500">
                                    No hay talentos disponibles con los filtros seleccionados.
                                </p>
                            </div>
                        ) : (
                            <>
                            <p className="text-xs text-slate-500">
                                {paginacion.totalResultados} perfil{paginacion.totalResultados === 1 ? '' : 'es'} disponible{paginacion.totalResultados === 1 ? '' : 's'}
                            </p>
                            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
                                {talentos.map((talento, idx) => (
                                    <div key={talento.codigoTalento || idx}
                                        className="bg-white rounded-2xl border border-slate-100 shadow-sm
                      hover:shadow-md transition-all hover:-translate-y-0.5 p-5 space-y-4">

                                        {/* Header */}
                                        <div className="flex items-start justify-between">
                                            <div>
                                                <p className="font-mono text-[10px] font-bold text-slate-400 uppercase">
                                                    Código oficial
                                                </p>
                                                <p className="font-black text-sm" style={{ color: '#0F243E' }}>
                                                    {talento.codigoTalento || `PVD-2026-${String(idx + 1).padStart(3, '0')}`}
                                                </p>
                                                <p className="text-xs text-slate-500 mt-0.5">
                                                    {talento.carreraOcupacion || 'Sin carrera especificada'}
                                                </p>
                                            </div>
                                            {talento.discapacidadLey21015 && (
                                                <span className="text-[10px] font-bold bg-purple-100 text-purple-700
                          px-2 py-0.5 rounded-full border border-purple-200">
                                                    Ley 21.015
                                                </span>
                                            )}
                                        </div>

                                        {talento.resumenLaboral && (
                                            <p className="line-clamp-3 text-xs leading-5 text-slate-600">
                                                {talento.resumenLaboral}
                                            </p>
                                        )}

                                        {/* Nivel educacional */}
                                        {talento.nivelEducacional && (
                                            <div className="flex items-center gap-2 text-xs text-slate-600">
                                                <Briefcase className="w-3.5 h-3.5 text-slate-400" />
                                                {talento.nivelEducacional}
                                            </div>
                                        )}

                                        {/* Competencias */}
                                        {talento.competencias?.length > 0 && (
                                            <div className="flex flex-wrap gap-1.5">
                                                {talento.competencias.slice(0, 3).map((comp, i) => (
                                                    <span key={i} className="text-[10px] font-semibold px-2 py-0.5
                            bg-slate-100 text-slate-600 rounded-lg">
                                                        {comp.nombre || comp}
                                                    </span>
                                                ))}
                                                {talento.competencias.length > 3 && (
                                                    <span className="text-[10px] text-slate-400 self-center">
                                                        +{talento.competencias.length - 3}
                                                    </span>
                                                )}
                                            </div>
                                        )}

                                        {/* Disponibilidad */}
                                        <div className="space-y-1.5">
                                            <div className="flex items-center gap-1.5">
                                                <div className="w-1.5 h-1.5 bg-green-500 rounded-full" />
                                                <p className="text-xs text-slate-500">
                                                    {talento.anosExperiencia} años de experiencia
                                                </p>
                                            </div>
                                            {talento.rangoRenta && (
                                                <p className="text-xs text-slate-500">
                                                    Renta: {talento.rangoRenta}
                                                </p>
                                            )}
                                        </div>

                                        {/* Botones */}
                                        <div className="flex gap-2 pt-1">
                                            <button
                                                onClick={() => navigate(`/empresa/talento/${talento.codigoTalento}`)}
                                                className="flex-1 py-2 text-xs font-bold rounded-xl border-2
                          transition-all hover:bg-slate-50"
                                                style={{ borderColor: '#4198B4', color: '#4198B4' }}>
                                                Ver perfil
                                            </button>
                                            <button
                                                onClick={() => setTalentoSeleccionado(talento)}
                                                disabled={cargandoSolicitudes || solicitudesActivas.has(talento.codigoTalento)}
                                                className="flex-1 py-2 text-xs font-bold rounded-xl text-white
                          transition-opacity hover:opacity-90 disabled:opacity-60
                          flex items-center justify-center gap-1"
                                                style={{ backgroundColor: solicitudesActivas.has(talento.codigoTalento) ? '#64748b' : '#0F243E' }}>
                                                {solicitudesActivas.has(talento.codigoTalento)
                                                    ? 'Solicitud enviada'
                                                    : 'Solicitar intermediación OMIL'}
                                            </button>
                                        </div>
                                    </div>
                                ))}
                            </div>
                            {paginacion.totalPaginas > 1 && (
                                <nav aria-label="Paginación de talentos" className="flex items-center justify-between gap-4">
                                    <p className="text-xs text-slate-500">Página {paginacion.pagina} de {paginacion.totalPaginas}</p>
                                    <div className="flex gap-2">
                                        <button
                                            type="button"
                                            disabled={paginacion.pagina <= 1 || loading}
                                            onClick={() => handleBuscar(paginacion.pagina - 1)}
                                            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-semibold text-slate-700 disabled:opacity-40"
                                        >
                                            <ChevronLeft className="h-4 w-4" />Anterior
                                        </button>
                                        <button
                                            type="button"
                                            disabled={paginacion.pagina >= paginacion.totalPaginas || loading}
                                            onClick={() => handleBuscar(paginacion.pagina + 1)}
                                            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-semibold text-slate-700 disabled:opacity-40"
                                        >
                                            Siguiente<ChevronRight className="h-4 w-4" />
                                        </button>
                                    </div>
                                </nav>
                            )}
                            </>
                        )}
                        <SolicitarIntermediacionModal
                            key={talentoSeleccionado?.codigoTalento || 'cerrado'}
                            talento={talentoSeleccionado}
                            onClose={() => setTalentoSeleccionado(null)}
                            onCreated={handleSolicitudCreada}
                            onDuplicate={marcarSolicitudActiva}
                        />
                    </main>
                </div>
            </div>
        </div>
    );
};

export default VitrinaTalentos;
