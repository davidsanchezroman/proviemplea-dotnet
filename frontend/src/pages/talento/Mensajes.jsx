import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { AlertCircle, Bell, Building2, CheckCheck, Clock3, Inbox, Loader2, Search } from 'lucide-react';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { useNotificaciones } from '../../context/NotificacionesContext';
import { notificacionesTalentoService } from '../../services/api';
import { formatearFechaRelativa } from '../../utils/formatters';

const fechaCompleta = (fecha) => {
    if (!fecha) return '—';
    const valor = new Date(fecha);
    return Number.isNaN(valor.getTime())
        ? fecha
        : valor.toLocaleString('es-CL', { dateStyle: 'medium', timeStyle: 'short' });
};

const Mensajes = () => {
    const [avisos, setAvisos] = useState([]);
    const [seleccionadoId, setSeleccionadoId] = useState(null);
    const [busqueda, setBusqueda] = useState('');
    const [soloNoLeidos, setSoloNoLeidos] = useState(false);
    const [cargando, setCargando] = useState(true);
    const [error, setError] = useState('');
    const [errorLectura, setErrorLectura] = useState('');
    const { marcarLeida, refrescar } = useNotificaciones();

    useEffect(() => {
        let activo = true;
        notificacionesTalentoService.listarTodas()
            .then(respuesta => {
                if (!activo) return;
                const items = respuesta.data.notificaciones?.resultados || [];
                setAvisos(items);
                setSeleccionadoId(items[0]?.id ?? null);
            })
            .catch(err => {
                if (activo) setError(err.response?.data?.detail || 'No se pudieron cargar tus avisos.');
            })
            .finally(() => {
                if (activo) setCargando(false);
            });
        return () => { activo = false; };
    }, []);

    const avisosFiltrados = useMemo(() => {
        const termino = busqueda.trim().toLocaleLowerCase('es-CL');
        return avisos.filter(aviso => {
            const texto = [aviso.titulo, aviso.mensaje, aviso.razonSocialEmpresa, aviso.cargoReferencia]
                .filter(Boolean).join(' ').toLocaleLowerCase('es-CL');
            return (!soloNoLeidos || !aviso.leida) && (!termino || texto.includes(termino));
        });
    }, [avisos, busqueda, soloNoLeidos]);

    const seleccionado = avisos.find(aviso => aviso.id === seleccionadoId);
    const cantidadNoLeidos = avisos.filter(aviso => !aviso.leida).length;

    const abrirAviso = async (aviso) => {
        setSeleccionadoId(aviso.id);
        setErrorLectura('');
        if (aviso.leida) return;
        try {
            await marcarLeida(aviso.id);
            setAvisos(prev => prev.map(item => item.id === aviso.id ? { ...item, leida: true } : item));
        } catch (err) {
            setErrorLectura(err.response?.data?.detail || 'No se pudo actualizar el estado de lectura.');
        }
    };

    const marcarTodosLeidos = async () => {
        setErrorLectura('');
        const pendientes = avisos.filter(aviso => !aviso.leida);
        try {
            const resultados = await Promise.allSettled(pendientes.map(aviso =>
                notificacionesTalentoService.marcarLeida(aviso.id)
            ));
            const fallo = resultados.find(resultado => resultado.status === 'rejected');
            if (fallo) throw fallo.reason;
            setAvisos(prev => prev.map(aviso => ({ ...aviso, leida: true })));
            await refrescar();
        } catch (err) {
            setErrorLectura(err.response?.data?.detail || 'No se pudieron marcar todos los avisos como leídos.');
            try {
                const respuesta = await notificacionesTalentoService.listarTodas();
                setAvisos(respuesta.data.notificaciones?.resultados || []);
            } catch (errorCarga) {
                const detalle = err.response?.data?.detail || 'No se pudieron marcar todos los avisos como leídos.';
                const errorActualizacion = errorCarga.response?.data?.detail || 'Tampoco se pudo actualizar la bandeja.';
                setErrorLectura(`${detalle} ${errorActualizacion}`);
            }
        }
    };

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="min-w-0 flex-1 max-lg:pb-20 space-y-6">
                        <header className="flex flex-wrap items-end justify-between gap-4">
                            <div>
                                <h1 className="text-2xl font-black text-[#0F243E]">Avisos de intermediación</h1>
                                <p className="mt-1 text-sm text-slate-500">
                                    Actualizaciones de estado y mensajes que la OMIL comparte sobre tus procesos.
                                </p>
                            </div>
                            <div className="flex items-center gap-3">
                                <span className="rounded-full bg-[#E8F4F7] px-3 py-1.5 text-xs font-bold text-[#287A96]">
                                    {cantidadNoLeidos} sin leer
                                </span>
                                {cantidadNoLeidos > 0 && (
                                    <button
                                        type="button"
                                        onClick={marcarTodosLeidos}
                                        className="inline-flex items-center gap-2 text-sm font-bold text-[#287A96] hover:underline"
                                    >
                                        <CheckCheck className="h-4 w-4" /> Marcar todos como leídos
                                    </button>
                                )}
                            </div>
                        </header>

                        {(error || errorLectura) && (
                            <div role="alert" className="flex items-start gap-2 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                                <AlertCircle className="h-5 w-5 shrink-0" />{error || errorLectura}
                            </div>
                        )}

                        <section className="overflow-hidden rounded-2xl border border-slate-100 bg-white shadow-sm">
                            <div className="flex flex-wrap items-center gap-3 border-b border-slate-100 p-4">
                                <div className="relative min-w-48 flex-1">
                                    <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
                                    <input
                                        type="search"
                                        value={busqueda}
                                        onChange={event => setBusqueda(event.target.value)}
                                        placeholder="Buscar avisos"
                                        aria-label="Buscar avisos"
                                        className="w-full rounded-xl border border-slate-200 py-2.5 pl-9 pr-3 text-sm outline-none focus:border-[#4198B4]"
                                    />
                                </div>
                                <button
                                    type="button"
                                    onClick={() => setSoloNoLeidos(value => !value)}
                                    aria-pressed={soloNoLeidos}
                                    className={`rounded-xl px-4 py-2.5 text-sm font-bold transition-colors ${soloNoLeidos ? 'bg-[#0F243E] text-white' : 'bg-slate-100 text-slate-600 hover:bg-slate-200'}`}
                                >
                                    Solo sin leer
                                </button>
                            </div>

                            {cargando ? (
                                <div className="flex items-center justify-center gap-2 p-12 text-sm text-slate-500">
                                    <Loader2 className="h-5 w-5 animate-spin" /> Cargando avisos…
                                </div>
                            ) : avisosFiltrados.length === 0 ? (
                                <div className="p-12 text-center">
                                    <Inbox className="mx-auto mb-3 h-10 w-10 text-slate-300" />
                                    <p className="font-bold text-slate-700">
                                        {avisos.length ? 'No hay avisos que coincidan con el filtro.' : 'Todavía no tienes avisos.'}
                                    </p>
                                    <p className="mt-1 text-sm text-slate-500">
                                        Las novedades de tus procesos aparecerán aquí.
                                    </p>
                                </div>
                            ) : (
                                <div className="grid min-w-0 divide-y divide-slate-100 lg:grid-cols-[minmax(18rem,0.8fr)_minmax(0,1.2fr)] lg:divide-x lg:divide-y-0">
                                    <ul className="max-h-[36rem] overflow-y-auto divide-y divide-slate-100">
                                        {avisosFiltrados.map(aviso => (
                                            <li key={aviso.id}>
                                                <button
                                                    type="button"
                                                    onClick={() => abrirAviso(aviso)}
                                                    aria-current={seleccionadoId === aviso.id ? 'true' : undefined}
                                                    className={`w-full p-4 text-left transition-colors hover:bg-slate-50 ${seleccionadoId === aviso.id ? 'bg-[#E8F4F7]/60' : ''}`}
                                                >
                                                    <div className="flex items-start gap-3">
                                                        <span className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-[#E8F4F7] text-[#287A96]">
                                                            <Bell className="h-4 w-4" />
                                                        </span>
                                                        <span className="min-w-0 flex-1">
                                                            <span className="flex items-start justify-between gap-2">
                                                                <span className={`text-sm leading-5 ${aviso.leida ? 'font-semibold text-slate-700' : 'font-black text-[#0F243E]'}`}>
                                                                    {aviso.titulo}
                                                                </span>
                                                                {!aviso.leida && <span className="mt-1.5 h-2 w-2 shrink-0 rounded-full bg-[#4198B4]" />}
                                                            </span>
                                                            <span className="mt-1 block line-clamp-2 text-xs leading-5 text-slate-500">{aviso.mensaje}</span>
                                                            <span className="mt-2 flex items-center justify-between gap-2 text-[11px] text-slate-400">
                                                                <span>{aviso.razonSocialEmpresa}</span>
                                                                <span>{formatearFechaRelativa(aviso.fechaUtc)}</span>
                                                            </span>
                                                        </span>
                                                    </div>
                                                </button>
                                            </li>
                                        ))}
                                    </ul>

                                    {seleccionado && (
                                        <article className="min-w-0 p-5 sm:p-7">
                                            <div className="flex items-start gap-3">
                                                <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl bg-[#E8F4F7] text-[#287A96]">
                                                    <Building2 className="h-5 w-5" />
                                                </span>
                                                <div className="min-w-0 flex-1">
                                                    <p className="text-xs font-bold uppercase tracking-wider text-slate-400">Actualización de tu proceso</p>
                                                    <h2 className="mt-1 text-lg font-black text-[#0F243E]">{seleccionado.titulo}</h2>
                                                </div>
                                            </div>
                                            <div className="mt-5 rounded-xl bg-slate-50 p-4">
                                                <p className="whitespace-pre-line text-sm leading-6 text-slate-700">{seleccionado.mensaje}</p>
                                            </div>
                                            <div className="mt-4 flex flex-wrap items-center justify-between gap-3 text-xs text-slate-500">
                                                <span>{seleccionado.razonSocialEmpresa}{seleccionado.cargoReferencia ? ` · ${seleccionado.cargoReferencia}` : ''}</span>
                                                <span className="inline-flex items-center gap-1">
                                                    <Clock3 className="h-3.5 w-3.5" />{fechaCompleta(seleccionado.fechaUtc)}
                                                </span>
                                            </div>
                                            <Link
                                                to={`/talento/solicitudes?solicitud=${seleccionado.idSolicitud}`}
                                                className="mt-6 inline-flex items-center rounded-xl bg-[#0F243E] px-4 py-2.5 text-sm font-bold text-white hover:bg-[#18385e]"
                                            >
                                                Ver seguimiento del proceso
                                            </Link>
                                            <p className="mt-5 border-t border-slate-100 pt-4 text-xs leading-5 text-slate-500">
                                                Este centro es solo de avisos; no es un chat. Para conversar o coordinar, espera el contacto directo de la OMIL.
                                            </p>
                                        </article>
                                    )}
                                </div>
                            )}
                        </section>
                    </main>
                </div>
            </div>
        </div>
    );
};

export default Mensajes;
