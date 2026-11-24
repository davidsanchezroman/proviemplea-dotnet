import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { authService, catalogoService } from '../../services/api';
import { AlertCircle, CheckCircle, Loader2 } from 'lucide-react';

const RegistroEmpresa = () => {
    const navigate = useNavigate();
    const [rubros, setRubros] = useState([]);
    const [comunas, setComunas] = useState([]);
    const [form, setForm] = useState({
        run: '', nombreCompleto: '', email: '', password: '', confirmarPassword: '',
        telefono: '', rutEmpresa: '', razonSocial: '', sectorIndustrialId: '', comunaId: '',
        tipoEmpresa: '', beneficios: '',
    });
    const [error, setError] = useState('');
    const [loading, setLoading] = useState(false);
    const [exito, setExito] = useState(false);

    useEffect(() => {
        Promise.all([catalogoService.getRubros(), catalogoService.getComunas()])
            .then(([r, c]) => { setRubros(r.data); setComunas(c.data); })
            .catch(() => {});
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
        setLoading(true);
        try {
            await authService.registrarEmpresa({
                Run: form.run,
                NombreCompleto: form.nombreCompleto,
                Email: form.email,
                Password: form.password,
                Telefono: form.telefono,
                RutEmpresa: form.rutEmpresa,
                RazonSocial: form.razonSocial,
                SectorIndustrialId: Number(form.sectorIndustrialId),
                ComunaId: Number(form.comunaId),
                TipoEmpresa: form.tipoEmpresa,
                Beneficios: form.beneficios,
            });
            setExito(true);
        } catch (err) {
            const data = err.response?.data;
            setError(data?.detail || data?.title || 'Error al registrar la empresa.');
        } finally {
            setLoading(false);
        }
    };

    if (exito) {
        return (
            <div className="min-h-screen bg-[#F8FAFC] flex items-center justify-center p-6">
                <div className="bg-white rounded-2xl shadow-lg p-8 max-w-md w-full text-center">
                    <CheckCircle className="w-14 h-14 text-green-600 mx-auto mb-4" />
                    <h1 className="text-2xl font-black text-[#0F243E]">Empresa registrada</h1>
                    <p className="text-sm text-slate-500 mt-3">Quedo pendiente de aprobacion por la OMIL.</p>
                    <button onClick={() => navigate('/login')} className="mt-6 w-full py-3 rounded-xl bg-[#4D9FC1] text-white font-bold">Ir a iniciar sesion</button>
                </div>
            </div>
        );
    }

    return (
        <div className="min-h-screen bg-[#F8FAFC] flex items-center justify-center p-6">
            <div className="bg-white rounded-2xl shadow-lg p-8 max-w-2xl w-full">
                <Link to="/" className="text-sm text-slate-500">Volver</Link>
                <h1 className="text-2xl font-black text-[#0F243E] mt-3">Registro de empresa</h1>
                <p className="text-sm text-slate-500 mb-6">Crea la cuenta del representante y la empresa quedara pendiente.</p>
                {error && <div className="mb-4 p-3 rounded-xl bg-red-50 text-red-700 text-sm flex gap-2"><AlertCircle className="w-4 h-4" />{error}</div>}
                <form onSubmit={registrar} className="grid grid-cols-1 md:grid-cols-2 gap-4">
                    <input name="run" value={form.run} onChange={cambiar} required placeholder="RUN representante" className="border rounded-xl px-4 py-3 text-sm" />
                    <input name="nombreCompleto" value={form.nombreCompleto} onChange={cambiar} required placeholder="Nombre representante" className="border rounded-xl px-4 py-3 text-sm" />
                    <input name="email" type="email" value={form.email} onChange={cambiar} required placeholder="Correo corporativo" className="border rounded-xl px-4 py-3 text-sm" />
                    <input name="telefono" value={form.telefono} onChange={cambiar} placeholder="Telefono" className="border rounded-xl px-4 py-3 text-sm" />
                    <input name="rutEmpresa" value={form.rutEmpresa} onChange={cambiar} required placeholder="RUT empresa" className="border rounded-xl px-4 py-3 text-sm" />
                    <input name="razonSocial" value={form.razonSocial} onChange={cambiar} required placeholder="Razon social" className="border rounded-xl px-4 py-3 text-sm" />
                    <select name="sectorIndustrialId" value={form.sectorIndustrialId} onChange={cambiar} required className="border rounded-xl px-4 py-3 text-sm">
                        <option value="">Rubro</option>
                        {rubros.map(r => <option key={r.id} value={r.id}>{r.nombre}</option>)}
                    </select>
                    <select name="comunaId" value={form.comunaId} onChange={cambiar} required className="border rounded-xl px-4 py-3 text-sm">
                        <option value="">Comuna</option>
                        {comunas.map(c => <option key={c.id} value={c.id}>{c.nombre}</option>)}
                    </select>
                    <select name="tipoEmpresa" value={form.tipoEmpresa} onChange={cambiar} required className="border rounded-xl px-4 py-3 text-sm">
                        <option value="">Tipo de empresa</option>
                        {['Micro','Pequeña','Mediana','Grande','Sin fines de lucro','Pública'].map(t => <option key={t} value={t}>{t}</option>)}
                    </select>
                    <input name="beneficios" value={form.beneficios} onChange={cambiar} placeholder="Beneficios" className="border rounded-xl px-4 py-3 text-sm" />
                    <input name="password" type="password" value={form.password} onChange={cambiar} required placeholder="Contrasena" className="border rounded-xl px-4 py-3 text-sm" />
                    <input name="confirmarPassword" type="password" value={form.confirmarPassword} onChange={cambiar} required placeholder="Confirmar contrasena" className="border rounded-xl px-4 py-3 text-sm" />
                    <button disabled={loading} className="md:col-span-2 py-3 rounded-xl bg-[#4D9FC1] text-white font-bold flex justify-center">
                        {loading ? <Loader2 className="w-5 h-5 animate-spin" /> : 'Registrar empresa'}
                    </button>
                </form>
            </div>
        </div>
    );
};

export default RegistroEmpresa;
