import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { AlertCircle, ArrowRight, BriefcaseBusiness, ChevronLeft, ChevronRight, Inbox, Loader2 } from 'lucide-react';
import Navbar from '../layout/Navbar';
import Sidebar from '../layout/Sidebar';
import { ESTADOS_INTERMEDIACION } from '../../constants/api';
import { empresaService } from '../../services/api';
import { esEstadoFinalIntermediacion, mapearErrorApi } from '../../utils/intermediacion';
import { formatearFecha, formatearFechaRelativa } from '../../utils/formatters';

// La API entrega el CV ciego solo mientras la OMIL gestiona o derivó el caso.
const ESTADOS_CON_CV = ['EnGestion', 'DerivadoEmpresa'];

const TAMANO_PAGINA = 20;

const IntermediacionesEmpresa = ({ vista = 'seguimiento' }) => {
    const [pagina, setPagina] = useState(1);
    const [solicitudes, setSolicitudes] = useState([]);
    const [cargando, setCargando] = useState(true);
    const [error, setError] = useState('');
    const [intento, setIntento] = useState(0);
    const esHistorial = vista === 'historial';

    useEffect(() => {
        let activo = true;
        const cargar = async () => {
            setCargando(true);
            setError('');
            try {
                // ponytail: trae todo el historial y pagina en el navegador; basta con decenas de
                // solicitudes por empresa. Si crece a cientos, volver a paginar en la API.
                const respuesta = await empresaService.getTodasIntermediaciones();
                if (activo) setSolicitudes(respuesta.data.resultados || []);
            } catch (err) {
                if (activo) setError(mapearErrorApi(err, 'No fue posible cargar tus solicitudes de intermediación.'));
            } finally {
                if (activo) setCargando(false);
            }
        };
        cargar();
        return () => { activo = false; };
    }, [intento]);

    const solicitudesVista = esHistorial
        ? solicitudes
        : solicitudes.filter(solicitud => !esEstadoFinalIntermediacion(solicitud.estado));
    const totalPaginas = Math.max(1, Math.ceil(solicitudesVista.length / TAMANO_PAGINA));
    // Si la lista se achica (recarga, otra vista), no quedar en una página que ya no existe.
    const paginaActual = Math.min(pagina, totalPaginas);
    const solicitudesPagina = solicitudesVista.slice(
        (paginaActual - 1) * TAMANO_PAGINA,
        paginaActual * TAMANO_PAGINA,
    );

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="min-w-0 flex-1 space-y-6">
                        <header className="flex flex-wrap items-end justify-between gap-4">
                            <div>
                                <h1 className="text-2xl font-black text-[#0F243E]">
                                    {esHistorial ? 'Historial de intermediaciones' : 'Seguimiento de intermediaciones'}
                                </h1>
                                <p className="mt-1 text-sm text-slate-500">
                                    Consulta el avance gestionado por la OMIL. Esta vista no incluye datos personales del talento.
                                </p>
                            </div>
                            <Link to="/empresa/vitrina" className="inline-flex items-center gap-2 rounded-xl bg-[#4198B4] px-4 py-2.5 text-sm font-bold text-white hover:bg-[#287A96]">
                                Volver a la vitrina <ArrowRight className="h-4 w-4" />
                            </Link>
                        </header>

                        <section className="overflow-hidden rounded-2xl border border-slate-100 bg-white shadow-sm">
                            <div className="flex items-center justify-between border-b border-slate-100 px-5 py-4">
                                <h2 className="text-sm font-bold text-[#0F243E]">Mis solicitudes</h2>
                                <span className="text-xs text-slate-500">{solicitudesVista.length} en total</span>
                            </div>
                            {cargando ? (
                                <div className="flex items-center justify-center gap-2 p-12 text-sm text-slate-500">
                                    <Loader2 className="h-5 w-5 animate-spin" />Cargando solicitudes…
                                </div>
                            ) : error ? (
                                <div className="flex items-start gap-3 p-6 text-sm text-red-700" role="alert">
                                    <AlertCircle className="h-5 w-5 shrink-0" />
                                    <div>
                                        <p>{error}</p>
                                        <button type="button" onClick={() => setIntento(current => current + 1)} className="mt-2 font-bold underline">
                                            Reintentar
                                        </button>
                                    </div>
                                </div>
                            ) : solicitudes.length === 0 ? (
                                <div className="px-6 py-16 text-center">
                                    <Inbox className="mx-auto mb-3 h-11 w-11 text-slate-200" />
                                    <h3 className="font-bold text-slate-700">Aún no tienes solicitudes</h3>
                                    <p className="mt-1 text-sm text-slate-500">Explora la vitrina y solicita que la OMIL gestione el contacto.</p>
                                    <Link to="/empresa/vitrina" className="mt-4 inline-flex items-center gap-2 font-bold text-[#287A96] hover:underline">
                                        Explorar talentos <ArrowRight className="h-4 w-4" />
                                    </Link>
                                </div>
                            ) : solicitudesVista.length === 0 ? (
                                <div className="px-6 py-16 text-center">
                                    <Inbox className="mx-auto mb-3 h-11 w-11 text-slate-200" />
                                    <h3 className="font-bold text-slate-700">No tienes procesos activos</h3>
                                    <p className="mt-1 text-sm text-slate-500">
                                        Tus procesos finalizados se encuentran en Historial.
                                    </p>
                                    <Link to="/empresa/historial" className="mt-4 inline-flex items-center gap-2 font-bold text-[#287A96] hover:underline">
                                        Ver historial <ArrowRight className="h-4 w-4" />
                                    </Link>
                                </div>
                            ) : (
                                <div className="divide-y divide-slate-100">
                                    {solicitudesPagina.map(solicitud => {
                                        const estado = ESTADOS_INTERMEDIACION[solicitud.estado];
                                        return (
                                            <article key={solicitud.id} className="flex flex-col gap-3 p-5 sm:flex-row sm:items-center">
                                                <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-[#E8F4F7] text-[#287A96]">
                                                    <BriefcaseBusiness className="h-5 w-5" />
                                                </div>
                                                <div className="min-w-0 flex-1">
                                                    <div className="flex flex-wrap items-center gap-2">
                                                        <p className="font-mono text-sm font-black text-[#0F243E]">{solicitud.codigoTalento}</p>
                                                        <span className={`rounded-full px-2.5 py-1 text-[11px] font-bold ${estado?.color || 'bg-slate-100 text-slate-700'}`}>
                                                            {estado?.label || solicitud.estado}
                                                        </span>
                                                    </div>
                                                    <p className="mt-1 text-sm text-slate-600">{solicitud.cargoReferencia || 'Cargo no especificado'}</p>
                                                    <p className="mt-1 text-xs text-slate-500">
                                                        Enviada {formatearFecha(solicitud.fechaCreacion)}
                                                        {' · '}Actualizada {formatearFechaRelativa(solicitud.fechaUltimaActualizacion)}
                                                    </p>
                                                </div>
                                                {ESTADOS_CON_CV.includes(solicitud.estado) && (
                                                    <Link
                                                        to={`/empresa/solicitudes/${solicitud.id}/cv-ciego`}
                                                        className="inline-flex shrink-0 items-center gap-2 rounded-xl border border-[#4198B4] px-3 py-2 text-sm font-bold text-[#287A96] hover:bg-[#E8F4F7]"
                                                    >
                                                        Ver CV ciego <ArrowRight className="h-4 w-4" aria-hidden="true" />
                                                    </Link>
                                                )}
                                            </article>
                                        );
                                    })}
                                </div>
                            )}
                        </section>

                        {!cargando && !error && solicitudesVista.length > 0 && totalPaginas > 1 && (
                            <nav aria-label="Paginación de mis solicitudes" className="flex items-center justify-between gap-4">
                                <p className="text-xs text-slate-500">Página {paginaActual} de {totalPaginas}</p>
                                <div className="flex gap-2">
                                    <button type="button" disabled={paginaActual <= 1} onClick={() => setPagina(paginaActual - 1)} className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-semibold text-slate-700 disabled:opacity-40">
                                        <ChevronLeft className="h-4 w-4" />Anterior
                                    </button>
                                    <button type="button" disabled={paginaActual >= totalPaginas} onClick={() => setPagina(paginaActual + 1)} className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-semibold text-slate-700 disabled:opacity-40">
                                        Siguiente<ChevronRight className="h-4 w-4" />
                                    </button>
                                </div>
                            </nav>
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default IntermediacionesEmpresa;
