import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { authService, catalogoService } from '../../services/api';
import { AlertCircle, CheckCircle, Loader2 } from 'lucide-react';
import PoliticaAviso from '../../components/privacy/PoliticaAviso';
import usePoliticaPrivacidad from '../../hooks/usePoliticaPrivacidad';

const RegistroTalento = () => {
    const navigate = useNavigate();
    const { politica, cargandoPolitica, errorPolitica } = usePoliticaPrivacidad();
    const [comunas, setComunas] = useState([]);
    const [comprobante, setComprobante] = useState(null);
    const [form, setForm] = useState({
        run: '', nombreCompleto: '', email: '', password: '', confirmarPassword: '',
        telefono: '', direccion: '', comunaId: '', aceptaTratamientoDatos: false,
    });
    const [error, setError] = useState('');
    const [loading, setLoading] = useState(false);
    const [exito, setExito] = useState(false);

    useEffect(() => {
        catalogoService.getComunas().then(res => setComunas(res.data)).catch(() => setComunas([]));
    }, []);

    const cambiar = e => {
        setForm(prev => ({ ...prev, [e.target.name]: e.target.value }));
        setError('');
    };

    const registrar = async e => {
        e.preventDefault();
        if (form.password !== form.confirmarPassword) {
            setError('Las contrasenas no coinciden.');
            return;
        }
        if (!comprobante) {
            setError('Debe adjuntar el comprobante de residencia.');
            return;
        }
        if (!form.aceptaTratamientoDatos) {
            setError('Debes aceptar el tratamiento de datos personales para crear la cuenta.');
            return;
        }
        setLoading(true);
        try {
            await authService.registrarTalento({
                Run: form.run,
                NombreCompleto: form.nombreCompleto,
                Email: form.email,
                Password: form.password,
                Telefono: form.telefono,
                Direccion: form.direccion,
                ComunaId: Number(form.comunaId),
                Comprobante: comprobante,
                AceptaTratamientoDatos: form.aceptaTratamientoDatos,
            });
            setExito(true);
        } catch (err) {
            const data = err.response?.data;
            // Los 400 de validación traen el motivo en `errors`; `title` es genérico y en inglés.
            const detalles = data?.errors ? Object.values(data.errors).flat().join(' ') : '';
            setError(detalles || data?.detail || 'Error al registrar el vecino.');
        } finally {
            setLoading(false);
        }
    };

    if (exito) {
        return (
            <div className="min-h-screen bg-[#F8FAFC] flex items-center justify-center p-6">
                <div className="bg-white rounded-2xl shadow-lg p-8 max-w-md w-full text-center">
                    <CheckCircle className="w-14 h-14 text-green-600 mx-auto mb-4" />
                    <h1 className="text-2xl font-black text-[#0F243E]">Registro enviado</h1>
                    <p className="text-sm text-slate-500 mt-3">La cuenta quedó pendiente de validación por la OMIL.</p>
                    <button onClick={() => navigate('/login')} className="mt-6 w-full py-3 rounded-xl bg-[#4198B4] text-white font-bold">Ir a iniciar sesion</button>
                </div>
            </div>
        );
    }

    return (
        <div className="min-h-screen bg-[#F8FAFC] flex items-center justify-center p-6">
            <div className="bg-white rounded-2xl shadow-lg p-8 max-w-xl w-full">
                <Link to="/" className="text-sm text-slate-500">Volver</Link>
                <h1 className="text-2xl font-black text-[#0F243E] mt-3">Registro de vecino</h1>
                <p className="text-sm text-slate-500 mb-6">La cuenta quedara pendiente hasta la aprobacion OMIL.</p>
                {error && <div className="mb-4 p-3 rounded-xl bg-red-50 text-red-700 text-sm flex gap-2"><AlertCircle className="w-4 h-4" />{error}</div>}
                {errorPolitica && <div role="alert" className="mb-4 p-3 rounded-xl bg-red-50 text-red-700 text-sm flex gap-2"><AlertCircle className="w-4 h-4" />{errorPolitica}</div>}
                <form onSubmit={registrar} className="grid grid-cols-1 md:grid-cols-2 gap-4">
                    <input name="run" value={form.run} onChange={cambiar} required placeholder="RUN 12.345.678-5" className="border border-slate-200 rounded-xl px-4 py-3 text-sm" />
                    <input name="nombreCompleto" value={form.nombreCompleto} onChange={cambiar} required placeholder="Nombre completo" className="border border-slate-200 rounded-xl px-4 py-3 text-sm" />
                    <input name="email" type="email" value={form.email} onChange={cambiar} required placeholder="Correo electronico" className="border border-slate-200 rounded-xl px-4 py-3 text-sm" />
                    <input name="telefono" value={form.telefono} onChange={cambiar} placeholder="Telefono" className="border border-slate-200 rounded-xl px-4 py-3 text-sm" />
                    <input name="direccion" value={form.direccion} onChange={cambiar} placeholder="Direccion" className="border border-slate-200 rounded-xl px-4 py-3 text-sm md:col-span-2" />
                    <select name="comunaId" value={form.comunaId} onChange={cambiar} required className="border border-slate-200 rounded-xl px-4 py-3 text-sm">
                        <option value="">Seleccione comuna</option>
                        {comunas.map(c => <option key={c.id} value={c.id}>{c.nombre}</option>)}
                    </select>
                    <input type="file" accept=".pdf,.png,.jpg,.jpeg" onChange={e => setComprobante(e.target.files?.[0] || null)} required className="text-sm w-full min-w-0" />
                    <input name="password" type="password" value={form.password} onChange={cambiar} required placeholder="Contrasena" className="border border-slate-200 rounded-xl px-4 py-3 text-sm" />
                    <input name="confirmarPassword" type="password" value={form.confirmarPassword} onChange={cambiar} required placeholder="Confirmar contrasena" className="border border-slate-200 rounded-xl px-4 py-3 text-sm" />
                    {politica && (
                        <div className="md:col-span-2 space-y-3">
                            <PoliticaAviso politica={politica} texto={politica.textoConsentimientoDatos} />
                            <label className="flex items-start gap-3 rounded-xl border border-slate-200 p-4 text-sm text-slate-700">
                                <input
                                    type="checkbox"
                                    checked={form.aceptaTratamientoDatos}
                                    onChange={e => setForm(prev => ({ ...prev, aceptaTratamientoDatos: e.target.checked }))}
                                    required
                                    className="mt-1 h-4 w-4 accent-[#287A96]"
                                />
                                <span>Acepto expresamente el tratamiento de mis datos personales para la finalidad indicada.</span>
                            </label>
                        </div>
                    )}
                    <button disabled={loading || cargandoPolitica || !politica || !form.aceptaTratamientoDatos} className="md:col-span-2 py-3 rounded-xl bg-[#4198B4] text-white font-bold flex justify-center disabled:opacity-50">
                        {loading ? <Loader2 className="w-5 h-5 animate-spin" /> : 'Crear cuenta vecino'}
                    </button>
                </form>
            </div>
        </div>
    );
};

export default RegistroTalento;
