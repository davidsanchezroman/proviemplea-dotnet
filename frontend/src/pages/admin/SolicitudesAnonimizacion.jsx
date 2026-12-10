import { useEffect, useState } from 'react';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { adminService } from '../../services/api';
import { AlertCircle, CheckCircle, Clock3, Loader2, ShieldCheck, UserRound, X } from 'lucide-react';

const errorApi = (error) =>
    error.response?.data?.detail || error.response?.data?.title || 'No fue posible completar la operación.';

const fechaLocal = (fecha) => {
    const valor = new Date(fecha);
    return Number.isNaN(valor.getTime()) ? fecha : valor.toLocaleString('es-CL');
};

const SolicitudesAnonimizacion = () => {
    const [solicitudes, setSolicitudes] = useState([]);
    const [cargando, setCargando] = useState(true);
    const [error, setError] = useState('');
    const [mensaje, setMensaje] = useState('');
    const [seleccion, setSeleccion] = useState(null);
    const [motivo, setMotivo] = useState('');
    const [errorMotivo, setErrorMotivo] = useState('');
    const [procesando, setProcesando] = useState(false);
    const [recarga, setRecarga] = useState(0);

    useEffect(() => {
        let activo = true;
        adminService.getSolicitudesAnonimizacion()
            .then(respuesta => {
                if (activo) setSolicitudes(respuesta.data || []);
            })
            .catch(err => {
                if (activo) setError(errorApi(err));
            })
            .finally(() => {
                if (activo) setCargando(false);
            });

        return () => {
            activo = false;
        };
    }, [recarga]);

    const cargar = () => {
        setError('');
        setCargando(true);
        setRecarga(prev => prev + 1);
    };

    const abrirResolucion = (solicitud, completar) => {
        setSeleccion({ ...solicitud, completar });
        setMotivo('');
        setErrorMotivo('');
        setError('');
        setMensaje('');
    };

    const resolver = async (event) => {
        event.preventDefault();
        if (motivo.trim().length < 10) {
            setErrorMotivo('Ingresa un motivo de al menos 10 caracteres.');
            return;
        }

        setProcesando(true);
        setError('');
        try {
            await adminService.resolverAnonimizacion(seleccion.id, {
                completar: seleccion.completar,
                motivo: motivo.trim(),
            });
            setSolicitudes(prev => prev.filter(item => item.id !== seleccion.id));
            setMensaje(seleccion.completar
                ? 'La solicitud se resolvió y los datos fueron anonimizados.'
                : 'La solicitud fue rechazada y el motivo quedó registrado.');
            setSeleccion(null);
        } catch (err) {
            setError(errorApi(err));
        } finally {
            setProcesando(false);
        }
    };

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="min-w-0 flex-1 max-lg:pb-20 space-y-6">
                        <header>
                            <h1 className="text-2xl font-black text-[#0F243E]">Solicitudes de anonimización</h1>
                            <p className="mt-1 text-sm text-slate-500">
                                Revisa y resuelve las solicitudes enviadas por titulares de datos.
                            </p>
                        </header>

                        <div className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm leading-6 text-amber-900">
                            La anonimización puede rechazarse o quedar bloqueada si existen postulaciones activas.
                            Registra el motivo de cada decisión. Esta bandeja muestra identificadores internos,
                            no datos identificatorios del titular.
                        </div>

                        {error && (
                            <div role="alert" className="flex items-start gap-3 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                                <AlertCircle className="mt-0.5 h-5 w-5 shrink-0" />
                                <span>{error}</span>
                            </div>
                        )}
                        {mensaje && (
                            <div role="status" className="flex items-start gap-3 rounded-xl border border-green-200 bg-green-50 p-4 text-sm text-green-700">
                                <CheckCircle className="mt-0.5 h-5 w-5 shrink-0" />
                                <span>{mensaje}</span>
                            </div>
                        )}

                        <section className="rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
                            <div className="mb-5 flex items-center justify-between gap-3">
                                <h2 className="flex items-center gap-2 font-bold text-[#0F243E]">
                                    <Clock3 className="h-5 w-5 text-[#287A96]" />
                                    Pendientes de revisión
                                </h2>
                                <button
                                    type="button"
                                    onClick={cargar}
                                    disabled={cargando}
                                    className="rounded-lg border border-slate-200 px-3 py-2 text-xs font-semibold text-slate-600 disabled:opacity-50"
                                >
                                    Actualizar
                                </button>
                            </div>

                            {cargando ? (
                                <div className="flex items-center justify-center py-12 text-sm text-slate-500">
                                    <Loader2 className="mr-3 h-5 w-5 animate-spin" /> Cargando solicitudes…
                                </div>
                            ) : solicitudes.length === 0 ? (
                                <div className="py-12 text-center">
                                    <ShieldCheck className="mx-auto mb-3 h-10 w-10 text-green-300" />
                                    <p className="text-sm text-slate-500">No hay solicitudes pendientes.</p>
                                </div>
                            ) : (
                                <ul className="space-y-3">
                                    {solicitudes.map(solicitud => (
                                        <li key={solicitud.id} className="rounded-xl border border-slate-200 p-4">
                                            <div className="flex flex-col justify-between gap-4 sm:flex-row sm:items-center">
                                                <div className="flex items-start gap-3">
                                                    <div className="rounded-lg bg-slate-100 p-2 text-slate-600">
                                                        <UserRound className="h-5 w-5" />
                                                    </div>
                                                    <div>
                                                        <p className="font-semibold text-slate-800">
                                                            Solicitud #{solicitud.id} · Usuario interno #{solicitud.usuarioId}
                                                        </p>
                                                        <p className="mt-1 text-sm text-slate-500">
                                                            Tipo: {solicitud.tipoUsuario} · Estado: {solicitud.estado}
                                                        </p>
                                                        <p className="mt-1 text-xs text-slate-400">
                                                            Recibida: {fechaLocal(solicitud.fechaSolicitudUtc)}
                                                        </p>
                                                    </div>
                                                </div>
                                                <div className="flex flex-wrap gap-2">
                                                    <button
                                                        type="button"
                                                        onClick={() => abrirResolucion(solicitud, true)}
                                                        className="rounded-xl bg-[#287A96] px-4 py-2.5 text-sm font-bold text-white"
                                                    >
                                                        Aprobar y anonimizar
                                                    </button>
                                                    <button
                                                        type="button"
                                                        onClick={() => abrirResolucion(solicitud, false)}
                                                        className="rounded-xl border border-red-200 px-4 py-2.5 text-sm font-bold text-red-700"
                                                    >
                                                        Rechazar
                                                    </button>
                                                </div>
                                            </div>
                                        </li>
                                    ))}
                                </ul>
                            )}
                        </section>
                    </main>
                </div>
            </div>

            {seleccion && (
                <div className="fixed inset-0 z-[60] flex items-center justify-center bg-slate-950/50 p-4">
                    <section
                        role="dialog"
                        aria-modal="true"
                        aria-labelledby="dialogo-anonimizacion-titulo"
                        className="w-full max-w-lg rounded-2xl bg-white p-6 shadow-2xl max-lg:max-h-[90vh] max-lg:overflow-y-auto max-lg:overscroll-contain"
                    >
                        <div className="mb-4 flex items-start justify-between gap-4">
                            <div>
                                <h2 id="dialogo-anonimizacion-titulo" className="text-lg font-black text-[#0F243E]">
                                    {seleccion.completar ? 'Confirmar anonimización' : 'Rechazar solicitud'}
                                </h2>
                                <p className="mt-1 text-sm text-slate-500">
                                    Solicitud #{seleccion.id} · Se requiere un motivo de al menos 10 caracteres.
                                </p>
                            </div>
                            <button type="button" onClick={() => setSeleccion(null)} aria-label="Cerrar" className="rounded-lg p-2 text-slate-500 hover:bg-slate-100">
                                <X className="h-5 w-5" />
                            </button>
                        </div>

                        {seleccion.completar && (
                            <p className="mb-4 rounded-xl bg-amber-50 p-3 text-sm text-amber-900">
                                La acción es irreversible y puede ser rechazada por la API si hay postulaciones activas.
                            </p>
                        )}

                        <form onSubmit={resolver} className="space-y-4">
                            <label className="block text-sm font-semibold text-slate-700">
                                Motivo de la decisión
                                <textarea
                                    value={motivo}
                                    onChange={event => {
                                        setMotivo(event.target.value);
                                        setErrorMotivo('');
                                    }}
                                    required
                                    minLength={10}
                                    maxLength={500}
                                    rows={4}
                                    className="mt-1 w-full resize-y rounded-xl border border-slate-200 px-4 py-3 text-sm outline-none focus:border-[#4198B4] focus:ring-2 focus:ring-[#4198B4]/20"
                                />
                            </label>
                            {errorMotivo && <p role="alert" className="text-sm text-red-700">{errorMotivo}</p>}
                            <div className="flex justify-end gap-2">
                                <button type="button" onClick={() => setSeleccion(null)} className="rounded-xl border border-slate-200 px-4 py-2.5 text-sm font-semibold text-slate-600">
                                    Cancelar
                                </button>
                                <button type="submit" disabled={procesando} className="inline-flex items-center gap-2 rounded-xl bg-[#0F243E] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">
                                    {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
                                    {seleccion.completar ? 'Confirmar anonimización' : 'Registrar rechazo'}
                                </button>
                            </div>
                        </form>
                    </section>
                </div>
            )}
        </div>
    );
};

export default SolicitudesAnonimizacion;
