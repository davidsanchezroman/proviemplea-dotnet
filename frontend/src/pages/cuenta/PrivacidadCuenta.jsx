import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import PoliticaAviso from '../../components/privacy/PoliticaAviso';
import { catalogoService, privacidadService } from '../../services/api';
import { useAuth } from '../../context/AuthContext';
import {
    AlertCircle, CheckCircle, Download, FileText, Loader2, LockKeyhole,
    RotateCcw, Shield, UserRound,
} from 'lucide-react';

const errorApi = (error, alternativa) =>
    error.response?.data?.detail || error.response?.data?.title || alternativa;

const formatearFecha = (fecha) => {
    if (!fecha) return '—';
    const valor = new Date(fecha);
    return Number.isNaN(valor.getTime()) ? fecha : valor.toLocaleString('es-CL');
};

const PrivacidadCuenta = () => {
    const { esTalento, logout } = useAuth();
    const [cargando, setCargando] = useState(true);
    const [error, setError] = useState('');
    const [mensaje, setMensaje] = useState('');
    const [politica, setPolitica] = useState(null);
    const [datos, setDatos] = useState(null);
    const [comunas, setComunas] = useState([]);
    const [consentimientos, setConsentimientos] = useState([]);
    const [historial, setHistorial] = useState([]);
    const [form, setForm] = useState({
        run: '',
        nombreCompleto: '',
        email: '',
        telefono: '',
        direccion: '',
        comunaId: '',
        passwordActual: '',
    });
    const [guardandoPerfil, setGuardandoPerfil] = useState(false);
    const [accionConsentimiento, setAccionConsentimiento] = useState('');
    const [descargando, setDescargando] = useState(false);
    const [solicitandoAnonimizacion, setSolicitandoAnonimizacion] = useState(false);
    const [anonimizacionSolicitada, setAnonimizacionSolicitada] = useState(false);

    useEffect(() => {
        let activo = true;

        Promise.all([
            privacidadService.getDeclaraciones(),
            privacidadService.getConsentimientos(),
            privacidadService.getHistorialConsentimientos(),
            privacidadService.getDatosTitular(),
            catalogoService.getComunas(),
        ])
            .then(([politicaRes, consentimientosRes, historialRes, datosRes, comunasRes]) => {
                if (!activo) return;
                const titular = datosRes.data;
                setPolitica(politicaRes.data);
                setConsentimientos(consentimientosRes.data || []);
                setHistorial(historialRes.data || []);
                setDatos(titular);
                setComunas(comunasRes.data || []);
                setForm({
                    run: titular.run || '',
                    nombreCompleto: titular.nombreCompleto || '',
                    email: titular.email || '',
                    telefono: titular.telefono || '',
                    direccion: titular.direccion || '',
                    comunaId: titular.comunaId?.toString() || '',
                    passwordActual: '',
                });
            })
            .catch((err) => {
                if (activo) setError(errorApi(err, 'No fue posible cargar tus datos y preferencias de privacidad.'));
            })
            .finally(() => {
                if (activo) setCargando(false);
            });

        return () => {
            activo = false;
        };
    }, []);

    const consentimientoAceptado = (tipo) =>
        consentimientos.find(item => item.tipo === tipo)?.aceptado ?? false;

    const actualizarConsentimiento = async (tipo) => {
        const esInclusion = tipo === 'InclusionLaboral';
        const actual = consentimientoAceptado(tipo);
        const nuevoValor = !actual;
        const etiqueta = esInclusion ? 'inclusion' : 'datos';
        setError('');
        setMensaje('');

        if (actual && !window.confirm(
            esInclusion
                ? 'Al retirar esta autorización, se eliminará el indicador de inclusión laboral de tu perfil. ¿Deseas continuar?'
                : 'Al retirar esta autorización, tu perfil dejará de estar disponible para la intermediación laboral. ¿Deseas continuar?'
        )) return;

        setAccionConsentimiento(etiqueta);
        try {
            if (esInclusion) {
                await privacidadService.actualizarConsentimientoInclusion(nuevoValor);
            } else {
                await privacidadService.actualizarConsentimientoGeneral(nuevoValor);
            }
            setConsentimientos(prev => [
                { tipo, aceptado: nuevoValor },
                ...prev.filter(item => item.tipo !== tipo),
            ]);
            setMensaje(nuevoValor
                ? 'La autorización quedó registrada con su fecha y versión.'
                : esInclusion
                    ? 'La revocación quedó registrada y el indicador de inclusión dejará de mostrarse en tu perfil.'
                    : esTalento()
                        ? 'La revocación quedó registrada. Tu perfil dejará de aparecer en la vitrina y no podrá participar en nuevas búsquedas.'
                        : 'La revocación quedó registrada; las operaciones que requieran esta autorización pueden quedar bloqueadas.');
            try {
                const respuesta = await privacidadService.getHistorialConsentimientos();
                setHistorial(respuesta.data || []);
            } catch {
                setError('El cambio se guardó, pero no se pudo actualizar el historial. Recarga la página para consultarlo.');
            }
        } catch (err) {
            setError(errorApi(err, 'No fue posible actualizar la autorización.'));
        } finally {
            setAccionConsentimiento('');
        }
    };

    const guardarDatos = async (event) => {
        event.preventDefault();
        setGuardandoPerfil(true);
        setError('');
        setMensaje('');
        try {
            const respuesta = await privacidadService.actualizarDatosTitular({
                run: form.run,
                nombreCompleto: form.nombreCompleto,
                email: form.email,
                telefono: form.telefono || null,
                direccion: form.direccion || null,
                comunaId: Number(form.comunaId),
                passwordActual: form.passwordActual,
            });
            setDatos(respuesta.data);
            setForm(prev => ({ ...prev, passwordActual: '' }));
            setMensaje('Tus datos personales fueron actualizados.');
        } catch (err) {
            setError(errorApi(err, 'No fue posible corregir tus datos.'));
        } finally {
            setGuardandoPerfil(false);
        }
    };

    const descargarDatos = async () => {
        setDescargando(true);
        setError('');
        try {
            const respuesta = await privacidadService.exportarDatosTitular();
            const archivo = new Blob([JSON.stringify(respuesta.data, null, 2)], {
                type: 'application/json;charset=utf-8',
            });
            const url = URL.createObjectURL(archivo);
            const enlace = document.createElement('a');
            enlace.href = url;
            enlace.download = `proviemplea-datos-${new Date().toISOString().slice(0, 10)}.json`;
            document.body.appendChild(enlace);
            enlace.click();
            enlace.remove();
            URL.revokeObjectURL(url);
            setMensaje('La exportación de tus datos se descargó en este dispositivo.');
        } catch (err) {
            setError(errorApi(err, 'No fue posible exportar tus datos.'));
        } finally {
            setDescargando(false);
        }
    };

    const solicitarAnonimizacion = async () => {
        if (!window.confirm(
            'La solicitud se enviará a la OMIL para revisión y bloqueará tu cuenta. ¿Deseas continuar?'
        )) return;

        setSolicitandoAnonimizacion(true);
        setError('');
        setMensaje('');
        try {
            await privacidadService.solicitarAnonimizacion();
            setAnonimizacionSolicitada(true);
            setMensaje('La solicitud fue enviada a la OMIL. Tu cuenta queda bloqueada mientras se revisa el caso.');
        } catch (err) {
            setError(errorApi(err, 'No fue posible enviar la solicitud de anonimización.'));
        } finally {
            setSolicitandoAnonimizacion(false);
        }
    };

    const inputClass = 'w-full rounded-xl border border-slate-200 px-4 py-3 text-sm outline-none focus:border-[#4198B4] focus:ring-2 focus:ring-[#4198B4]/20';
    const consentimientoDatos = consentimientoAceptado('DatosPersonales');
    const consentimientoInclusion = consentimientoAceptado('InclusionLaboral');

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="min-w-0 flex-1 space-y-6">
                        <header>
                            <h1 className="text-2xl font-black text-[#0F243E]">Privacidad y mis datos</h1>
                            <p className="mt-1 text-sm text-slate-500">
                                Consulta, corrige, exporta y administra tus autorizaciones.
                            </p>
                        </header>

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

                        {cargando ? (
                            <div className="flex items-center justify-center rounded-2xl bg-white p-12 text-slate-500">
                                <Loader2 className="mr-3 h-5 w-5 animate-spin" /> Cargando tus datos…
                            </div>
                        ) : (
                            <>
                                {politica && (
                                    <section className="rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
                                        <div className="mb-4 flex items-center gap-2">
                                            <Shield className="h-5 w-5 text-[#287A96]" />
                                            <h2 className="font-bold text-[#0F243E]">Política aplicable</h2>
                                        </div>
                                        <PoliticaAviso politica={politica} texto={politica.textoConsentimientoDatos} />
                                        <div className="mt-4 rounded-xl bg-slate-50 p-4 text-sm text-slate-600">
                                            <p>
                                                Parámetro de inactividad de muestra: {politica.diasInactividadMuestra} días.
                                                {' '}Depuración automática: {politica.retencionAutomaticaHabilitada ? 'habilitada' : 'deshabilitada'}.
                                            </p>
                                            {politica.esProvisional && (
                                                <p className="mt-2 font-semibold text-amber-800">
                                                    Estos valores son referenciales y requieren definición de la OMIL y revisión jurídica.
                                                </p>
                                            )}
                                        </div>
                                    </section>
                                )}

                                <section className="rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
                                    <div className="mb-5 flex items-center gap-2">
                                        <LockKeyhole className="h-5 w-5 text-[#287A96]" />
                                        <h2 className="font-bold text-[#0F243E]">Mis autorizaciones</h2>
                                    </div>
                                    {politica && (
                                        <div className="space-y-5">
                                            <div className="rounded-xl border border-slate-200 p-4">
                                                <div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-center">
                                                    <div>
                                                        <p className="font-semibold text-slate-800">Tratamiento de datos personales</p>
                                                        <p className="mt-1 text-sm text-slate-500">
                                                            {consentimientoDatos
                                                                ? 'Autorización vigente para la intermediación laboral municipal.'
                                                                : 'Sin autorización vigente; tu perfil no participa en búsquedas.'}
                                                        </p>
                                                    </div>
                                                    <button
                                                        type="button"
                                                        disabled={!!accionConsentimiento || anonimizacionSolicitada}
                                                        onClick={() => actualizarConsentimiento('DatosPersonales')}
                                                        className={`rounded-xl px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50 ${consentimientoDatos ? 'bg-slate-600' : 'bg-[#287A96]'}`}
                                                    >
                                                        {accionConsentimiento === 'datos'
                                                            ? 'Guardando…'
                                                            : consentimientoDatos ? 'Revocar autorización' : 'Aceptar autorización'}
                                                    </button>
                                                </div>
                                            </div>

                                            {esTalento() && (
                                                <div className="rounded-xl border border-slate-200 p-4">
                                                    <PoliticaAviso
                                                        politica={politica}
                                                        texto={politica.textoConsentimientoInclusion}
                                                        titulo="Autorización diferenciada para inclusión laboral"
                                                    />
                                                    <div className="mt-4 flex flex-col justify-between gap-3 sm:flex-row sm:items-center">
                                                        <p className="text-sm text-slate-600">
                                                            {consentimientoInclusion
                                                                ? 'La autorización diferenciada está vigente.'
                                                                : 'Esta autorización es opcional, independiente y está desactivada.'}
                                                        </p>
                                                        <button
                                                            type="button"
                                                            disabled={!!accionConsentimiento || anonimizacionSolicitada}
                                                            onClick={() => actualizarConsentimiento('InclusionLaboral')}
                                                            className={`rounded-xl px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50 ${consentimientoInclusion ? 'bg-slate-600' : 'bg-[#287A96]'}`}
                                                        >
                                                            {accionConsentimiento === 'inclusion'
                                                                ? 'Guardando…'
                                                                : consentimientoInclusion ? 'Revocar autorización' : 'Aceptar autorización'}
                                                        </button>
                                                    </div>
                                                    <p className="mt-3 text-xs text-slate-500">
                                                        {consentimientoInclusion
                                                            ? 'Al revocarla, el indicador de inclusión laboral se elimina del perfil.'
                                                            : 'El indicador Ley 21.015 solo puede incorporarse al perfil después de aceptar esta autorización.'}
                                                        {' '}<Link to="/talento/completar-perfil" className="font-semibold text-[#287A96] hover:underline">Ir a mi perfil laboral</Link>
                                                    </p>
                                                </div>
                                            )}
                                        </div>
                                    )}
                                </section>

                                {datos && (
                                    <section className="rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
                                        <div className="mb-2 flex items-center gap-2">
                                            <UserRound className="h-5 w-5 text-[#287A96]" />
                                            <h2 className="font-bold text-[#0F243E]">Consultar y corregir mis datos</h2>
                                        </div>
                                        <p className="mb-5 text-sm text-slate-500">
                                            Verifica y actualiza la información asociada a tu cuenta.
                                        </p>
                                        <form onSubmit={guardarDatos} className="grid grid-cols-1 gap-4 md:grid-cols-2">
                                            <label className="text-sm font-semibold text-slate-700">
                                                RUN
                                                <input className={inputClass} value={form.run} onChange={e => setForm({ ...form, run: e.target.value })} required />
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Nombre completo
                                                <input className={inputClass} value={form.nombreCompleto} onChange={e => setForm({ ...form, nombreCompleto: e.target.value })} required minLength={3} maxLength={150} />
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Correo electrónico
                                                <input className={inputClass} type="email" value={form.email} onChange={e => setForm({ ...form, email: e.target.value })} required maxLength={100} />
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Teléfono
                                                <input className={inputClass} value={form.telefono} onChange={e => setForm({ ...form, telefono: e.target.value })} maxLength={20} />
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Dirección
                                                <input className={inputClass} value={form.direccion} onChange={e => setForm({ ...form, direccion: e.target.value })} maxLength={250} />
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Comuna
                                                <select className={inputClass} value={form.comunaId} onChange={e => setForm({ ...form, comunaId: e.target.value })} required>
                                                    <option value="">Selecciona una comuna</option>
                                                    {comunas.map(comuna => (
                                                        <option key={comuna.id} value={comuna.id}>{comuna.nombre}</option>
                                                    ))}
                                                </select>
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700 md:col-span-2">
                                                Contraseña actual para confirmar cambios
                                                <input className={inputClass} type="password" value={form.passwordActual} onChange={e => setForm({ ...form, passwordActual: e.target.value })} required minLength={8} maxLength={128} autoComplete="current-password" />
                                            </label>
                                            <button
                                                type="submit"
                                                disabled={guardandoPerfil || anonimizacionSolicitada}
                                                className="inline-flex items-center justify-center gap-2 rounded-xl bg-[#4198B4] px-5 py-3 text-sm font-bold text-white disabled:opacity-50 md:col-span-2"
                                            >
                                                {guardandoPerfil ? <><Loader2 className="h-4 w-4 animate-spin" /> Guardando…</> : 'Guardar correcciones'}
                                            </button>
                                        </form>
                                        <p className="mt-3 text-xs text-slate-500">
                                            Registrado el {formatearFecha(datos.fechaRegistroUtc)}. Las correcciones requieren tu contraseña actual.
                                        </p>
                                    </section>
                                )}

                                <section className="rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
                                    <div className="mb-4 flex items-center gap-2">
                                        <FileText className="h-5 w-5 text-[#287A96]" />
                                        <h2 className="font-bold text-[#0F243E]">Exportar mis datos</h2>
                                    </div>
                                    <p className="mb-4 text-sm text-slate-500">
                                        Descarga una copia en formato JSON de tus datos personales, perfil, antecedentes y consentimientos.
                                    </p>
                                    <button
                                        type="button"
                                        onClick={descargarDatos}
                                        disabled={descargando || anonimizacionSolicitada}
                                        className="inline-flex items-center gap-2 rounded-xl border border-[#4198B4] px-4 py-2.5 text-sm font-bold text-[#287A96] disabled:opacity-50"
                                    >
                                        {descargando ? <Loader2 className="h-4 w-4 animate-spin" /> : <Download className="h-4 w-4" />}
                                        Descargar mis datos
                                    </button>
                                </section>

                                <section className="rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
                                    <div className="mb-3 flex items-center gap-2">
                                        <RotateCcw className="h-5 w-5 text-[#287A96]" />
                                        <h2 className="font-bold text-[#0F243E]">Solicitar anonimización</h2>
                                    </div>
                                    <p className="mb-4 text-sm leading-6 text-slate-600">
                                        La OMIL revisará la solicitud. Si hay postulaciones activas, la anonimización puede quedar bloqueada
                                        hasta resolver esos procesos. La cuenta se bloquea al enviar la solicitud.
                                    </p>
                                    {anonimizacionSolicitada ? (
                                        <button type="button" onClick={logout} className="rounded-xl bg-slate-700 px-4 py-2.5 text-sm font-bold text-white">
                                            Cerrar sesión
                                        </button>
                                    ) : (
                                        <button
                                            type="button"
                                            onClick={solicitarAnonimizacion}
                                            disabled={solicitandoAnonimizacion}
                                            className="rounded-xl bg-red-700 px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50"
                                        >
                                            {solicitandoAnonimizacion ? 'Enviando…' : 'Enviar solicitud a la OMIL'}
                                        </button>
                                    )}
                                    <p className="mt-3 text-xs text-slate-500">
                                        El tratamiento y los plazos definitivos requieren aprobación institucional y jurídica.
                                    </p>
                                </section>

                                <section className="rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
                                    <h2 className="mb-4 font-bold text-[#0F243E]">Historial de consentimiento</h2>
                                    {historial.length === 0 ? (
                                        <p className="text-sm text-slate-500">No hay eventos de consentimiento registrados.</p>
                                    ) : (
                                        <ol className="space-y-3">
                                            {historial.map((evento, indice) => (
                                                <li key={`${evento.tipo}-${evento.fechaUtc}-${indice}`} className="rounded-xl bg-slate-50 p-4">
                                                    <div className="flex flex-wrap items-center justify-between gap-2">
                                                        <p className="text-sm font-semibold text-slate-800">
                                                            {evento.tipo === 'InclusionLaboral' ? 'Inclusión laboral' : 'Datos personales'}
                                                            {' — '}{evento.aceptado ? 'Aceptado' : 'Revocado'}
                                                        </p>
                                                        <span className="text-xs text-slate-500">{formatearFecha(evento.fechaUtc)}</span>
                                                    </div>
                                                    <p className="mt-1 text-xs text-slate-500">
                                                        Versión {evento.version} · origen {evento.origen}
                                                    </p>
                                                    <p className="mt-2 whitespace-pre-line text-sm text-slate-600">{evento.textoConsentimiento}</p>
                                                    {evento.urlDocumento && (
                                                        <a href={evento.urlDocumento} target="_blank" rel="noreferrer" className="mt-2 inline-block text-xs font-semibold text-[#287A96] hover:underline">
                                                            Documento aceptado
                                                        </a>
                                                    )}
                                                </li>
                                            ))}
                                        </ol>
                                    )}
                                </section>
                            </>
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default PrivacidadCuenta;
