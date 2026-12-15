import { useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import AutorizacionContacto from '../../components/admin/AutorizacionContacto';
import ClaveTemporal from '../../components/admin/ClaveTemporal';
import { adminService, catalogoService } from '../../services/api';
import { formatearFechaRelativa } from '../../utils/formatters';
import { ArrowLeft, Briefcase, CheckCircle, Download, Edit, History, KeyRound, Loader2, Mail, MapPin, Phone, User, XCircle } from 'lucide-react';

// Primer error de validación de la API o su detalle.
const errorApi = (err) => Object.values(err.response?.data?.errors ?? {}).flat()[0]
    || err.response?.data?.detail || err.response?.data?.title;
const inputClass = 'mt-1 w-full rounded-xl border border-slate-200 px-3 py-2 text-sm';

const DetalleTalentoAdmin = () => {
    const { id } = useParams();
    const navigate = useNavigate();
    const [detalle, setDetalle] = useState(null);
    const [loading, setLoading] = useState(true);
    const [validando, setValidando] = useState(false);
    const [motivo, setMotivo] = useState('');
    const [mensaje, setMensaje] = useState('');
    const [form, setForm] = useState(null);
    const [comunas, setComunas] = useState([]);
    const [guardando, setGuardando] = useState(false);
    const [acceso, setAcceso] = useState(null);

    useEffect(() => {
        adminService.getVecino(id)
            .then(res => setDetalle(res.data))
            .catch(() => setDetalle(null))
            .finally(() => setLoading(false));
    }, [id]);

    const cambiarEstado = async (estado) => {
        if (estado === 'Rechazada' && motivo.trim().length < 10) {
            setMensaje('Debe indicar un motivo de al menos 10 caracteres.');
            return;
        }
        setValidando(true);
        try {
            await adminService.validarUsuario(id, { estado, motivo: estado === 'Rechazada' ? motivo : undefined });
            // Se recarga la ficha para mostrar el estado y el historial tal como quedaron en la BD.
            const res = await adminService.getVecino(id);
            setDetalle(res.data);
            setMensaje(`Cuenta ${estado.toLowerCase()} correctamente.`);
        } catch (err) {
            setMensaje(err.response?.data?.detail || err.response?.data?.title || 'Error al validar.');
        } finally {
            setValidando(false);
        }
    };

    // T-06: corrección a pedido del vecino. Cambiar el RUN o el correo exige un motivo.
    const editar = async () => {
        if (!comunas.length) {
            try {
                setComunas((await catalogoService.getComunas()).data || []);
            } catch {
                setMensaje('No fue posible cargar las comunas. Intenta nuevamente.');
                return;
            }
        }
        const v = detalle.vecino;
        setForm({ run: v.run, email: v.email || '', motivo: '', nombreCompleto: v.nombreCompleto, telefono: v.telefono || '', direccion: detalle.direccion || '', comunaId: detalle.comunaId?.toString() || '' });
        setMensaje('');
    };

    const cambiaIdentidad = form && (form.run !== detalle.vecino.run || form.email !== (detalle.vecino.email || ''));

    const guardar = async (e) => {
        e.preventDefault();
        setGuardando(true);
        try {
            await adminService.rectificarVecino(id, {
                run: form.run,
                email: form.email || null,
                motivo: cambiaIdentidad ? form.motivo : null,
                nombreCompleto: form.nombreCompleto,
                telefono: form.telefono || null,
                direccion: form.direccion || null,
                comunaId: Number(form.comunaId),
            });
            const res = await adminService.getVecino(id);
            setDetalle(res.data);
            setForm(null);
            setMensaje('Datos corregidos. La corrección quedó registrada en la auditoría.');
        } catch (err) {
            setMensaje(errorApi(err) || 'No fue posible corregir los datos.');
        } finally {
            setGuardando(false);
        }
    };

    // T-07: clave temporal para quien no tiene una propia; la API lo impide si ya la tiene.
    const entregarAcceso = async () => {
        setMensaje('');
        try {
            const { data } = await adminService.entregarAcceso(id);
            setAcceso(data);
            setDetalle(prev => ({ ...prev, acceso: 'ClaveTemporal' }));
        } catch (err) {
            setMensaje(errorApi(err) || 'No fue posible entregar el acceso.');
        }
    };

    const abrirComprobante = async (comprobante) => {
        try {
            const res = await adminService.getComprobante(comprobante.id);
            const url = window.URL.createObjectURL(res.data);
            window.open(url, '_blank', 'noopener,noreferrer');
        } catch {
            setMensaje('No fue posible abrir el comprobante.');
        }
    };

    if (loading) {
        return <div className="min-h-screen bg-[#F8FAFC]"><Navbar /><div className="flex items-center justify-center h-96"><Loader2 className="w-8 h-8 animate-spin" /></div></div>;
    }

    if (!detalle) {
        return <div className="min-h-screen bg-[#F8FAFC]"><Navbar /><div className="max-w-7xl mx-auto p-8"><p>Vecino no encontrado.</p></div></div>;
    }

    const vecino = detalle.vecino;
    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 max-lg:min-w-0 max-lg:pb-20 space-y-6">
                        <div className="flex items-center gap-4">
                            <button onClick={() => navigate('/admin/talentos')} className="p-2 rounded-xl border border-slate-200">
                                <ArrowLeft className="w-4 h-4" />
                            </button>
                            <div>
                                <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>Ficha del vecino</h1>
                                <p className="text-slate-500 text-sm">Fiscalización OMIL Providencia</p>
                            </div>
                        </div>

                        {mensaje && <div role="status" className="p-4 rounded-xl bg-blue-50 border border-blue-100 text-sm text-blue-700">{mensaje}</div>}
                        {acceso && <ClaveTemporal key={acceso.claveTemporal} email={acceso.email} clave={acceso.claveTemporal} />}

                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                            <div className="flex items-center gap-4">
                                <div className="w-14 h-14 rounded-2xl bg-[#4198B4] text-white flex items-center justify-center">
                                    <User className="w-7 h-7" />
                                </div>
                                <div>
                                    <h2 className="text-xl font-black text-[#0F243E]">{vecino.nombreCompleto}</h2>
                                    <p className="text-sm text-slate-500">RUN {vecino.run} · {vecino.estadoValidacion}</p>
                                </div>
                            </div>
                        </div>

                        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                            <div className="bg-white rounded-2xl border border-slate-100 p-5 space-y-3">
                                <p className="font-bold text-sm text-[#0F243E]">Datos de contacto</p>
                                <p className="flex items-center gap-2 text-sm text-slate-600"><Mail className="w-4 h-4" /> {vecino.email || 'Sin correo: no puede ingresar a la plataforma'}</p>
                                <p className="flex items-center gap-2 text-sm text-slate-600"><Phone className="w-4 h-4" /> {vecino.telefono || 'No registrado'}</p>
                                <p className="flex items-center gap-2 text-sm text-slate-600"><MapPin className="w-4 h-4" /> {detalle.direccion || vecino.comuna}</p>
                                <p className="text-xs text-slate-400">Registrado {formatearFechaRelativa(vecino.fechaRegistro)}</p>
                                {detalle.creadoPor && (
                                    <p className="text-xs text-slate-500">Creado por la OMIL: {detalle.creadoPor}. Autorización firmada: {detalle.respaldoConsentimiento}</p>
                                )}
                            </div>

                            <div className="bg-white rounded-2xl border border-slate-100 p-5 space-y-3">
                                <p className="font-bold text-sm text-[#0F243E]">Comprobantes de residencia</p>
                                {detalle.comprobantes?.length ? detalle.comprobantes.map(c => (
                                    <button key={c.id} onClick={() => abrirComprobante(c)} className="w-full flex items-center justify-between p-3 rounded-xl bg-slate-50 text-sm">
                                        <span className="text-slate-700">{c.nombreArchivoOriginal}</span>
                                        <Download className="w-4 h-4 text-[#4198B4]" />
                                    </button>
                                )) : <p className="text-sm text-slate-400">Sin comprobantes adjuntos.</p>}
                            </div>
                        </div>

                        <AutorizacionContacto
                            key={`${detalle.contactoEmpresasAutorizado}-${detalle.acceso}`}
                            vecinoId={id}
                            detalle={detalle}
                            onGuardada={(autorizado) => {
                                setDetalle(prev => ({ ...prev, contactoEmpresasAutorizado: autorizado }));
                                setMensaje(autorizado
                                    ? 'Autorización registrada. En los casos ya derivados, comparte el contacto desde Intermediación OMIL.'
                                    : 'Retiro registrado. Las empresas ya no ven el contacto de esta persona.');
                            }}
                        />

                        {vecino.activo && !form && (
                            <div className="flex flex-wrap gap-3">
                                <button type="button" onClick={editar} className="flex items-center gap-2 px-4 py-2 rounded-xl border border-slate-200 text-sm font-bold text-[#287A96]">
                                    <Edit className="w-4 h-4" aria-hidden="true" /> Corregir datos
                                </button>
                                {vecino.email && detalle.acceso !== 'Activo' && (
                                    <button type="button" onClick={entregarAcceso} className="flex items-center gap-2 px-4 py-2 rounded-xl border border-slate-200 text-sm font-bold text-[#287A96]">
                                        <KeyRound className="w-4 h-4" aria-hidden="true" /> {detalle.acceso === 'SinAcceso' ? 'Entregar acceso' : 'Generar otra clave temporal'}
                                    </button>
                                )}
                                {detalle.datosPersonalesAutorizados ? (
                                    <Link to={`/admin/talentos/${id}/perfil`} className="flex items-center gap-2 px-4 py-2 rounded-xl border border-slate-200 text-sm font-bold text-[#287A96]">
                                        <Briefcase className="w-4 h-4" aria-hidden="true" /> {detalle.tienePerfil ? 'Editar perfil laboral' : 'Crear perfil laboral'}
                                    </Link>
                                ) : (
                                    <p className="self-center text-xs text-slate-500">El perfil laboral no se puede editar: el vecino no tiene vigente su autorización de datos personales.</p>
                                )}
                            </div>
                        )}
                        {form && (
                            <form onSubmit={guardar} aria-label="Corregir datos del vecino" className="bg-white rounded-2xl border border-slate-100 p-5 space-y-3">
                                <p className="font-bold text-sm text-[#0F243E]">Corregir datos a pedido del vecino</p>
                                <p className="text-xs text-slate-500">El correo es el que el vecino usa para ingresar. Cambiar el RUN o el correo exige un motivo, que queda en el historial.</p>
                                <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
                                    <label className="text-xs font-semibold text-slate-600">Nombre completo
                                        <input autoFocus required minLength={3} maxLength={150} value={form.nombreCompleto} onChange={e => setForm({ ...form, nombreCompleto: e.target.value })} className={inputClass} />
                                    </label>
                                    <label className="text-xs font-semibold text-slate-600">RUN
                                        <input required maxLength={12} value={form.run} onChange={e => setForm({ ...form, run: e.target.value })} className={inputClass} />
                                    </label>
                                    <label className="text-xs font-semibold text-slate-600">Correo
                                        <input type="email" required={Boolean(vecino.email)} maxLength={100} value={form.email} onChange={e => setForm({ ...form, email: e.target.value })} className={inputClass} />
                                    </label>
                                    <label className="text-xs font-semibold text-slate-600">Teléfono
                                        <input type="tel" maxLength={20} value={form.telefono} onChange={e => setForm({ ...form, telefono: e.target.value })} className={inputClass} />
                                    </label>
                                    <label className="text-xs font-semibold text-slate-600">Dirección
                                        <input maxLength={250} value={form.direccion} onChange={e => setForm({ ...form, direccion: e.target.value })} className={inputClass} />
                                    </label>
                                    <label className="text-xs font-semibold text-slate-600">Comuna
                                        <select required value={form.comunaId} onChange={e => setForm({ ...form, comunaId: e.target.value })} className={inputClass}>
                                            <option value="">Selecciona una comuna</option>
                                            {comunas.map(c => <option key={c.id} value={c.id}>{c.nombre}</option>)}
                                        </select>
                                    </label>
                                </div>
                                {cambiaIdentidad && (
                                    <label className="block text-xs font-semibold text-slate-600">Motivo del cambio de RUN o correo
                                        <textarea required minLength={10} maxLength={400} rows={2} value={form.motivo} onChange={e => setForm({ ...form, motivo: e.target.value })} placeholder="Mínimo 10 caracteres. No escribas aquí el RUN ni el correo." className={inputClass} />
                                    </label>
                                )}
                                {vecino.estadoValidacion === 'Aprobada' && form.comunaId !== (detalle.comunaId?.toString() || '') && (
                                    <p role="alert" className="text-xs text-amber-700">Al cambiar la comuna la cuenta vuelve a Pendiente y sale de la vitrina hasta revalidar la residencia.</p>
                                )}
                                <div className="flex gap-3">
                                    <button type="submit" disabled={guardando} className="px-4 py-2 rounded-xl bg-[#287A96] text-white text-sm font-bold disabled:opacity-60">Guardar corrección</button>
                                    <button type="button" onClick={() => setForm(null)} className="px-4 py-2 rounded-xl border border-slate-200 text-sm font-bold text-slate-600">Cancelar</button>
                                </div>
                            </form>
                        )}

                        <div className="bg-white rounded-2xl border border-slate-100 p-5 space-y-3">
                            <p className="flex items-center gap-2 font-bold text-sm text-[#0F243E]"><History className="w-4 h-4" /> Historial de validación</p>
                            {detalle.historial?.length ? detalle.historial.map((h, i) => (
                                <div key={i} className="p-3 rounded-xl bg-slate-50 text-sm">
                                    <p className="font-semibold text-slate-700">{h.estadoNuevo} · {h.admin} · {formatearFechaRelativa(h.fechaUtc)}</p>
                                    {h.motivo && <p className="text-slate-500 mt-1">Motivo: {h.motivo}</p>}
                                </div>
                            )) : <p className="text-sm text-slate-400">Sin decisiones registradas.</p>}
                        </div>

                        {vecino.estadoValidacion === 'Pendiente' && (
                            <div className="bg-white rounded-2xl border border-slate-100 p-5 space-y-4">
                                <p className="font-bold text-sm text-[#0F243E]">Decisión de validación</p>
                                <textarea value={motivo} onChange={e => setMotivo(e.target.value)} placeholder="Motivo obligatorio al rechazar (mínimo 10 caracteres)" className="w-full border border-slate-200 rounded-xl p-3 text-sm min-h-24" />
                                <div className="flex gap-3">
                                    <button disabled={validando} onClick={() => cambiarEstado('Aprobada')} className="flex items-center gap-2 px-4 py-2 rounded-xl bg-green-600 text-white text-sm font-bold">
                                        <CheckCircle className="w-4 h-4" /> Aprobar
                                    </button>
                                    <button disabled={validando} onClick={() => cambiarEstado('Rechazada')} className="flex items-center gap-2 px-4 py-2 rounded-xl bg-red-600 text-white text-sm font-bold">
                                        <XCircle className="w-4 h-4" /> Rechazar
                                    </button>
                                </div>
                            </div>
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default DetalleTalentoAdmin;
