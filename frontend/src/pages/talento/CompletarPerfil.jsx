import { useEffect, useState } from 'react';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { talentoService } from '../../services/api';
import { AlertCircle, CheckCircle, Loader2 } from 'lucide-react';

const CompletarPerfil = () => {
    const [loading, setLoading] = useState(false);
    const [error, setError] = useState('');
    const [exito, setExito] = useState(false);
    const [form, setForm] = useState({
        carreraOcupacion: '',
        nivelEducacional: 'Universitaria',
        anosExperiencia: 0,
        pretensionRenta: '',
        competenciasTexto: '',
        idiomasTexto: '',
        discapacidadLey21015: false,
    });

    useEffect(() => {
        talentoService.getPerfil().then(res => {
            const p = res.data;
            setForm({
                carreraOcupacion: p.carreraOcupacion || '',
                nivelEducacional: p.nivelEducacional || 'Universitaria',
                anosExperiencia: p.anosExperiencia || 0,
                pretensionRenta: p.pretensionRenta || '',
                competenciasTexto: (p.competencias || []).join(', '),
                idiomasTexto: (p.idiomas || []).join(', '),
                discapacidadLey21015: p.discapacidadLey21015 || false,
            });
        }).catch(() => {});
    }, []);

    const cambiar = e => {
        const value = e.target.type === 'checkbox' ? e.target.checked : e.target.value;
        setForm(prev => ({ ...prev, [e.target.name]: value }));
    };

    const guardar = async e => {
        e.preventDefault();
        setLoading(true);
        setError('');
        try {
            await talentoService.updatePerfil({
                carreraOcupacion: form.carreraOcupacion,
                nivelEducacional: form.nivelEducacional,
                anosExperiencia: Number(form.anosExperiencia),
                pretensionRenta: form.pretensionRenta ? Number(form.pretensionRenta) : null,
                competencias: form.competenciasTexto.split(',').map(v => v.trim()).filter(Boolean),
                idiomas: form.idiomasTexto.split(',').map(v => v.trim()).filter(Boolean),
                discapacidadLey21015: form.discapacidadLey21015,
            });
            setExito(true);
        } catch (err) {
            const data = err.response?.data;
            // Los 400 de validación traen los mensajes en `errors` (p. ej. el bloqueo de datos personales).
            const detalles = data?.errors ? Object.values(data.errors).flat().join(' ') : '';
            setError(detalles || data?.detail || data?.title || 'No fue posible guardar el perfil.');
        } finally {
            setLoading(false);
        }
    };

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1">
                        <h1 className="text-2xl font-black text-[#0F243E]">Completar perfil laboral</h1>
                        <p className="text-sm text-slate-500 mb-6">Estos datos alimentan el CV ciego de la vitrina.</p>
                        {exito && <div className="mb-4 p-4 rounded-xl bg-green-50 border border-green-200 text-green-700 flex gap-2"><CheckCircle className="w-5 h-5" />Perfil guardado correctamente.</div>}
                        {error && <div className="mb-4 p-4 rounded-xl bg-red-50 border border-red-200 text-red-700 flex gap-2"><AlertCircle className="w-5 h-5" />{error}</div>}
                        <form onSubmit={guardar} className="bg-white rounded-2xl border border-slate-100 p-6 grid grid-cols-1 md:grid-cols-2 gap-4">
                            <input name="carreraOcupacion" value={form.carreraOcupacion} onChange={cambiar} required placeholder="Carrera u ocupación" className="border rounded-xl px-4 py-3 text-sm" />
                            <select name="nivelEducacional" value={form.nivelEducacional} onChange={cambiar} className="border rounded-xl px-4 py-3 text-sm">
                                {['Básica','Media','Técnica','Universitaria','Postgrado'].map(v => <option key={v} value={v}>{v}</option>)}
                            </select>
                            <input name="anosExperiencia" type="number" min="0" max="60" value={form.anosExperiencia} onChange={cambiar} placeholder="Años de experiencia" className="border rounded-xl px-4 py-3 text-sm" />
                            <input name="pretensionRenta" type="number" min="0" value={form.pretensionRenta} onChange={cambiar} placeholder="Pretensión de renta CLP" className="border rounded-xl px-4 py-3 text-sm" />
                            <input name="competenciasTexto" value={form.competenciasTexto} onChange={cambiar} placeholder="Competencias separadas por coma" className="border rounded-xl px-4 py-3 text-sm md:col-span-2" />
                            <input name="idiomasTexto" value={form.idiomasTexto} onChange={cambiar} placeholder="Idiomas separados por coma" className="border rounded-xl px-4 py-3 text-sm md:col-span-2" />
                            <label className="md:col-span-2 flex items-center gap-3 text-sm text-slate-700">
                                <input name="discapacidadLey21015" type="checkbox" checked={form.discapacidadLey21015} onChange={cambiar} />
                                Marca de inclusión laboral Ley 21.015
                            </label>
                            <button disabled={loading} className="md:col-span-2 py-3 rounded-xl bg-[#4D9FC1] text-white font-bold flex items-center justify-center gap-2">
                                {loading ? <Loader2 className="w-5 h-5 animate-spin" /> : 'Guardar perfil'}
                            </button>
                        </form>
                    </main>
                </div>
            </div>
        </div>
    );
};

export default CompletarPerfil;
