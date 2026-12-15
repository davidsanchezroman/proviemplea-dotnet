import { useEffect, useState } from 'react';
import { AlertCircle, CheckCircle, Edit, Loader2, UserRound, X } from 'lucide-react';
import { catalogoService, privacidadService } from '../../services/api';
import { aFecha } from '../../utils/formatters';

const errorApi = (error) =>
    error.response?.data?.detail || error.response?.data?.title;

const inputClass = 'w-full rounded-xl border border-slate-200 px-4 py-3 text-sm outline-none focus:border-[#4198B4] focus:ring-2 focus:ring-[#4198B4]/20';

const crearFormulario = (titular) => ({
    run: titular.run || '',
    nombreCompleto: titular.nombreCompleto || '',
    email: titular.email || '',
    telefono: titular.telefono || '',
    direccion: titular.direccion || '',
    comunaId: titular.comunaId?.toString() || '',
});

const DatosPersonalesForm = ({ disabled = false }) => {
    const [cargando, setCargando] = useState(true);
    const [guardando, setGuardando] = useState(false);
    const [editando, setEditando] = useState(false);
    const [error, setError] = useState('');
    const [mensaje, setMensaje] = useState('');
    const [datos, setDatos] = useState(null);
    const [comunas, setComunas] = useState([]);
    const [form, setForm] = useState(null);

    useEffect(() => {
        let activo = true;
        Promise.all([privacidadService.getDatosTitular(), catalogoService.getComunas()])
            .then(([datosRes, comunasRes]) => {
                if (!activo) return;
                setDatos(datosRes.data);
                setComunas(comunasRes.data || []);
            })
            .catch(err => {
                if (activo) setError(errorApi(err) || 'No fue posible cargar tus datos personales.');
            })
            .finally(() => {
                if (activo) setCargando(false);
            });
        return () => { activo = false; };
    }, []);

    const cambiar = (campo, valor) =>
        setForm(prev => ({ ...prev, [campo]: valor }));

    const iniciarEdicion = () => {
        setForm(crearFormulario(datos));
        setError('');
        setMensaje('');
        setEditando(true);
    };

    const cancelarEdicion = () => {
        setEditando(false);
        setError('');
    };

    const guardar = async (event) => {
        event.preventDefault();
        setGuardando(true);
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
            });
            setDatos(respuesta.data);
            setEditando(false);
            setMensaje('Tus datos personales fueron actualizados.');
        } catch (err) {
            setError(errorApi(err) || 'No fue posible corregir tus datos.');
        } finally {
            setGuardando(false);
        }
    };

    const fechaRegistro = datos?.fechaRegistroUtc
        ? aFecha(datos.fechaRegistroUtc).toLocaleString('es-CL')
        : '—';
    const comuna = comunas.find(item => Number(item.id) === Number(datos?.comunaId))?.nombre
        || 'No informada';
    const valorVisible = valor => valor?.toString().trim() || 'No informado';

    return (
        <section className="rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
            <div className="mb-2 flex items-center justify-between gap-3 max-sm:flex-wrap">
                <div className="flex items-center gap-2">
                    <UserRound className="h-5 w-5 text-[#287A96]" />
                    <h2 className="font-bold text-[#0F243E]">Mis datos personales</h2>
                </div>
                {datos && !disabled && (
                    editando ? (
                        <button
                            type="button"
                            onClick={cancelarEdicion}
                            disabled={guardando}
                            className="inline-flex items-center gap-2 rounded-xl border border-slate-200 px-3 py-2 text-sm font-semibold text-slate-600 hover:bg-slate-50 disabled:opacity-50"
                        >
                            <X className="h-4 w-4" /> Cancelar
                        </button>
                    ) : (
                        <button
                            type="button"
                            onClick={iniciarEdicion}
                            className="inline-flex items-center gap-2 rounded-xl border border-[#4198B4] px-3 py-2 text-sm font-semibold text-[#287A96] hover:bg-[#E8F4F7]"
                        >
                            <Edit className="h-4 w-4" /> Editar datos
                        </button>
                    )
                )}
            </div>
            <p className="mb-5 text-sm text-slate-500">
                Estos datos son privados y solo se usan para gestionar tu cuenta.
            </p>
            {error && (
                <div role="alert" className="mb-4 flex items-start gap-3 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                    <AlertCircle className="mt-0.5 h-5 w-5 shrink-0" />
                    <span>{error}</span>
                </div>
            )}
            {mensaje && (
                <div role="status" className="mb-4 flex items-start gap-3 rounded-xl border border-green-200 bg-green-50 p-4 text-sm text-green-700">
                    <CheckCircle className="mt-0.5 h-5 w-5 shrink-0" />
                    <span>{mensaje}</span>
                </div>
            )}
            {cargando ? (
                <div className="flex items-center gap-2 py-4 text-sm text-slate-500">
                    <Loader2 className="h-4 w-4 animate-spin" /> Cargando datos personales…
                </div>
            ) : datos && (
                <>
                    {editando ? (
                        <form onSubmit={guardar} className="grid grid-cols-1 gap-4 md:grid-cols-2">
                            <label className="text-sm font-semibold text-slate-700">
                                RUN
                                <input className={inputClass} value={form.run} onChange={e => cambiar('run', e.target.value)} required disabled={guardando || disabled} />
                            </label>
                            <label className="text-sm font-semibold text-slate-700">
                                Nombre completo
                                <input className={inputClass} value={form.nombreCompleto} onChange={e => cambiar('nombreCompleto', e.target.value)} required minLength={3} maxLength={150} disabled={guardando || disabled} />
                            </label>
                            <label className="text-sm font-semibold text-slate-700">
                                Correo electrónico
                                <input className={inputClass} type="email" value={form.email} onChange={e => cambiar('email', e.target.value)} required maxLength={100} disabled={guardando || disabled} />
                            </label>
                            <label className="text-sm font-semibold text-slate-700">
                                Teléfono
                                <input className={inputClass} value={form.telefono} onChange={e => cambiar('telefono', e.target.value)} maxLength={20} disabled={guardando || disabled} />
                            </label>
                            <label className="text-sm font-semibold text-slate-700">
                                Dirección
                                <input className={inputClass} value={form.direccion} onChange={e => cambiar('direccion', e.target.value)} maxLength={250} disabled={guardando || disabled} />
                            </label>
                            <label className="text-sm font-semibold text-slate-700">
                                Comuna
                                <select className={inputClass} value={form.comunaId} onChange={e => cambiar('comunaId', e.target.value)} required disabled={guardando || disabled}>
                                    <option value="">Selecciona una comuna</option>
                                    {comunas.map(item => (
                                        <option key={item.id} value={item.id}>{item.nombre}</option>
                                    ))}
                                </select>
                            </label>
                            <button
                                type="submit"
                                disabled={guardando || disabled}
                                className="inline-flex items-center justify-center gap-2 rounded-xl bg-[#4198B4] px-5 py-3 text-sm font-bold text-white disabled:opacity-50 md:col-span-2"
                            >
                                {guardando ? <><Loader2 className="h-4 w-4 animate-spin" /> Guardando…</> : 'Guardar correcciones'}
                            </button>
                        </form>
                    ) : (
                        <dl className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                            {[
                                ['RUN', datos.run],
                                ['Nombre completo', datos.nombreCompleto],
                                ['Correo electrónico', datos.email],
                                ['Teléfono', datos.telefono],
                                ['Dirección', datos.direccion],
                                ['Comuna', comuna],
                            ].map(([etiqueta, valor]) => (
                                <div key={etiqueta} className="rounded-xl bg-slate-50 px-4 py-3">
                                    <dt className="text-xs font-semibold uppercase tracking-wide text-slate-500">{etiqueta}</dt>
                                    <dd className="mt-1 break-words text-sm font-medium text-[#0F243E]">{valorVisible(valor)}</dd>
                                </div>
                            ))}
                        </dl>
                    )}
                    <p className="mt-4 text-xs text-slate-500">
                        Cuenta registrada el {fechaRegistro}.
                    </p>
                </>
            )}
        </section>
    );
};

export default DatosPersonalesForm;
