import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import ClaveTemporal from '../../components/admin/ClaveTemporal';
import NuevoUsuarioEmpresa from '../../components/admin/NuevoUsuarioEmpresa';
import { adminService, catalogoService } from '../../services/api';
import { MODALIDADES_CONTRATACION, TIPOS_EMPRESA } from '../../constants/api';
import { formatearFechaRelativa } from '../../utils/formatters';
import { ArrowLeft, Building2, Edit, KeyRound, Loader2, Mail, UserPlus, Users, CheckCircle, XCircle } from 'lucide-react';

const errorApi = (err) => Object.values(err.response?.data?.errors ?? {}).flat()[0]
    || err.response?.data?.detail || err.response?.data?.title;
const inputClass = 'mt-1 w-full rounded-xl border border-slate-200 px-3 py-2 text-sm';

const DetalleEmpresa = () => {
    const { id } = useParams();
    const navigate = useNavigate();
    const [detalle, setDetalle] = useState(null);
    const [loading, setLoading] = useState(true);
    const [motivo, setMotivo] = useState('');
    const [mensaje, setMensaje] = useState('');
    const [form, setForm] = useState(null);
    const [rubros, setRubros] = useState([]);
    const [guardando, setGuardando] = useState(false);
    const [acceso, setAcceso] = useState(null);
    const [creandoUsuario, setCreandoUsuario] = useState(false);

    useEffect(() => {
        adminService.getEmpresa(id)
            .then(res => setDetalle(res.data))
            .catch(() => setDetalle(null))
            .finally(() => setLoading(false));
    }, [id]);

    const cambiarEstado = async (estado) => {
        if (estado === 'Rechazada' && motivo.trim().length < 10) {
            setMensaje('Debe indicar un motivo de al menos 10 caracteres.');
            return;
        }
        try {
            await adminService.validarEmpresa(id, { estado, motivo: estado === 'Rechazada' ? motivo : undefined });
            setDetalle(prev => prev ? { ...prev, empresa: { ...prev.empresa, estadoValidacion: estado } } : prev);
            setMensaje(`Empresa ${estado.toLowerCase()} correctamente.`);
        } catch (err) {
            setMensaje(err.response?.data?.detail || err.response?.data?.title || 'Error al validar.');
        }
    };

    // T-06: corrección a pedido de la empresa. El RUT, los correos y el estado no se editan aquí.
    const editar = async () => {
        if (!rubros.length) {
            try {
                setRubros((await catalogoService.getRubros()).data || []);
            } catch {
                setMensaje('No fue posible cargar los rubros. Intenta nuevamente.');
                return;
            }
        }
        const e = detalle.empresa;
        setForm({
            razonSocial: e.razonSocial,
            sectorIndustrialId: detalle.sectorIndustrialId.toString(),
            tipoEmpresa: e.tipoEmpresa || '',
            beneficios: detalle.beneficios || '',
            resenaEmpresa: detalle.resenaEmpresa || '',
            modalidadContratacion: detalle.modalidadContratacion || '',
            telefono: detalle.telefono || '',
        });
        setMensaje('');
    };

    const guardar = async (ev) => {
        ev.preventDefault();
        setGuardando(true);
        try {
            await adminService.rectificarEmpresa(id, {
                ...form,
                sectorIndustrialId: Number(form.sectorIndustrialId),
                beneficios: form.beneficios || null,
                modalidadContratacion: form.modalidadContratacion || null,
                telefono: form.telefono.trim(),   // vacío lo borra
            });
            const res = await adminService.getEmpresa(id);
            setDetalle(res.data);
            setForm(null);
            setMensaje('Datos corregidos. La corrección quedó registrada en la auditoría.');
        } catch (err) {
            setMensaje(errorApi(err) || 'No fue posible corregir los datos.');
        } finally {
            setGuardando(false);
        }
    };

    // T-07: otra clave temporal para quien la perdió antes de usarla; la API lo impide si ya creó la suya.
    const entregarAcceso = async (usuarioId) => {
        setMensaje('');
        try {
            setAcceso((await adminService.entregarAccesoEmpresa(id, usuarioId)).data);
        } catch (err) {
            setMensaje(errorApi(err) || 'No fue posible generar la clave.');
        }
    };

    // La clave se muestra antes de recargar la ficha: si la recarga falla, no se pierde.
    const usuarioCreado = async (datos, nombre) => {
        setAcceso(datos);
        setCreandoUsuario(false);
        setMensaje(`Se creó la cuenta de ${nombre}.`);
        window.scrollTo(0, 0);
        try {
            setDetalle((await adminService.getEmpresa(id)).data);
        } catch {
            setMensaje(`Se creó la cuenta de ${nombre}. Entrega la clave y recarga la página para verla en la lista.`);
        }
    };

    if (loading) return <div className="min-h-screen bg-[#F8FAFC]"><Navbar /><div className="flex h-96 items-center justify-center"><Loader2 className="w-8 h-8 animate-spin" /></div></div>;
    if (!detalle) return <div className="min-h-screen bg-[#F8FAFC]"><Navbar /><div className="p-8">Empresa no encontrada.</div></div>;

    const empresa = detalle.empresa;
    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 max-lg:min-w-0 max-lg:pb-20 space-y-6">
                        <div className="flex items-center gap-4">
                            <button onClick={() => navigate('/admin/empresas')} className="p-2 rounded-xl border border-slate-200"><ArrowLeft className="w-4 h-4" /></button>
                            <div><h1 className="text-2xl font-black text-[#0F243E]">Detalle de empresa</h1><p className="text-sm text-slate-500">Validación OMIL</p></div>
                        </div>
                        {mensaje && <div role="status" className="p-4 rounded-xl bg-blue-50 border border-blue-100 text-sm text-blue-700">{mensaje}</div>}
                        {acceso && <ClaveTemporal key={acceso.claveTemporal} email={acceso.email} clave={acceso.claveTemporal} />}

                        <div className="bg-white rounded-2xl border border-slate-100 p-6 flex items-center gap-5">
                            <div className="w-16 h-16 rounded-2xl bg-[#0F243E] text-white flex items-center justify-center text-2xl font-black">{empresa.razonSocial.charAt(0)}</div>
                            <div><h2 className="text-xl font-black text-[#0F243E]">{empresa.razonSocial}</h2><p className="text-sm text-slate-500">RUT {empresa.rutEmpresa}</p><p className="text-sm text-slate-500">{empresa.estadoValidacion}</p></div>
                        </div>

                        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                            <div className="bg-white rounded-2xl border border-slate-100 p-5 space-y-3">
                                <p className="font-bold text-sm text-[#0F243E] flex items-center gap-2"><Building2 className="w-4 h-4" /> Información empresarial</p>
                                <p className="text-sm text-slate-600">Rubro: {empresa.rubro}</p>
                                <p className="text-sm text-slate-600">Tipo: {empresa.tipoEmpresa || '—'}</p>
                                <p className="text-sm text-slate-600">Modalidad: {detalle.modalidadContratacion || '—'}</p>
                                <p className="text-sm text-slate-600">Teléfono: {detalle.telefono || 'No informado'}</p>
                                <p className="flex items-center gap-2 text-sm text-slate-600"><Mail className="w-4 h-4" /> {empresa.emailAdministrador}</p>
                                <p className="text-xs text-slate-400">Registrada {formatearFechaRelativa(empresa.fechaRegistroUtc)}</p>
                                {detalle.creadoPor && <p className="text-xs text-slate-500">Creada por la OMIL: {detalle.creadoPor}</p>}
                            </div>
                            <div className="bg-white rounded-2xl border border-slate-100 p-5">
                                <p className="font-bold text-sm text-[#0F243E] flex items-center gap-2"><Users className="w-4 h-4" /> Usuarios de la empresa</p>
                                <div className="mt-3 space-y-2">
                                    {detalle.usuarios?.map(u => (
                                        <div key={u.usuarioId} className="p-3 rounded-xl bg-slate-50">
                                            <p className="text-sm font-bold text-slate-700">{u.nombreCompleto}</p>
                                            <p className="break-all text-xs text-slate-500">{u.email} · {u.rol}{u.activo ? '' : ' · Inactivo'}</p>
                                            {u.creadoPor && <p className="mt-1 text-xs text-slate-500">Creado por la OMIL: {u.creadoPor}. Autorización firmada: {u.respaldoConsentimiento}</p>}
                                            {u.activo && u.acceso === 'ClaveTemporal' && (
                                                <button type="button" onClick={() => entregarAcceso(u.usuarioId)} className="mt-2 flex items-center gap-1 text-xs font-bold text-[#287A96]">
                                                    <KeyRound className="h-3 w-3" aria-hidden="true" /> Generar otra clave temporal
                                                </button>
                                            )}
                                        </div>
                                    ))}
                                </div>
                                {empresa.estadoValidacion === 'Aprobada' && !creandoUsuario && (
                                    <button type="button" onClick={() => setCreandoUsuario(true)} className="mt-3 flex items-center gap-2 rounded-xl bg-[#287A96] px-4 py-2 text-sm font-bold text-white">
                                        <UserPlus className="h-4 w-4" aria-hidden="true" /> Crear nuevo usuario
                                    </button>
                                )}
                            </div>
                        </div>

                        {creandoUsuario && (
                            <NuevoUsuarioEmpresa empresaId={id} dominio={empresa.dominioCorreo} onCreado={usuarioCreado} onCancelar={() => setCreandoUsuario(false)} />
                        )}

                        {!form && (
                            <button type="button" onClick={editar} className="flex items-center gap-2 px-4 py-2 rounded-xl border border-slate-200 text-sm font-bold text-[#287A96]">
                                <Edit className="w-4 h-4" aria-hidden="true" /> Corregir datos
                            </button>
                        )}
                        {form && (
                            <form onSubmit={guardar} aria-label="Corregir datos de la empresa" className="bg-white rounded-2xl border border-slate-100 p-5 space-y-3">
                                <p className="font-bold text-sm text-[#0F243E]">Corregir datos a pedido de la empresa</p>
                                <p className="text-xs text-slate-500">El RUT y los correos no se modifican desde la OMIL.</p>
                                <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
                                    <label className="text-xs font-semibold text-slate-600">Razón social
                                        <input autoFocus required minLength={2} maxLength={150} value={form.razonSocial} onChange={e => setForm({ ...form, razonSocial: e.target.value })} className={inputClass} />
                                    </label>
                                    <label className="text-xs font-semibold text-slate-600">Rubro
                                        <select required value={form.sectorIndustrialId} onChange={e => setForm({ ...form, sectorIndustrialId: e.target.value })} className={inputClass}>
                                            {rubros.map(r => <option key={r.id} value={r.id}>{r.nombre}</option>)}
                                        </select>
                                    </label>
                                    <label className="text-xs font-semibold text-slate-600">Tipo de empresa
                                        <select required value={form.tipoEmpresa} onChange={e => setForm({ ...form, tipoEmpresa: e.target.value })} className={inputClass}>
                                            <option value="">Selecciona un tipo</option>
                                            {TIPOS_EMPRESA.map(t => <option key={t} value={t}>{t}</option>)}
                                        </select>
                                    </label>
                                    <label className="text-xs font-semibold text-slate-600">Beneficios
                                        <textarea maxLength={500} value={form.beneficios} onChange={e => setForm({ ...form, beneficios: e.target.value })} className={inputClass} />
                                    </label>
                                    <label className="text-xs font-semibold text-slate-600">Modalidad de contratación
                                        <select value={form.modalidadContratacion} onChange={e => setForm({ ...form, modalidadContratacion: e.target.value })} className={inputClass}>
                                            <option value="">Sin informar</option>
                                            {MODALIDADES_CONTRATACION.map(m => <option key={m} value={m}>{m}</option>)}
                                        </select>
                                    </label>
                                    <label className="text-xs font-semibold text-slate-600">Teléfono de contacto
                                        <input type="tel" maxLength={20} placeholder="+56 9 8765 4321" value={form.telefono} onChange={e => setForm({ ...form, telefono: e.target.value })} className={inputClass} />
                                    </label>
                                    <label className="text-xs font-semibold text-slate-600 md:col-span-2">Reseña
                                        <textarea maxLength={1000} rows={4} value={form.resenaEmpresa} onChange={e => setForm({ ...form, resenaEmpresa: e.target.value })} className={inputClass} />
                                    </label>
                                </div>
                                <div className="flex gap-3">
                                    <button type="submit" disabled={guardando} className="px-4 py-2 rounded-xl bg-[#287A96] text-white text-sm font-bold disabled:opacity-60">Guardar corrección</button>
                                    <button type="button" onClick={() => setForm(null)} className="px-4 py-2 rounded-xl border border-slate-200 text-sm font-bold text-slate-600">Cancelar</button>
                                </div>
                            </form>
                        )}

                        {detalle.resenaEmpresa && <div className="bg-white rounded-2xl border border-slate-100 p-5"><p className="font-bold text-sm text-[#0F243E] mb-2">Reseña</p><p className="whitespace-pre-line text-sm text-slate-600">{detalle.resenaEmpresa}</p></div>}
                        {detalle.beneficios && <div className="bg-white rounded-2xl border border-slate-100 p-5"><p className="font-bold text-sm text-[#0F243E] mb-2">Beneficios</p><p className="text-sm text-slate-600">{detalle.beneficios}</p></div>}

                        {empresa.estadoValidacion === 'Pendiente' && (
                            <div className="bg-white rounded-2xl border border-slate-100 p-5 space-y-4">
                                <textarea value={motivo} onChange={e => setMotivo(e.target.value)} placeholder="Motivo obligatorio al rechazar (mínimo 10 caracteres)" className="w-full border border-slate-200 rounded-xl p-3 text-sm min-h-24" />
                                <div className="flex gap-3">
                                    <button onClick={() => cambiarEstado('Aprobada')} className="flex items-center gap-2 px-4 py-2 rounded-xl bg-green-600 text-white text-sm font-bold"><CheckCircle className="w-4 h-4" /> Aprobar</button>
                                    <button onClick={() => cambiarEstado('Rechazada')} className="flex items-center gap-2 px-4 py-2 rounded-xl bg-red-600 text-white text-sm font-bold"><XCircle className="w-4 h-4" /> Rechazar</button>
                                </div>
                            </div>
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default DetalleEmpresa;
