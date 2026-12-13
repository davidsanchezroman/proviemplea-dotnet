import { useState } from 'react';
import { AlertCircle, Loader2 } from 'lucide-react';

const aFormulario = (p, inclusionAutorizada) => ({
    carreraOcupacion: p?.carreraOcupacion || '',
    resumenLaboral: p?.resumenLaboral || '',
    nivelEducacional: p?.nivelEducacional || 'Universitaria',
    anosExperiencia: p?.anosExperiencia || 0,
    pretensionRenta: p?.pretensionRenta || '',
    competenciasTexto: (p?.competencias || []).join(', '),
    idiomas: (p?.idiomas || []).map(idioma => typeof idioma === 'string'
        ? { nombre: idioma, nivel: '' }
        : { nombre: idioma.nombre || '', nivel: idioma.nivel || '' }),
    discapacidadLey21015: inclusionAutorizada && (p?.discapacidadLey21015 || false),
});

// Formulario del CV ciego. Lo usan el vecino (talentoService) y la OMIL en una atención presencial
// (adminService.perfilDeVecino(id), T-06). Se monta cuando el perfil y la autorización ya cargaron.
const PerfilLaboralForm = ({ servicio, perfil, inclusionAutorizada, avisoInclusion, bloqueado = false, onEnviar, onGuardado }) => {
    const [loading, setLoading] = useState(false);
    const [error, setError] = useState('');
    const [form, setForm] = useState(() => aFormulario(perfil, inclusionAutorizada));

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
        onEnviar();   // la página quita el aviso del guardado anterior
        try {
            const { data } = await servicio.updatePerfil({
                carreraOcupacion: form.carreraOcupacion,
                resumenLaboral: form.resumenLaboral.trim() || null,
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
            onGuardado(data);
        } catch (err) {
            const datos = err.response?.data;
            // Los 400 de validación traen los mensajes en `errors` (p. ej. el bloqueo de datos personales).
            const detalles = datos?.errors ? Object.values(datos.errors).flat().join(' ') : '';
            setError(detalles || datos?.detail || datos?.title || 'No fue posible guardar el perfil.');
        } finally {
            setLoading(false);
        }
    };

    return (
        <>
            {error && <div role="alert" className="mb-4 p-4 rounded-xl bg-red-50 border border-red-200 text-red-700 flex gap-2"><AlertCircle className="w-5 h-5" />{error}</div>}
            <form onSubmit={guardar} className="bg-white rounded-2xl border border-slate-100 p-6 grid grid-cols-1 md:grid-cols-2 gap-4">
                <label className="text-sm font-semibold text-slate-700">
                    Carrera u ocupación
                    <input name="carreraOcupacion" value={form.carreraOcupacion} onChange={cambiar} required minLength={2} maxLength={100} className="mt-1 w-full rounded-xl border px-4 py-3 text-sm font-normal" />
                </label>
                <label className="text-sm font-semibold text-slate-700">
                    Nivel educacional
                    <select name="nivelEducacional" value={form.nivelEducacional} onChange={cambiar} className="mt-1 w-full rounded-xl border px-4 py-3 text-sm font-normal">
                        {['Básica', 'Media', 'Técnica', 'Universitaria', 'Postgrado'].map(v => <option key={v} value={v}>{v}</option>)}
                    </select>
                </label>
                <label className="text-sm font-semibold text-slate-700">
                    Años de experiencia
                    <input name="anosExperiencia" type="number" min="0" max="60" value={form.anosExperiencia} onChange={cambiar} className="mt-1 w-full rounded-xl border px-4 py-3 text-sm font-normal" />
                </label>
                <label className="text-sm font-semibold text-slate-700">
                    Pretensión de renta en pesos
                    <input name="pretensionRenta" type="number" min="0" max="100000000" value={form.pretensionRenta} onChange={cambiar} className="mt-1 w-full rounded-xl border px-4 py-3 text-sm font-normal" />
                </label>
                <label className="text-sm font-semibold text-slate-700 md:col-span-2">
                    Competencias separadas por coma
                    <input name="competenciasTexto" value={form.competenciasTexto} onChange={cambiar} className="mt-1 w-full rounded-xl border px-4 py-3 text-sm font-normal" />
                </label>
                <label className="md:col-span-2 text-sm font-semibold text-slate-700">
                    Resumen laboral
                    <textarea
                        name="resumenLaboral"
                        value={form.resumenLaboral}
                        onChange={cambiar}
                        maxLength={1200}
                        rows={4}
                        placeholder="Trayectoria y fortalezas, sin incluir datos personales."
                        className="mt-1 w-full resize-y rounded-xl border px-4 py-3 text-sm"
                    />
                    <span className="mt-1 block text-right text-xs font-normal text-slate-500">
                        {form.resumenLaboral.length}/1200 caracteres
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
                    <input name="discapacidadLey21015" type="checkbox" checked={form.discapacidadLey21015} onChange={cambiar} disabled={!inclusionAutorizada} />
                    Marca de inclusión laboral Ley 21.015
                </label>
                <div className="md:col-span-2 text-sm text-slate-500">{avisoInclusion}</div>
                <button disabled={loading || bloqueado} className="md:col-span-2 py-3 rounded-xl bg-[#4198B4] text-white font-bold flex items-center justify-center gap-2 disabled:opacity-50">
                    {loading ? <Loader2 className="w-5 h-5 animate-spin" /> : 'Guardar perfil'}
                </button>
            </form>
        </>
    );
};

export default PerfilLaboralForm;
