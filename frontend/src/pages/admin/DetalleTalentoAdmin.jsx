import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { adminService } from '../../services/api';
import { formatearFechaRelativa } from '../../utils/formatters';
import { ArrowLeft, CheckCircle, Download, History, Loader2, Mail, MapPin, Phone, User, XCircle } from 'lucide-react';

const DetalleTalentoAdmin = () => {
    const { id } = useParams();
    const navigate = useNavigate();
    const [detalle, setDetalle] = useState(null);
    const [loading, setLoading] = useState(true);
    const [validando, setValidando] = useState(false);
    const [motivo, setMotivo] = useState('');
    const [mensaje, setMensaje] = useState('');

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
                    <main className="flex-1 space-y-6">
                        <div className="flex items-center gap-4">
                            <button onClick={() => navigate('/admin/talentos')} className="p-2 rounded-xl border border-slate-200">
                                <ArrowLeft className="w-4 h-4" />
                            </button>
                            <div>
                                <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>Ficha del vecino</h1>
                                <p className="text-slate-500 text-sm">Fiscalización OMIL Providencia</p>
                            </div>
                        </div>

                        {mensaje && <div className="p-4 rounded-xl bg-blue-50 border border-blue-100 text-sm text-blue-700">{mensaje}</div>}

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
                                <p className="flex items-center gap-2 text-sm text-slate-600"><Mail className="w-4 h-4" /> {vecino.email}</p>
                                <p className="flex items-center gap-2 text-sm text-slate-600"><Phone className="w-4 h-4" /> {vecino.telefono || 'No registrado'}</p>
                                <p className="flex items-center gap-2 text-sm text-slate-600"><MapPin className="w-4 h-4" /> {detalle.direccion || vecino.comuna}</p>
                                <p className="text-xs text-slate-400">Registrado {formatearFechaRelativa(vecino.fechaRegistro)}</p>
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
