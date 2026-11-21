import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { adminService } from '../../services/api';
import { formatearFechaRelativa } from '../../utils/formatters';
import { ArrowLeft, Building2, Loader2, Mail, Users, CheckCircle, XCircle } from 'lucide-react';

const DetalleEmpresa = () => {
    const { id } = useParams();
    const navigate = useNavigate();
    const [detalle, setDetalle] = useState(null);
    const [loading, setLoading] = useState(true);
    const [motivo, setMotivo] = useState('');
    const [mensaje, setMensaje] = useState('');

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

    if (loading) return <div className="min-h-screen bg-[#F8FAFC]"><Navbar /><div className="flex h-96 items-center justify-center"><Loader2 className="w-8 h-8 animate-spin" /></div></div>;
    if (!detalle) return <div className="min-h-screen bg-[#F8FAFC]"><Navbar /><div className="p-8">Empresa no encontrada.</div></div>;

    const empresa = detalle.empresa;
    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 space-y-6">
                        <div className="flex items-center gap-4">
                            <button onClick={() => navigate('/admin/empresas')} className="p-2 rounded-xl border border-slate-200"><ArrowLeft className="w-4 h-4" /></button>
                            <div><h1 className="text-2xl font-black text-[#0F243E]">Detalle de empresa</h1><p className="text-sm text-slate-500">Validación OMIL</p></div>
                        </div>
                        {mensaje && <div className="p-4 rounded-xl bg-blue-50 border border-blue-100 text-sm text-blue-700">{mensaje}</div>}

                        <div className="bg-white rounded-2xl border border-slate-100 p-6 flex items-center gap-5">
                            <div className="w-16 h-16 rounded-2xl bg-[#0F243E] text-white flex items-center justify-center text-2xl font-black">{empresa.razonSocial.charAt(0)}</div>
                            <div><h2 className="text-xl font-black text-[#0F243E]">{empresa.razonSocial}</h2><p className="text-sm text-slate-500">RUT {empresa.rutEmpresa}</p><p className="text-sm text-slate-500">{empresa.estadoValidacion}</p></div>
                        </div>

                        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                            <div className="bg-white rounded-2xl border border-slate-100 p-5 space-y-3">
                                <p className="font-bold text-sm text-[#0F243E] flex items-center gap-2"><Building2 className="w-4 h-4" /> Información empresarial</p>
                                <p className="text-sm text-slate-600">Rubro: {empresa.rubro}</p>
                                <p className="text-sm text-slate-600">Tipo: {empresa.tipoEmpresa || '—'}</p>
                                <p className="flex items-center gap-2 text-sm text-slate-600"><Mail className="w-4 h-4" /> {empresa.emailAdministrador}</p>
                                <p className="text-xs text-slate-400">Registrada {formatearFechaRelativa(empresa.fechaRegistroUtc)}</p>
                            </div>
                            <div className="bg-white rounded-2xl border border-slate-100 p-5">
                                <p className="font-bold text-sm text-[#0F243E] flex items-center gap-2"><Users className="w-4 h-4" /> Usuarios de la empresa</p>
                                <div className="mt-3 space-y-2">
                                    {detalle.usuarios?.map(u => <div key={u.usuarioId} className="p-3 rounded-xl bg-slate-50"><p className="text-sm font-bold text-slate-700">{u.nombreCompleto}</p><p className="text-xs text-slate-500">{u.email} · {u.rol}</p></div>)}
                                </div>
                            </div>
                        </div>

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
