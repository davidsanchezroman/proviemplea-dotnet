import { useEffect, useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { privacidadService, talentoService } from '../../services/api';
import { ESTADOS_INTERMEDIACION } from '../../constants/api';
import {
    AlertCircle, ArrowRight, Bell, Building2, CalendarClock, CheckCircle2,
    Clock3, Inbox, Loader2,
} from 'lucide-react';
import { formatearFecha, formatearFechaRelativa } from '../../utils/formatters';

const estadosFinales = ['Colocado', 'CerradoSinColocacion'];

const fechaCompleta = (fecha) => {
    if (!fecha) return '—';
    const valor = new Date(fecha);
    return Number.isNaN(valor.getTime())
        ? fecha
        : valor.toLocaleString('es-CL', { dateStyle: 'medium', timeStyle: 'short' });
};

const MisSolicitudes = () => {
    const [searchParams] = useSearchParams();
    const [solicitudes, setSolicitudes] = useState([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState('');
    const [filtro, setFiltro] = useState('activas');
    const [seleccionadoId, setSeleccionadoId] = useState(null);
    const [detalleCarga, setDetalleCarga] = useState({ id: null, detalle: null, error: '' });
    const [contactoAutorizado, setContactoAutorizado] = useState(true);

    // Regla OMIL (17/12): sin autorizar el contacto, un caso en gestión no puede derivarse a la empresa.
    useEffect(() => {
        privacidadService.getConsentimientos()
            .then(r => setContactoAutorizado((r.data || []).some(c => c.tipo === 'ContactoEmpresas' && c.aceptado)))
            // ponytail: si falla la consulta no se muestra el recuadro; el aviso igual queda en Avisos.
            // Mostrarlo también ante el error si la OMIL ve talentos que no se enteran.
            .catch(() => {});
    }, []);

    useEffect(() => {
        let activo = true;
        talentoService.getTodasMisSolicitudes()
            .then(respuesta => {
                if (!activo) return;
                const items = respuesta.data.resultados || [];
                setSolicitudes(items);
                const solicitado = Number(searchParams.get('solicitud'));
                if (solicitado && items.some(item => item.id === solicitado)) {
                    setSeleccionadoId(solicitado);
                } else if (items.length) {
                    setSeleccionadoId(items[0].id);
                }
            })
            .catch(err => {
                if (activo) setError(err.response?.data?.detail || 'No se pudieron cargar tus procesos.');
            })
            .finally(() => {
                if (activo) setLoading(false);
            });
        return () => { activo = false; };
    }, [searchParams]);

    useEffect(() => {
        if (!seleccionadoId) return undefined;
        let activo = true;
        talentoService.getDetalleIntermediacion(seleccionadoId)
            .then(respuesta => {
                if (activo) setDetalleCarga({ id: seleccionadoId, detalle: respuesta.data, error: '' });
            })
            .catch(err => {
                if (activo) {
                    setDetalleCarga({
                        id: seleccionadoId,
                        detalle: null,
                        error: err.response?.data?.detail || 'No se pudo cargar el detalle del proceso.',
                    });
                }
            });
        return () => { activo = false; };
    }, [seleccionadoId]);

    const detalleActual = detalleCarga.id === seleccionadoId ? detalleCarga.detalle : null;
    const errorDetalle = detalleCarga.id === seleccionadoId ? detalleCarga.error : '';
    const cargandoDetalle = Boolean(seleccionadoId) && detalleCarga.id !== seleccionadoId;

    const activas = solicitudes.filter(item => item.procesoActivo);
    const esperaContacto = !contactoAutorizado && activas.some(item => item.estado === 'EnGestion');
    const finalizadas = solicitudes.filter(item => !item.procesoActivo || estadosFinales.includes(item.estado));
    const filtradas = useMemo(() => solicitudes.filter(item => {
        if (filtro === 'activas') return item.procesoActivo && !estadosFinales.includes(item.estado);
        if (filtro === 'finalizadas') return !item.procesoActivo || estadosFinales.includes(item.estado);
        return true;
    }), [filtro, solicitudes]);

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="min-w-0 flex-1 max-lg:pb-20 space-y-6">
                        <header className="flex flex-wrap items-end justify-between gap-4">
                            <div>
                                <h1 className="text-2xl font-black text-[#0F243E]">Mis procesos</h1>
                                <p className="mt-1 text-sm text-slate-500">
                                    Sigue las solicitudes de intermediación y las actualizaciones que la OMIL comparte contigo.
                                </p>
                            </div>
                            <Link to="/talento/mensajes" className="inline-flex items-center gap-2 rounded-xl border border-[#4198B4] px-4 py-2.5 text-sm font-bold text-[#287A96] hover:bg-[#E8F4F7]">
                                <Bell className="h-4 w-4" /> Avisos
                            </Link>
                        </header>

                        {error && (
                            <div role="alert" className="flex items-start gap-2 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                                <AlertCircle className="h-5 w-5 shrink-0" />{error}
                            </div>
                        )}

                        {esperaContacto && (
                            <div role="status" className="flex flex-wrap items-start gap-3 rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900">
                                <AlertCircle className="h-5 w-5 shrink-0" aria-hidden="true" />
                                <p className="min-w-0 flex-1">
                                    <strong>Una empresa está interesada en tu perfil.</strong> Para avanzar en el proceso de selección necesita tus datos de contacto, y mientras no autorices compartirlos el proceso no puede avanzar.
                                </p>
                                <Link to="/cuenta/privacidad" className="inline-flex items-center gap-1 font-bold text-amber-900 underline">
                                    Autorizar en Privacidad y mis datos <ArrowRight className="h-4 w-4" aria-hidden="true" />
                                </Link>
                            </div>
                        )}

                        <div className="grid gap-3 sm:grid-cols-3">
                            {[
                                { key: 'activas', label: 'Procesos activos', value: activas.length, icon: Clock3 },
                                { key: 'finalizadas', label: 'Finalizados', value: finalizadas.length, icon: CheckCircle2 },
                                { key: 'todas', label: 'Todos', value: solicitudes.length, icon: Inbox },
                            ].map(item => {
                                const Icon = item.icon;
                                return (
                                    <button
                                        key={item.key}
                                        type="button"
                                        onClick={() => setFiltro(item.key)}
                                        aria-pressed={filtro === item.key}
                                        className={`rounded-2xl border p-4 text-left transition-colors ${filtro === item.key ? 'border-[#4198B4] bg-[#E8F4F7]' : 'border-slate-100 bg-white hover:border-slate-300'}`}
                                    >
                                        <div className="flex items-center justify-between">
                                            <span className="text-xs font-bold uppercase tracking-wide text-slate-500">{item.label}</span>
                                            <Icon className="h-4 w-4 text-[#287A96]" />
                                        </div>
                                        <p className="mt-2 text-2xl font-black text-[#0F243E]">{item.value}</p>
                                    </button>
                                );
                            })}
                        </div>

                        <div className="grid min-w-0 gap-5 xl:grid-cols-[minmax(18rem,0.9fr)_minmax(0,1.1fr)]">
                            <section className="overflow-hidden rounded-2xl border border-slate-100 bg-white shadow-sm">
                                <div className="border-b border-slate-100 px-5 py-4">
                                    <h2 className="font-bold text-[#0F243E]">Solicitudes de intermediación</h2>
                                    <p className="mt-1 text-xs text-slate-500">
                                        Solo tú puedes consultar estos procesos.
                                    </p>
                                </div>
                                {loading ? (
                                    <div className="flex items-center justify-center gap-2 p-10 text-sm text-slate-500">
                                        <Loader2 className="h-4 w-4 animate-spin" /> Cargando procesos…
                                    </div>
                                ) : filtradas.length === 0 ? (
                                    <div className="p-10 text-center">
                                        <Inbox className="mx-auto mb-3 h-9 w-9 text-slate-300" />
                                        <p className="font-semibold text-slate-700">No hay procesos en esta categoría</p>
                                        <p className="mt-1 text-sm text-slate-500">
                                            Aquí verás las solicitudes que las empresas envíen a la OMIL para gestionar tu perfil.
                                        </p>
                                    </div>
                                ) : (
                                    <ul className="divide-y divide-slate-100">
                                        {filtradas.map(item => {
                                            const estado = ESTADOS_INTERMEDIACION[item.estado];
                                            return (
                                                <li key={item.id}>
                                                    <button
                                                        type="button"
                                                        onClick={() => setSeleccionadoId(item.id)}
                                                        className={`w-full p-4 text-left transition-colors hover:bg-slate-50 ${seleccionadoId === item.id ? 'bg-[#E8F4F7]/60' : ''}`}
                                                    >
                                                        <div className="flex items-start justify-between gap-3">
                                                            <div className="min-w-0">
                                                                <p className="truncate text-sm font-bold text-[#0F243E]">
                                                                    {item.razonSocialEmpresa}
                                                                </p>
                                                                <p className="mt-1 truncate text-sm text-slate-600">
                                                                    {item.cargoReferencia || 'Cargo no especificado'}
                                                                </p>
                                                            </div>
                                                            <span className={`shrink-0 rounded-full px-2.5 py-1 text-[11px] font-bold ${estado?.color || 'bg-slate-100 text-slate-700'}`}>
                                                                {estado?.label || item.estado}
                                                            </span>
                                                        </div>
                                                        <div className="mt-3 flex items-center justify-between gap-2 text-xs text-slate-500">
                                                            <span className="inline-flex items-center gap-1">
                                                                <CalendarClock className="h-3.5 w-3.5" />
                                                                {formatearFecha(item.fechaCreacion)}
                                                            </span>
                                                            <span>Actualizado {formatearFechaRelativa(item.fechaUltimaActualizacion)}</span>
                                                        </div>
                                                    </button>
                                                </li>
                                            );
                                        })}
                                    </ul>
                                )}
                            </section>

                            <section className="min-w-0 rounded-2xl border border-slate-100 bg-white p-5 shadow-sm sm:p-6">
                                {cargandoDetalle ? (
                                    <div className="flex min-h-48 items-center justify-center gap-2 text-sm text-slate-500">
                                        <Loader2 className="h-5 w-5 animate-spin" /> Cargando seguimiento…
                                    </div>
                                ) : errorDetalle ? (
                                    <div role="alert" className="flex items-start gap-2 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                                        <AlertCircle className="h-5 w-5 shrink-0" />{errorDetalle}
                                    </div>
                                ) : detalleActual ? (
                                    <>
                                        <div className="flex flex-wrap items-start justify-between gap-3 border-b border-slate-100 pb-4">
                                            <div>
                                                <p className="text-xs font-bold uppercase tracking-wider text-slate-400">
                                                    Seguimiento · {detalleActual.codigoTalento}
                                                </p>
                                                <h2 className="mt-1 text-lg font-black text-[#0F243E]">{detalleActual.razonSocialEmpresa}</h2>
                                                <p className="mt-1 text-sm text-slate-600">{detalleActual.cargoReferencia || 'Cargo no especificado'}</p>
                                            </div>
                                            <span className={`rounded-full px-3 py-1 text-xs font-bold ${ESTADOS_INTERMEDIACION[detalleActual.estado]?.color || 'bg-slate-100 text-slate-700'}`}>
                                                {ESTADOS_INTERMEDIACION[detalleActual.estado]?.label || detalleActual.estado}
                                            </span>
                                        </div>
                                        <div className="mt-4 rounded-xl bg-slate-50 p-3 text-xs text-slate-500">
                                            Solicitud recibida {fechaCompleta(detalleActual.fechaCreacion)} · Última actualización {fechaCompleta(detalleActual.fechaUltimaActualizacion)}
                                        </div>
                                        <div className="mt-6">
                                            <h3 className="mb-4 text-sm font-black text-[#0F243E]">Actividad compartida por la OMIL</h3>
                                            {detalleActual.timeline?.length ? (
                                                <ol className="space-y-0">
                                                    {detalleActual.timeline.map((evento, indice) => (
                                                        <li key={evento.id} className="relative flex gap-3 pb-5 last:pb-0">
                                                            {indice < detalleActual.timeline.length - 1 && (
                                                                <span className="absolute left-3.5 top-8 h-[calc(100%-1rem)] w-px bg-slate-200" />
                                                            )}
                                                            <span className="relative z-10 flex h-7 w-7 shrink-0 items-center justify-center rounded-full bg-[#E8F4F7] text-[#287A96]">
                                                                <Clock3 className="h-3.5 w-3.5" />
                                                            </span>
                                                            <article className="min-w-0 flex-1 rounded-xl border border-slate-100 bg-white p-3">
                                                                <div className="flex flex-wrap items-center justify-between gap-2">
                                                                    <p className="text-sm font-bold text-[#0F243E]">{evento.titulo}</p>
                                                                    <time className="text-[11px] text-slate-500" dateTime={evento.fechaUtc}>
                                                                        {fechaCompleta(evento.fechaUtc)}
                                                                    </time>
                                                                </div>
                                                                <p className="mt-1 whitespace-pre-line text-sm leading-5 text-slate-600">{evento.mensaje}</p>
                                                            </article>
                                                        </li>
                                                    ))}
                                                </ol>
                                            ) : (
                                                <p className="rounded-xl bg-slate-50 p-4 text-sm text-slate-500">
                                                    Aún no hay actualizaciones compartidas para este proceso.
                                                </p>
                                            )}
                                        </div>
                                    </>
                                ) : (
                                    <div className="flex min-h-48 flex-col items-center justify-center text-center">
                                        <Building2 className="mb-3 h-9 w-9 text-slate-300" />
                                        <p className="font-semibold text-slate-700">Selecciona un proceso</p>
                                        <p className="mt-1 text-sm text-slate-500">Verás su estado y las actualizaciones que la OMIL comparta contigo.</p>
                                    </div>
                                )}
                            </section>
                        </div>
                        <div className="flex items-center gap-2 text-xs text-slate-500">
                            <ArrowRight className="h-3.5 w-3.5" />
                            Las notas internas de gestión de la OMIL no se muestran aquí.
                        </div>
                    </main>
                </div>
            </div>
        </div>
    );
};

export default MisSolicitudes;
