import { useEffect, useState } from 'react';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import IntermediacionDetalleDrawer from '../../components/admin/IntermediacionDetalleDrawer';
import { DESCARTE_EMPRESA, ESTADOS_INTERMEDIACION, ETAPAS_EMPRESA } from '../../constants/api';
import { intermediacionOmilService } from '../../services/api';
import { esEstadoFinalIntermediacion, mapearErrorApi } from '../../utils/intermediacion';
import { formatearFechaRelativa } from '../../utils/formatters';
import {
    AlertCircle, AlertTriangle, BriefcaseBusiness, CheckCircle, ChevronLeft,
    ChevronRight, Clock3, Inbox, Search, ShieldCheck, Users,
} from 'lucide-react';

const TAMANO_PAGINA = 20;

const tarjetasKpi = [
    { key: 'nuevas', etiqueta: 'Nuevas sin atender', filtro: 'NuevaSolicitud', icono: Inbox },
    { key: 'enGestion', etiqueta: 'En gestión', filtro: 'EnGestion', icono: Clock3 },
    { key: 'derivadas', etiqueta: 'Derivadas a empresa', filtro: 'DerivadoEmpresa', icono: BriefcaseBusiness },
    { key: 'colocadasMes', etiqueta: 'Colocadas este mes', filtro: 'Colocado', icono: CheckCircle },
];

