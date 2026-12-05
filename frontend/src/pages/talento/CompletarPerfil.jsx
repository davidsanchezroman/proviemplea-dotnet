import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { privacidadService, talentoService } from '../../services/api';
import { AlertCircle, CheckCircle, Loader2 } from 'lucide-react';

const CompletarPerfil = () => {
    const [loading, setLoading] = useState(false);
    const [error, setError] = useState('');
    const [errorConsentimiento, setErrorConsentimiento] = useState('');
    const [consentimientoInclusion, setConsentimientoInclusion] = useState(false);
    const [cargandoConsentimiento, setCargandoConsentimiento] = useState(true);
    const [perfilExiste, setPerfilExiste] = useState(false);
    const [exito, setExito] = useState(false);
    const [form, setForm] = useState({
        carreraOcupacion: '',
        resumenLaboral: '',
        portafolioUrl: '',
        nivelEducacional: 'Universitaria',
        anosExperiencia: 0,
        pretensionRenta: '',
        competenciasTexto: '',
        idiomas: [],
        discapacidadLey21015: false,
    });

    useEffect(() => {
        let activo = true;
        const consentimiento = privacidadService.getConsentimientos()
            .then(res => {
                const aceptado = res.data?.find(item => item.tipo === 'InclusionLaboral')?.aceptado ?? false;
                if (activo) setConsentimientoInclusion(aceptado);
                return aceptado;
            })
            .catch(() => {
                if (activo) setErrorConsentimiento('No se pudo verificar la autorización de inclusión. Adminístrala desde Privacidad y mis datos.');
                return false;
            })
            .finally(() => {
                if (activo) setCargandoConsentimiento(false);
            });

        talentoService.getPerfil().then(async res => {
            const p = res.data;
            const inclusionAutorizada = await consentimiento;
            if (!activo) return;
            setPerfilExiste(true);
            setForm({
                carreraOcupacion: p.carreraOcupacion || '',
                resumenLaboral: p.resumenLaboral || '',
                portafolioUrl: p.portafolioUrl || '',
                nivelEducacional: p.nivelEducacional || 'Universitaria',
                anosExperiencia: p.anosExperiencia || 0,
                pretensionRenta: p.pretensionRenta || '',
                competenciasTexto: (p.competencias || []).join(', '),
                idiomas: (p.idiomas || []).map(idioma => typeof idioma === 'string'
                    ? { nombre: idioma, nivel: '' }
                    : { nombre: idioma.nombre || '', nivel: idioma.nivel || '' }),
                discapacidadLey21015: inclusionAutorizada && (p.discapacidadLey21015 || false),
            });
        }).catch(err => {
            if (activo && err.response?.status !== 404) {
                setError(err.response?.data?.detail || 'No se pudo cargar el perfil profesional.');
            }
        });
        return () => {
            activo = false;
        };
    }, []);

    const cambiar = e => {
        const value = e.target.type === 'checkbox' ? e.target.checked : e.target.value;
        setForm(prev => ({ ...prev, [e.target.name]: value }));
    };

    const agregarIdioma = () => {
        setForm(prev => prev.idiomas.length >= 10
            ? prev
            : { ...prev, idiomas: [...prev.idiomas, { nombre: '', nivel: '' }] });
    };

    const cambiarIdioma = (indice, campo, valor) => {
        setForm(prev => ({
            ...prev,
            idiomas: prev.idiomas.map((idioma, i) =>
                i === indice ? { ...idioma, [campo]: valor } : idioma
            ),
        }));
    };

    const quitarIdioma = indice => {
        setForm(prev => ({
            ...prev,
            idiomas: prev.idiomas.filter((_, i) => i !== indice),
        }));
    };

    const guardar = async e => {
        e.preventDefault();
        setLoading(true);
        setError('');
        setExito(false);
        try {
            await talentoService.updatePerfil({
                carreraOcupacion: form.carreraOcupacion,
                resumenLaboral: form.resumenLaboral.trim() || null,
                portafolioUrl: form.portafolioUrl.trim() || null,
                nivelEducacional: form.nivelEducacional,
                anosExperiencia: Number(form.anosExperiencia),
                pretensionRenta: form.pretensionRenta ? Number(form.pretensionRenta) : null,
                competencias: form.competenciasTexto.split(',').map(v => v.trim()).filter(Boolean),
                idiomas: form.idiomas.map(idioma => ({
                    nombre: idioma.nombre.trim(),
                    nivel: idioma.nivel,
                })),
                discapacidadLey21015: form.discapacidadLey21015,
            });
            setPerfilExiste(true);
            setExito(true);
        } catch (err) {
            const data = err.response?.data;
            setError(data?.detail || data?.title || 'No fue posible guardar el perfil.');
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
                        {exito && <div role="status" className="mb-4 flex flex-wrap items-center gap-2 rounded-xl border border-green-200 bg-green-50 p-4 text-green-700"><CheckCircle className="h-5 w-5" />Perfil guardado correctamente. <Link to="/talento/antecedentes" className="font-bold underline">Agregar educación y experiencia</Link></div>}
                        {error && <div className="mb-4 p-4 rounded-xl bg-red-50 border border-red-200 text-red-700 flex gap-2"><AlertCircle className="w-5 h-5" />{error}</div>}
                        {perfilExiste && !exito && (
                            <Link to="/talento/antecedentes" className="inline-flex items-center gap-2 rounded-xl border border-[#4198B4] px-4 py-2.5 text-sm font-bold text-[#287A96] hover:bg-[#E8F4F7]">
                                Gestionar educación y experiencia
                            </Link>
                        )}
                        <form onSubmit={guardar} className="bg-white rounded-2xl border border-slate-100 p-6 grid grid-cols-1 md:grid-cols-2 gap-4">
                            <input name="carreraOcupacion" value={form.carreraOcupacion} onChange={cambiar} required minLength={2} maxLength={100} placeholder="Carrera u ocupación" className="border rounded-xl px-4 py-3 text-sm" />
                            <select name="nivelEducacional" value={form.nivelEducacional} onChange={cambiar} className="border rounded-xl px-4 py-3 text-sm">
                                {['Básica', 'Media', 'Técnica', 'Universitaria', 'Postgrado'].map(v => <option key={v} value={v}>{v}</option>)}
                            </select>
                            <input name="anosExperiencia" type="number" min="0" max="60" value={form.anosExperiencia} onChange={cambiar} placeholder="Años de experiencia" className="border rounded-xl px-4 py-3 text-sm" />
                            <input name="pretensionRenta" type="number" min="0" max="100000000" value={form.pretensionRenta} onChange={cambiar} placeholder="Pretensión de renta CLP" className="border rounded-xl px-4 py-3 text-sm" />
                            <input name="competenciasTexto" value={form.competenciasTexto} onChange={cambiar} placeholder="Competencias separadas por coma" className="border rounded-xl px-4 py-3 text-sm md:col-span-2" />
                            <label className="md:col-span-2 text-sm font-semibold text-slate-700">
                                Resumen laboral
                                <textarea
                                    name="resumenLaboral"
                                    value={form.resumenLaboral}
                                    onChange={cambiar}
                                    maxLength={1200}
                                    rows={4}
                                    placeholder="Resume tu trayectoria y fortalezas sin incluir datos personales."
                                    className="mt-1 w-full resize-y rounded-xl border px-4 py-3 text-sm"
                                />
                                <span className="mt-1 block text-right text-xs font-normal text-slate-500">
                                    {form.resumenLaboral.length}/1200 caracteres
                                </span>
                            </label>
                            <label className="md:col-span-2 text-sm font-semibold text-slate-700">
                                Portafolio multimedia <span className="font-normal text-slate-400">(opcional)</span>
                                <input
                                    name="portafolioUrl"
                                    type="url"
                                    value={form.portafolioUrl}
                                    onChange={cambiar}
                                    maxLength={500}
                                    placeholder="https://..."
                                    className="mt-1 w-full rounded-xl border px-4 py-3 text-sm"
                                />
                                <span className="mt-1 block text-xs font-normal text-slate-500">
                                    El enlace será visible en tu CV ciego para las empresas.
                                </span>
                            </label>
                            <section className="md:col-span-2 space-y-3">
                                <div className="flex items-center justify-between gap-3">
                                    <h2 className="text-sm font-bold text-slate-700">Idiomas y nivel</h2>
                                    <button
                                        type="button"
                                        onClick={agregarIdioma}
                                        disabled={form.idiomas.length >= 10}
                                        className="rounded-lg border border-[#4198B4] px-3 py-2 text-xs font-bold text-[#287A96] disabled:opacity-50"
                                    >
                                        Agregar idioma
                                    </button>
                                </div>
                                {form.idiomas.map((idioma, indice) => (
                                    <div key={indice} className="grid grid-cols-1 gap-2 sm:grid-cols-[1fr_1fr_auto]">
                                        <input
                                            value={idioma.nombre}
                                            onChange={e => cambiarIdioma(indice, 'nombre', e.target.value)}
                                            required
                                            minLength={2}
                                            maxLength={50}
                                            placeholder="Idioma"
                                            aria-label={`Idioma ${indice + 1}`}
                                            className="rounded-xl border px-4 py-3 text-sm"
                                        />
                                        <select
                                            value={idioma.nivel}
                                            onChange={e => cambiarIdioma(indice, 'nivel', e.target.value)}
                                            required
                                            aria-label={`Nivel de idioma ${indice + 1}`}
                                            className="rounded-xl border px-4 py-3 text-sm"
                                        >
                                            <option value="">Selecciona un nivel</option>
                                            {['Básico', 'Intermedio', 'Avanzado', 'Nativo'].map(nivel => (
                                                <option key={nivel} value={nivel}>{nivel}</option>
                                            ))}
                                        </select>
                                        <button
                                            type="button"
                                            onClick={() => quitarIdioma(indice)}
                                            className="rounded-xl border border-red-200 px-3 py-2 text-sm font-semibold text-red-700"
                                            aria-label={`Quitar idioma ${indice + 1}`}
                                        >
                                            Quitar
                                        </button>
                                    </div>
                                ))}
                            </section>
                            <label className="md:col-span-2 flex items-center gap-3 text-sm text-slate-700">
                                <input name="discapacidadLey21015" type="checkbox" checked={form.discapacidadLey21015} onChange={cambiar} disabled={!consentimientoInclusion || cargandoConsentimiento || !!errorConsentimiento} />
                                Marca de inclusión laboral Ley 21.015
                            </label>
                            {errorConsentimiento ? (
                                <p role="alert" className="md:col-span-2 text-sm text-red-700">{errorConsentimiento}</p>
                            ) : !consentimientoInclusion ? (
                                <p className="md:col-span-2 text-sm text-slate-500">
                                    Este dato es opcional y requiere una autorización diferenciada.
                                    {' '}<Link to="/cuenta/privacidad" className="font-semibold text-[#287A96] hover:underline">Revisar autorización</Link>
                                </p>
                            ) : (
                                <p className="md:col-span-2 text-sm text-slate-500">
                                    Tu autorización diferenciada está vigente. Puedes cambiarla en{' '}
                                    <Link to="/cuenta/privacidad" className="font-semibold text-[#287A96] hover:underline">Privacidad y mis datos</Link>.
                                </p>
                            )}
                            <button disabled={loading || cargandoConsentimiento || !!errorConsentimiento} className="md:col-span-2 py-3 rounded-xl bg-[#4198B4] text-white font-bold flex items-center justify-center gap-2 disabled:opacity-50">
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
