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

const FILTROS_INICIALES = {
    nivelEducacional: '',
    discapacidadLey21015: '',
    competencias: '',
    idiomas: '',
    anosExperienciaMinimo: '',
    rentaMaxima: '',
    incluirRentaNoInformada: true,
};

// "C#, SQL" → ['C#', 'SQL'] (la API acepta hasta 5 términos y exige todos).
const terminos = (texto) => {
    const lista = texto.split(',').map(t => t.trim()).filter(Boolean).slice(0, 5);
    return lista.length ? lista : undefined;
};

const VitrinaTalentos = () => {
    const [talentos, setTalentos] = useState([]);
    const [paginacion, setPaginacion] = useState({ pagina: 1, totalPaginas: 1, totalResultados: 0 });
    const [loading, setLoading] = useState(true);
    const [busqueda, setBusqueda] = useState('');
    const [solicitudesActivas, setSolicitudesActivas] = useState(new Set());
    const [cargandoSolicitudes, setCargandoSolicitudes] = useState(true);
    const [errorSolicitudes, setErrorSolicitudes] = useState('');
    const [talentoSeleccionado, setTalentoSeleccionado] = useState(null);
    const [filtros, setFiltros] = useState(FILTROS_INICIALES);
    const [error, setError] = useState('');
    const [mensaje, setMensaje] = useState('');
    const navigate = useNavigate();

    // Los indicadores de carga se encienden en quien llama: el estado inicial ya parte cargando.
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
            const res = await vitrinaService.getTalentos({ ...params, pagina });
            setTalentos(res.data.resultados || []);
            setPaginacion({
                pagina: res.data.pagina || pagina,
                totalPaginas: res.data.totalPaginas || 1,
                totalResultados: res.data.totalResultados || 0,
            });
        } catch (err) {
            setTalentos([]);
            setPaginacion({ pagina: 1, totalPaginas: 1, totalResultados: 0 });
            setError(err.response?.data?.detail || err.response?.data?.title || 'No fue posible cargar la vitrina de talentos.');
        } finally {
            setLoading(false);
        }
    };

    // Cambiar de página reaplica los filtros que estén en pantalla.
    const handleBuscar = (pagina = 1) => {
        setLoading(true);
        setError('');
        cargar({
            carrera: busqueda.trim() || undefined,
            nivelEducacional: filtros.nivelEducacional || undefined,
            soloLey21015: filtros.discapacidadLey21015 === 'true',
            competencias: terminos(filtros.competencias),
            idiomas: terminos(filtros.idiomas),
            anosExperienciaMinimo: filtros.anosExperienciaMinimo || undefined,
            rentaMaxima: filtros.rentaMaxima || undefined,
            incluirRentaNoInformada: filtros.rentaMaxima ? filtros.incluirRentaNoInformada : undefined,
        }, pagina);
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
        const inicial = async () => {
            await Promise.all([cargar(), cargarSolicitudesActivas()]);
        };
        inicial();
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
                                <button onClick={() => handleBuscar()}
                                    className="px-5 py-2.5 rounded-xl text-white text-sm font-bold
                    transition-opacity hover:opacity-90"
                                    style={{ backgroundColor: '#4198B4' }}>
                                    Buscar
                                </button>
                            </div>

                            <div className="flex flex-wrap gap-3">
                                <select
                                value={filtros.nivelEducacional}
                                onChange={e => setFiltros({ ...filtros, nivelEducacional: e.target.value })}
                                    className="px-3 py-2 text-xs border border-slate-200 rounded-xl outline-none
                    text-slate-600 focus:border-[#4198B4]">
                                    <option value="">Nivel educacional</option>
                                <option value="Básica">Básica</option>
                                <option value="Media">Media</option>
                                <option value="Técnica">Técnica</option>
                                    <option value="Universitaria">Universitaria</option>
                                    <option value="Postgrado">Postgrado</option>
                                </select>
                                <select
                                value={filtros.discapacidadLey21015}
                                onChange={e => setFiltros({ ...filtros, discapacidadLey21015: e.target.value })}
                                    className="px-3 py-2 text-xs border border-slate-200 rounded-xl outline-none
                    text-slate-600 focus:border-[#4198B4]">
                                <option value="">Sin filtro Ley 21.015</option>
                                    <option value="true">Solo Ley 21.015</option>
                                </select>
                                <input
                                    type="text"
                                    aria-label="Competencias"
                                    value={filtros.competencias}
                                    onChange={e => setFiltros({ ...filtros, competencias: e.target.value })}
                                    placeholder="Competencias (ej.: Excel, SQL)"
                                    className="px-3 py-2 text-xs border border-slate-200 rounded-xl outline-none text-slate-600 focus:border-[#4198B4]"
                                />
                                <input
                                    type="text"
                                    aria-label="Idiomas"
                                    value={filtros.idiomas}
                                    onChange={e => setFiltros({ ...filtros, idiomas: e.target.value })}
                                    placeholder="Idiomas (ej.: Inglés)"
                                    className="px-3 py-2 text-xs border border-slate-200 rounded-xl outline-none text-slate-600 focus:border-[#4198B4]"
                                />
                                <input
                                    type="number"
                                    min="0"
                                    max="60"
                                    aria-label="Años de experiencia mínimos"
                                    value={filtros.anosExperienciaMinimo}
                                    onChange={e => setFiltros({ ...filtros, anosExperienciaMinimo: e.target.value })}
                                    placeholder="Años mín."
                                    className="w-28 px-3 py-2 text-xs border border-slate-200 rounded-xl outline-none text-slate-600 focus:border-[#4198B4]"
                                />
                                <input
                                    type="number"
                                    min="0"
                                    step="50000"
                                    aria-label="Renta máxima"
                                    value={filtros.rentaMaxima}
                                    onChange={e => setFiltros({ ...filtros, rentaMaxima: e.target.value })}
                                    placeholder="Renta máx. ($)"
                                    className="w-36 px-3 py-2 text-xs border border-slate-200 rounded-xl outline-none text-slate-600 focus:border-[#4198B4]"
                                />
                                <label className="flex items-center gap-2 text-xs text-slate-600">
                                    <input
                                        type="checkbox"
                                        checked={filtros.incluirRentaNoInformada}
                                        onChange={e => setFiltros({ ...filtros, incluirRentaNoInformada: e.target.checked })}
                                    />
                                    Incluir renta no informada
                                </label>
                                <button onClick={() => handleBuscar()}
                                    className="px-3 py-2 text-xs font-semibold text-white rounded-xl"
                                    style={{ backgroundColor: '#4198B4' }}>
                                    Aplicar filtros
                                </button>
                                <button onClick={() => { setBusqueda(''); setFiltros(FILTROS_INICIALES); setLoading(true); setError(''); cargar(); }}
                                    className="px-3 py-2 text-xs font-semibold text-slate-500 hover:text-slate-700
                    border border-slate-200 rounded-xl transition-colors">
                                    Limpiar filtros
                                </button>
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
                        )}
                        {paginacion.totalPaginas > 1 && (
                            <nav aria-label="Paginación de talentos" className="flex items-center justify-between gap-4">
                                <p className="text-xs text-slate-500" aria-live="polite">
                                    Página {paginacion.pagina} de {paginacion.totalPaginas} · {paginacion.totalResultados} perfiles
                                </p>
                                <div className="flex gap-2">
                                    <button type="button" disabled={paginacion.pagina <= 1 || loading}
                                        onClick={() => handleBuscar(paginacion.pagina - 1)}
                                        className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-semibold text-slate-700 disabled:opacity-40">
                                        <ChevronLeft className="h-4 w-4" />Anterior
                                    </button>
                                    <button type="button" disabled={paginacion.pagina >= paginacion.totalPaginas || loading}
                                        onClick={() => handleBuscar(paginacion.pagina + 1)}
                                        className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-semibold text-slate-700 disabled:opacity-40">
                                        Siguiente<ChevronRight className="h-4 w-4" />
                                    </button>
                                </div>
                            </nav>
                        )}
                        {/* Un solo modal: dentro de cada tarjeta se abría uno por talento. */}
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