const SeguimientoProcesos = () => {
    const [pagina, setPagina] = useState(1);
    const [totalPaginas, setTotalPaginas] = useState(1);
    const [totalResultados, setTotalResultados] = useState(0);
    const [estado, setEstado] = useState('');
    const [soloInclusion, setSoloInclusion] = useState(false);
    const [busqueda, setBusqueda] = useState('');
    const [empresaId, setEmpresaId] = useState('');
    const [empresas, setEmpresas] = useState([]);
    const [respuesta, setRespuesta] = useState(null);
    const [cargando, setCargando] = useState(true);
    const [error, setError] = useState('');
    const [casoSeleccionado, setCasoSeleccionado] = useState(null);
    const [actualizacion, setActualizacion] = useState(0);

    useEffect(() => {
        intermediacionOmilService.empresas()
            .then(r => setEmpresas(r.data))
            .catch(() => setEmpresas([]));   // sin lista, el filtro no se ofrece; la bandeja sigue funcionando
    }, []);

    useEffect(() => {
        let activo = true;
        const temporizador = setTimeout(async () => {
            setCargando(true);
            setError('');
            try {
                const resultado = await intermediacionOmilService.listar({
                    estado: estado || undefined,
                    soloInclusionLey21015: soloInclusion || undefined,
                    busqueda: busqueda.trim() || undefined,
                    empresaId: empresaId || undefined,
                    pagina,
                    tamanoPagina: TAMANO_PAGINA,
                });
                if (!activo) return;
                setRespuesta(resultado.data);
                setTotalPaginas(resultado.data.solicitudes.totalPaginas || 1);
                setTotalResultados(resultado.data.solicitudes.totalResultados || 0);
            } catch (err) {
                if (activo) setError(mapearErrorApi(err, 'No fue posible cargar la bandeja de intermediación.'));
            } finally {
                if (activo) setCargando(false);
            }
        }, 250);
        return () => {
            activo = false;
            clearTimeout(temporizador);
        };
    }, [estado, soloInclusion, busqueda, empresaId, pagina, actualizacion]);

    const seleccionarKpi = (filtro) => {
        setEstado(actual => actual === filtro ? '' : filtro);
        setPagina(1);
    };

    const limpiarFiltros = () => {
        setEstado('');
        setSoloInclusion(false);
        setBusqueda('');
        setEmpresaId('');
        setPagina(1);
    };

    const kpis = respuesta?.kpis || {};
    const solicitudes = respuesta?.solicitudes?.resultados || [];
    const alertaSla = kpis.nuevasConAlertaSla48h || 0;

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="min-w-0 flex-1 max-lg:pb-20 space-y-6">
                        <header className="flex flex-wrap items-start justify-between gap-4">
                            <div>
                                <h1 className="text-2xl font-black text-[#0F243E]">Seguimiento de intermediaciones</h1>
                                <p className="mt-1 text-sm text-slate-500">
                                    Centro operativo OMIL para coordinar cada caso y registrar su trazabilidad.
                                </p>
                            </div>
                            <span className="inline-flex items-center gap-2 rounded-xl border border-[#B8DCE6] bg-[#E8F4F7] px-3 py-2 text-xs font-bold text-[#0F4D63]">
                                <ShieldCheck className="h-4 w-4" /> Acceso interno auditado
                            </span>
                        </header>

                        <section aria-label="Indicadores de intermediación" className="grid grid-cols-1 gap-3 sm:grid-cols-2 xl:grid-cols-4">
                            {tarjetasKpi.map(({ key, etiqueta, filtro, icono: Icono }) => {
                                const activa = estado === filtro;
                                const valor = key === 'nuevas' ? kpis.totalNuevas
                                    : key === 'colocadasMes' ? kpis.colocadasMes
                                        : kpis[key];
                                return (
                                    <button
                                        type="button"
                                        key={key}
                                        aria-pressed={activa}
                                        onClick={() => seleccionarKpi(filtro)}
                                        className={`rounded-2xl border p-4 text-left shadow-sm transition hover:-translate-y-0.5 hover:shadow-md ${activa ? 'border-[#4198B4] ring-2 ring-[#4198B4]/20' : 'border-slate-100'} bg-white`}
                                    >
                                        <span className="flex items-start justify-between gap-2">
                                            <span className="text-xs font-semibold text-slate-500">{etiqueta}</span>
                                            <span className="rounded-xl bg-[#E8F4F7] p-2 text-[#287A96]">
                                                <Icono className="h-4 w-4" aria-hidden="true" />
                                            </span>
                                        </span>
                                        <span className="mt-3 block text-3xl font-black text-[#0F243E]">
                                            {cargando && valor === undefined ? '—' : valor ?? 0}
                                        </span>
                                        {key === 'nuevas' && alertaSla > 0 && (
                                            <span className="mt-2 inline-flex items-center gap-1.5 rounded-lg bg-red-50 px-2 py-1 text-xs font-bold text-red-700">
                                                <AlertTriangle className="h-3.5 w-3.5" />
                                                {alertaSla} con más de 48 h
                                            </span>
                                        )}
                                        {key === 'colocadasMes' && (
                                            <span className="mt-2 block text-[11px] text-slate-400">
                                                Al pulsar, muestra todas las colocadas
                                            </span>
                                        )}
                                    </button>
                                );
                            })}
                        </section>

                        <section className="space-y-4 rounded-2xl border border-slate-100 bg-white p-4 shadow-sm sm:p-5" aria-label="Filtros de casos">
                            <div className="flex flex-col gap-3 lg:flex-row">
                                <label className="relative min-w-0 flex-1">
                                    <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" aria-hidden="true" />
                                    <input
                                        type="search"
                                        value={busqueda}
                                        maxLength={100}
                                        onChange={event => { setBusqueda(event.target.value); setPagina(1); }}
                                        placeholder="Buscar código, RUN/nombre, empresa o cargo…"
                                        aria-label="Buscar solicitudes de intermediación"
                                        className="w-full rounded-xl border border-slate-200 py-3 pl-10 pr-4 text-sm outline-none transition focus:border-[#4198B4] focus:ring-2 focus:ring-[#4198B4]/20"
                                    />
                                </label>
                                <label className="inline-flex min-h-11 cursor-pointer items-center gap-3 rounded-xl border border-slate-200 px-4 text-sm font-semibold text-slate-700">
                                    <input
                                        type="checkbox"
                                        checked={soloInclusion}
                                        onChange={event => { setSoloInclusion(event.target.checked); setPagina(1); }}
                                        className="h-4 w-4 accent-[#287A96]"
                                    />
                                    Priorizar inclusión Ley 21.015
                                </label>
                            </div>
                            <div className="flex flex-wrap items-center gap-2">
                                <label htmlFor="filtro-estado-omil" className="text-xs font-bold text-slate-500">Estado</label>
                                <select
                                    id="filtro-estado-omil"
                                    value={estado}
                                    onChange={event => { setEstado(event.target.value); setPagina(1); }}
                                    className="rounded-xl border border-slate-200 px-3 py-2 text-sm text-slate-700 outline-none focus:border-[#4198B4] max-lg:max-w-full"
                                >
                                    <option value="">Todos los estados</option>
                                    {Object.entries(ESTADOS_INTERMEDIACION).map(([valor, config]) => (
                                        <option key={valor} value={valor}>{config.label}</option>
                                    ))}
                                </select>
                                {empresas.length > 0 && (
                                    <>
                                        <label htmlFor="filtro-empresa-omil" className="text-xs font-bold text-slate-500">Empresa</label>
                                        <select
                                            id="filtro-empresa-omil"
                                            value={empresaId}
                                            onChange={event => { setEmpresaId(event.target.value); setPagina(1); }}
                                            className="rounded-xl border border-slate-200 px-3 py-2 text-sm text-slate-700 outline-none focus:border-[#4198B4] max-lg:max-w-full"
                                        >
                                            <option value="">Todas las empresas</option>
                                            {empresas.map(e => (
                                                <option key={e.id} value={e.id}>{e.razonSocial} ({e.rutEmpresa})</option>
                                            ))}
                                        </select>
                                    </>
                                )}
                                {(estado || soloInclusion || busqueda || empresaId) && (
                                    <button type="button" onClick={limpiarFiltros} className="ml-auto rounded-lg px-3 py-2 text-xs font-bold text-[#287A96] hover:bg-[#E8F4F7]">
                                        Limpiar filtros
                                    </button>
                                )}
                            </div>
                        </section>

                        {error && (
                            <div role="alert" className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                                <span className="flex items-center gap-2"><AlertCircle className="h-5 w-5 shrink-0" />{error}</span>
                                <button type="button" onClick={() => setActualizacion(valor => valor + 1)} className="font-bold underline">Reintentar</button>
                            </div>
                        )}

                        <section className="overflow-hidden rounded-2xl border border-slate-100 bg-white shadow-sm" aria-label="Solicitudes de intermediación">
                            <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 px-5 py-4">
                                <h2 className="text-sm font-bold text-[#0F243E]">Bandeja de casos</h2>
                                <span className="text-xs text-slate-500">{totalResultados} solicitudes</span>
                            </div>
                            {cargando ? (
                                <div className="space-y-3 p-5" aria-label="Cargando solicitudes">
                                    {[1, 2, 3].map(item => <div key={item} className="h-20 animate-pulse rounded-xl bg-slate-100" />)}
                                </div>
                            ) : solicitudes.length === 0 ? (
                                <div className="px-6 py-16 text-center">
                                    <Users className="mx-auto mb-3 h-11 w-11 text-slate-200" aria-hidden="true" />
                                    <h3 className="font-bold text-slate-700">No hay casos con estos filtros</h3>
                                    <p className="mt-1 text-sm text-slate-500">Prueba con otro estado o limpia los filtros de búsqueda.</p>
                                </div>
                            ) : (
                                <div className="divide-y divide-slate-100">
                                    {solicitudes.map(solicitud => {
                                        const status = solicitud.descartadoPorEmpresa ? DESCARTE_EMPRESA : ESTADOS_INTERMEDIACION[solicitud.estado];
                                        return (
                                            <article key={solicitud.id} className="flex flex-col gap-4 p-4 transition hover:bg-slate-50 sm:p-5 lg:flex-row lg:items-center">
                                                <div className="min-w-0 flex-1">
                                                    <div className="flex flex-wrap items-center gap-2">
                                                        <span className="font-mono text-sm font-black text-[#0F243E]">{solicitud.codigoTalento}</span>
                                                        {solicitud.inclusionLey21015 && (
                                                            <span className="rounded-full border border-purple-200 bg-purple-50 px-2 py-0.5 text-[10px] font-bold text-purple-800">Ley 21.015</span>
                                                        )}
                                                        <span className={`rounded-full px-2.5 py-1 text-[11px] font-bold ${status?.color || 'bg-slate-100 text-slate-700'}`}>
                                                            {status?.label || solicitud.estado}
                                                        </span>
                                                        {solicitud.etapaEmpresa && !esEstadoFinalIntermediacion(solicitud.estado) && (
                                                            <span className="rounded-full bg-sky-50 px-2.5 py-1 text-[11px] font-bold text-sky-800">
                                                                Empresa: {ETAPAS_EMPRESA[solicitud.etapaEmpresa]}
                                                            </span>
                                                        )}
                                                        {solicitud.mensajesNoLeidos > 0 && (
                                                            <span className="rounded-full bg-red-600 px-2.5 py-1 text-[11px] font-bold text-white">
                                                                {solicitud.mensajesNoLeidos} mensaje{solicitud.mensajesNoLeidos > 1 ? 's' : ''} sin leer
                                                            </span>
                                                        )}
                                                    </div>
                                                    <p className="mt-2 truncate text-sm font-bold text-slate-700">{solicitud.razonSocialEmpresa}</p>
                                                    <p className="mt-0.5 text-sm text-slate-600">{solicitud.cargoReferencia || 'Cargo no especificado'}</p>
                                                    <p className="mt-2 text-xs text-slate-500">
                                                        Creada {formatearFechaRelativa(solicitud.fechaCreacion)}
                                                        {' · '}Actualizada {formatearFechaRelativa(solicitud.fechaUltimaActualizacion)}
                                                    </p>
                                                </div>
                                                <button
                                                    type="button"
                                                    onClick={() => setCasoSeleccionado(solicitud.id)}
                                                    className="inline-flex shrink-0 items-center justify-center gap-2 rounded-xl bg-[#0F243E] px-4 py-2.5 text-sm font-bold text-white transition hover:bg-[#183858] focus:outline-none focus:ring-2 focus:ring-[#4198B4] focus:ring-offset-2"
                                                >
                                                    Gestionar caso
                                                    <ChevronRight className="h-4 w-4" aria-hidden="true" />
                                                </button>
                                            </article>
                                        );
                                    })}
                                </div>
                            )}
                        </section>

                        {!cargando && totalPaginas > 1 && (
                            <nav aria-label="Paginación de solicitudes" className="flex items-center justify-between gap-4">
                                <p className="text-xs text-slate-500">Página {pagina} de {totalPaginas}</p>
                                <div className="flex gap-2">
                                    <button type="button" disabled={pagina <= 1} onClick={() => setPagina(actual => actual - 1)} className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-semibold text-slate-700 disabled:opacity-40">
                                        <ChevronLeft className="h-4 w-4" />Anterior
                                    </button>
                                    <button type="button" disabled={pagina >= totalPaginas} onClick={() => setPagina(actual => actual + 1)} className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-semibold text-slate-700 disabled:opacity-40">
                                        Siguiente<ChevronRight className="h-4 w-4" />
                                    </button>
                                </div>
                            </nav>
                        )}
                    </main>
                </div>
            </div>
            {casoSeleccionado !== null && (
                <IntermediacionDetalleDrawer
                    id={casoSeleccionado}
                    // Al cerrar se recarga la bandeja: abrir el caso marcó como leídos los mensajes de la empresa.
                    onClose={() => { setCasoSeleccionado(null); setActualizacion(valor => valor + 1); }}
                    onUpdated={() => setActualizacion(valor => valor + 1)}
                />
            )}
        </div>
    );
};

export default SeguimientoProcesos;
