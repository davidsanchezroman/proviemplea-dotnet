import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { perfeccionamientoService, talentoService } from '../../services/api';
import {
    AlertCircle, Award, Briefcase, CheckCircle, Clock3, GraduationCap, Loader2,
    Pencil, Plus, Trash2, X,
} from 'lucide-react';

const nivelesEducacionales = ['Básica', 'Media', 'Técnica', 'Universitaria', 'Postgrado'];

const nuevoEstudio = () => ({
    titulo: '',
    nivelEducacional: '',
    institucion: '',
    fechaInicio: '',
    fechaTermino: '',
    enCurso: false,
});

const nuevaExperiencia = () => ({
    cargo: '',
    empresa: '',
    descripcion: '',
    fechaInicio: '',
    fechaTermino: '',
    actualmenteTrabajando: false,
});

const nuevoCurso = () => ({
    nombre: '',
    anioObtencion: new Date().getFullYear(),
});

const obtenerError = (error, alternativa) => {
    const data = error.response?.data;
    if (data?.detail || data?.title) return data.detail || data.title;
    const errores = data?.errors && Object.values(data.errors).flat();
    return errores?.[0] || alternativa;
};

const fechaVisible = (fecha) => {
    if (!fecha) return '';
    const [anio, mes, dia] = fecha.split('-');
    return `${dia}/${mes}/${anio}`;
};

const ordenarPorInicio = (items) =>
    [...items].sort((a, b) => b.fechaInicio.localeCompare(a.fechaInicio));

const Antecedentes = () => {
    const [cargando, setCargando] = useState(true);
    const [perfilExiste, setPerfilExiste] = useState(false);
    const [estudios, setEstudios] = useState([]);
    const [experiencias, setExperiencias] = useState([]);
    const [cursos, setCursos] = useState([]);
    const [estudioEditando, setEstudioEditando] = useState(null);
    const [experienciaEditando, setExperienciaEditando] = useState(null);
    const [cursoEditando, setCursoEditando] = useState(null);
    const [guardando, setGuardando] = useState('');
    const [eliminando, setEliminando] = useState('');
    const [error, setError] = useState('');
    const [mensaje, setMensaje] = useState('');

    useEffect(() => {
        let activo = true;
        const cargar = async () => {
            try {
                await talentoService.getPerfil();
                if (activo) setPerfilExiste(true);
                const [estudiosRes, experienciasRes, cursosRes] = await Promise.all([
                    talentoService.getEstudios(),
                    talentoService.getExperiencias(),
                    perfeccionamientoService.getMisCursos(),
                ]);
                if (activo) {
                    setEstudios(estudiosRes.data || []);
                    setExperiencias(experienciasRes.data || []);
                    setCursos(cursosRes.data || []);
                }
            } catch (err) {
                if (activo) {
                    if (err.response?.status === 404) {
                        setPerfilExiste(false);
                    } else {
                        setError(obtenerError(err, 'No fue posible cargar tus antecedentes.'));
                    }
                }
            } finally {
                if (activo) setCargando(false);
            }
        };
        cargar();
        return () => {
            activo = false;
        };
    }, []);

    const guardarEstudio = async (event) => {
        event.preventDefault();
        const actual = estudioEditando;
        if (actual.fechaTermino && actual.fechaTermino < actual.fechaInicio) {
            setError('La fecha de término debe ser igual o posterior a la fecha de inicio.');
            return;
        }

        setGuardando('estudio');
        setError('');
        setMensaje('');
        const datos = {
            titulo: actual.titulo.trim(),
            nivelEducacional: actual.nivelEducacional,
            institucion: actual.institucion.trim(),
            fechaInicio: actual.fechaInicio,
            fechaTermino: actual.enCurso ? null : actual.fechaTermino || null,
            enCurso: actual.enCurso,
        };
        try {
            const respuesta = actual.id
                ? await talentoService.updateEducacion(actual.id, datos)
                : await talentoService.addEducacion(datos);
            setEstudios(prev => ordenarPorInicio([
                ...prev.filter(item => item.id !== respuesta.data.id),
                respuesta.data,
            ]));
            setEstudioEditando(null);
            setMensaje(actual.id ? 'Antecedente educacional actualizado.' : 'Antecedente educacional agregado.');
        } catch (err) {
            setError(obtenerError(err, 'No fue posible guardar el antecedente educacional.'));
        } finally {
            setGuardando('');
        }
    };

    const guardarExperiencia = async (event) => {
        event.preventDefault();
        const actual = experienciaEditando;
        if (actual.fechaTermino && actual.fechaTermino < actual.fechaInicio) {
            setError('La fecha de término debe ser igual o posterior a la fecha de inicio.');
            return;
        }

        setGuardando('experiencia');
        setError('');
        setMensaje('');
        const datos = {
            cargo: actual.cargo.trim(),
            empresa: actual.empresa.trim(),
            descripcion: actual.descripcion.trim() || null,
            fechaInicio: actual.fechaInicio,
            fechaTermino: actual.actualmenteTrabajando ? null : actual.fechaTermino || null,
            actualmenteTrabajando: actual.actualmenteTrabajando,
        };
        try {
            const respuesta = actual.id
                ? await talentoService.updateLaboral(actual.id, datos)
                : await talentoService.addLaboral(datos);
            setExperiencias(prev => ordenarPorInicio([
                ...prev.filter(item => item.id !== respuesta.data.id),
                respuesta.data,
            ]));
            setExperienciaEditando(null);
            setMensaje(actual.id ? 'Experiencia laboral actualizada.' : 'Experiencia laboral agregada.');
        } catch (err) {
            setError(obtenerError(err, 'No fue posible guardar la experiencia laboral.'));
        } finally {
            setGuardando('');
        }
    };

    const guardarCurso = async (event) => {
        event.preventDefault();
        const actual = cursoEditando;
        setGuardando('curso');
        setError('');
        setMensaje('');
        const datos = {
            nombre: actual.nombre.trim(),
            anioObtencion: Number(actual.anioObtencion),
        };
        try {
            const respuesta = actual.id
                ? await perfeccionamientoService.updateCurso(actual.id, datos)
                : await perfeccionamientoService.addCurso(datos);
            setCursos(prev => [
                ...prev.filter(curso => curso.id !== respuesta.data.id),
                respuesta.data,
            ].sort((a, b) => b.anioObtencion - a.anioObtencion));
            setCursoEditando(null);
            setMensaje(actual.id ? 'Curso complementario actualizado.' : 'Curso complementario agregado.');
        } catch (err) {
            setError(obtenerError(err, 'No fue posible guardar el curso complementario.'));
        } finally {
            setGuardando('');
        }
    };

    const eliminarEstudio = async (estudio) => {
        if (!window.confirm(`¿Eliminar el antecedente "${estudio.titulo}"?`)) return;
        setEliminando(`estudio-${estudio.id}`);
        setError('');
        setMensaje('');
        try {
            await talentoService.deleteEducacion(estudio.id);
            setEstudios(prev => prev.filter(item => item.id !== estudio.id));
            setMensaje('Antecedente educacional eliminado.');
        } catch (err) {
            setError(obtenerError(err, 'No fue posible eliminar el antecedente educacional.'));
        } finally {
            setEliminando('');
        }
    };

    const eliminarExperiencia = async (experiencia) => {
        if (!window.confirm(`¿Eliminar la experiencia "${experiencia.cargo}"?`)) return;
        setEliminando(`experiencia-${experiencia.id}`);
        setError('');
        setMensaje('');
        try {
            await talentoService.deleteLaboral(experiencia.id);
            setExperiencias(prev => prev.filter(item => item.id !== experiencia.id));
            setMensaje('Experiencia laboral eliminada.');
        } catch (err) {
            setError(obtenerError(err, 'No fue posible eliminar la experiencia laboral.'));
        } finally {
            setEliminando('');
        }
    };

    const eliminarCurso = async (curso) => {
        if (!window.confirm(`¿Eliminar el curso "${curso.nombre}"?`)) return;
        setEliminando(`curso-${curso.id}`);
        setError('');
        setMensaje('');
        try {
            await perfeccionamientoService.deleteCurso(curso.id);
            setCursos(prev => prev.filter(item => item.id !== curso.id));
            setMensaje('Curso complementario eliminado.');
        } catch (err) {
            setError(obtenerError(err, 'No fue posible eliminar el curso complementario.'));
        } finally {
            setEliminando('');
        }
    };

    const inputClass = 'mt-1 w-full rounded-xl border border-slate-200 px-4 py-3 text-sm text-slate-700 outline-none focus:border-[#4198B4] focus:ring-2 focus:ring-[#4198B4]/20';
    const botonSecundario = 'inline-flex items-center gap-2 rounded-xl border border-slate-200 px-3 py-2 text-sm font-semibold text-slate-600 transition-colors hover:bg-slate-50 disabled:opacity-50';

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="min-w-0 flex-1 max-lg:pb-20 space-y-6">
                        <header className="flex flex-col justify-between gap-4 sm:flex-row sm:items-center">
                            <div>
                                <h1 className="text-2xl font-black text-[#0F243E]">Antecedentes educacionales y laborales</h1>
                                <p className="mt-1 text-sm text-slate-500">
                                    Agrega varios registros; cada uno se guarda como antecedente independiente de tu CV ciego.
                                </p>
                            </div>
                            <Link to="/talento/perfil" className="text-sm font-semibold text-[#287A96] hover:underline">
                                Volver a mi perfil
                            </Link>
                        </header>

                        {error && (
                            <div role="alert" className="flex items-start gap-3 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                                <AlertCircle className="mt-0.5 h-5 w-5 shrink-0" />
                                <span>{error}</span>
                            </div>
                        )}
                        {mensaje && (
                            <div role="status" className="flex items-start gap-3 rounded-xl border border-green-200 bg-green-50 p-4 text-sm text-green-700">
                                <CheckCircle className="mt-0.5 h-5 w-5 shrink-0" />
                                <span>{mensaje}</span>
                            </div>
                        )}

                        {cargando ? (
                            <div className="flex items-center justify-center rounded-2xl bg-white p-12 text-slate-500">
                                <Loader2 className="mr-3 h-5 w-5 animate-spin" /> Cargando perfil y antecedentes…
                            </div>
                        ) : !perfilExiste ? (
                            <section className="rounded-2xl border border-slate-100 bg-white p-8 text-center shadow-sm">
                                <AlertCircle className="mx-auto mb-3 h-10 w-10 text-amber-500" />
                                <h2 className="font-bold text-[#0F243E]">Primero crea tu perfil profesional</h2>
                                <p className="mx-auto mt-2 max-w-xl text-sm leading-6 text-slate-500">
                                    El backend requiere un perfil laboral antes de asociarle estudios o experiencias.
                                    Completa los datos básicos y vuelve aquí para agregar tus antecedentes.
                                </p>
                                <Link to="/talento/completar-perfil" className="mt-5 inline-flex rounded-xl bg-[#4198B4] px-5 py-3 text-sm font-bold text-white">
                                    Completar perfil profesional
                                </Link>
                            </section>
                        ) : (
                            <>
                                <section className="space-y-4 rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
                                    <div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-center">
                                        <div className="flex items-center gap-3">
                                            <div className="rounded-xl bg-[#E8F4F7] p-2.5 text-[#287A96]">
                                                <GraduationCap className="h-5 w-5" />
                                            </div>
                                            <div>
                                                <h2 className="font-bold text-[#0F243E]">Educación</h2>
                                                <p className="text-sm text-slate-500">{estudios.length} antecedente(s)</p>
                                            </div>
                                        </div>
                                        {!estudioEditando && (
                                            <button type="button" onClick={() => { setError(''); setEstudioEditando(nuevoEstudio()); }} className="inline-flex items-center justify-center gap-2 rounded-xl bg-[#4198B4] px-4 py-2.5 text-sm font-bold text-white">
                                                <Plus className="h-4 w-4" /> Agregar estudio
                                            </button>
                                        )}
                                    </div>

                                    {estudioEditando && (
                                        <form onSubmit={guardarEstudio} className="grid grid-cols-1 gap-4 rounded-xl border border-[#D4E9EF] bg-[#F7FBFC] p-5 md:grid-cols-2">
                                            <h3 className="font-bold text-[#0F243E] md:col-span-2">
                                                {estudioEditando.id ? 'Editar antecedente educacional' : 'Nuevo antecedente educacional'}
                                            </h3>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Título o programa
                                                <input className={inputClass} value={estudioEditando.titulo} onChange={e => setEstudioEditando({ ...estudioEditando, titulo: e.target.value })} required minLength={2} maxLength={120} />
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Nivel educacional
                                                <select className={inputClass} value={estudioEditando.nivelEducacional} onChange={e => setEstudioEditando({ ...estudioEditando, nivelEducacional: e.target.value })} required>
                                                    <option value="">Selecciona un nivel</option>
                                                    {nivelesEducacionales.map(nivel => <option key={nivel} value={nivel}>{nivel}</option>)}
                                                </select>
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700 md:col-span-2">
                                                Institución
                                                <input className={inputClass} value={estudioEditando.institucion} onChange={e => setEstudioEditando({ ...estudioEditando, institucion: e.target.value })} required minLength={2} maxLength={120} />
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Fecha de inicio
                                                <input className={inputClass} type="date" value={estudioEditando.fechaInicio} onChange={e => setEstudioEditando({ ...estudioEditando, fechaInicio: e.target.value })} required />
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Fecha de término
                                                <input className={inputClass} type="date" value={estudioEditando.fechaTermino} min={estudioEditando.fechaInicio || undefined} onChange={e => setEstudioEditando({ ...estudioEditando, fechaTermino: e.target.value })} disabled={estudioEditando.enCurso} />
                                            </label>
                                            <label className="flex items-start gap-3 text-sm text-slate-700 md:col-span-2">
                                                <input type="checkbox" checked={estudioEditando.enCurso} onChange={e => setEstudioEditando({ ...estudioEditando, enCurso: e.target.checked, fechaTermino: e.target.checked ? '' : estudioEditando.fechaTermino })} className="mt-1 h-4 w-4 accent-[#287A96]" />
                                                <span>Actualmente cursando</span>
                                            </label>
                                            <div className="flex flex-wrap justify-end gap-2 md:col-span-2">
                                                <button type="button" onClick={() => setEstudioEditando(null)} className={botonSecundario}><X className="h-4 w-4" /> Cancelar</button>
                                                <button type="submit" disabled={guardando === 'estudio'} className="inline-flex items-center gap-2 rounded-xl bg-[#0F243E] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">
                                                    {guardando === 'estudio' && <Loader2 className="h-4 w-4 animate-spin" />}
                                                    {estudioEditando.id ? 'Guardar cambios' : 'Guardar estudio'}
                                                </button>
                                            </div>
                                        </form>
                                    )}

                                    {estudios.length === 0 ? (
                                        <p className="rounded-xl bg-slate-50 p-5 text-center text-sm text-slate-500">Aún no has agregado estudios.</p>
                                    ) : (
                                        <ul className="space-y-3">
                                            {estudios.map(estudio => (
                                                <li key={estudio.id} className="flex flex-col justify-between gap-4 rounded-xl border border-slate-100 p-4 sm:flex-row sm:items-start">
                                                    <div className="min-w-0">
                                                        <h3 className="font-bold text-slate-800">{estudio.titulo}</h3>
                                                        <p className="mt-1 text-sm text-slate-600">{estudio.nivelEducacional} · {estudio.institucion}</p>
                                                        <p className="mt-2 flex items-center gap-1.5 text-xs text-slate-500">
                                                            <Clock3 className="h-3.5 w-3.5" />
                                                            {fechaVisible(estudio.fechaInicio)} — {estudio.enCurso ? 'En curso' : fechaVisible(estudio.fechaTermino) || 'Sin fecha de término'}
                                                        </p>
                                                    </div>
                                                    <div className="flex shrink-0 flex-wrap gap-2">
                                                        <button type="button" disabled={!!guardando || !!eliminando} onClick={() => { setError(''); setEstudioEditando({ ...estudio, fechaTermino: estudio.fechaTermino || '' }); }} aria-label={`Editar ${estudio.titulo}`} className={botonSecundario}>
                                                            <Pencil className="h-4 w-4" /> Editar
                                                        </button>
                                                        <button type="button" disabled={!!guardando || !!eliminando} onClick={() => eliminarEstudio(estudio)} aria-label={`Eliminar ${estudio.titulo}`} className="inline-flex items-center gap-2 rounded-xl border border-red-200 px-3 py-2 text-sm font-semibold text-red-700 hover:bg-red-50 disabled:opacity-50">
                                                            {eliminando === `estudio-${estudio.id}` ? <Loader2 className="h-4 w-4 animate-spin" /> : <Trash2 className="h-4 w-4" />}
                                                            Eliminar
                                                        </button>
                                                    </div>
                                                </li>
                                            ))}
                                        </ul>
                                    )}
                                </section>

                                <section className="space-y-4 rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
                                    <div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-center">
                                        <div className="flex items-center gap-3">
                                            <div className="rounded-xl bg-[#E8F4F7] p-2.5 text-[#287A96]">
                                                <Briefcase className="h-5 w-5" />
                                            </div>
                                            <div>
                                                <h2 className="font-bold text-[#0F243E]">Experiencia laboral</h2>
                                                <p className="text-sm text-slate-500">{experiencias.length} experiencia(s)</p>
                                            </div>
                                        </div>
                                        {!experienciaEditando && (
                                            <button type="button" onClick={() => { setError(''); setExperienciaEditando(nuevaExperiencia()); }} className="inline-flex items-center justify-center gap-2 rounded-xl bg-[#4198B4] px-4 py-2.5 text-sm font-bold text-white">
                                                <Plus className="h-4 w-4" /> Agregar experiencia
                                            </button>
                                        )}
                                    </div>

                                    {experienciaEditando && (
                                        <form onSubmit={guardarExperiencia} className="grid grid-cols-1 gap-4 rounded-xl border border-[#D4E9EF] bg-[#F7FBFC] p-5 md:grid-cols-2">
                                            <h3 className="font-bold text-[#0F243E] md:col-span-2">
                                                {experienciaEditando.id ? 'Editar experiencia laboral' : 'Nueva experiencia laboral'}
                                            </h3>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Cargo
                                                <input className={inputClass} value={experienciaEditando.cargo} onChange={e => setExperienciaEditando({ ...experienciaEditando, cargo: e.target.value })} required minLength={2} maxLength={120} />
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Empresa
                                                <input className={inputClass} value={experienciaEditando.empresa} onChange={e => setExperienciaEditando({ ...experienciaEditando, empresa: e.target.value })} required minLength={2} maxLength={120} />
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700 md:col-span-2">
                                                Funciones y logros
                                                <textarea className={`${inputClass} resize-y`} value={experienciaEditando.descripcion} onChange={e => setExperienciaEditando({ ...experienciaEditando, descripcion: e.target.value })} maxLength={1200} rows={4} placeholder="Describe funciones y logros sin incluir nombres de personas, teléfonos, correos ni enlaces." />
                                                <span className="mt-1 block text-xs font-normal text-slate-500">{experienciaEditando.descripcion.length}/1200 caracteres</span>
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Fecha de inicio
                                                <input className={inputClass} type="date" value={experienciaEditando.fechaInicio} onChange={e => setExperienciaEditando({ ...experienciaEditando, fechaInicio: e.target.value })} required />
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Fecha de término
                                                <input className={inputClass} type="date" value={experienciaEditando.fechaTermino} min={experienciaEditando.fechaInicio || undefined} onChange={e => setExperienciaEditando({ ...experienciaEditando, fechaTermino: e.target.value })} disabled={experienciaEditando.actualmenteTrabajando} />
                                            </label>
                                            <label className="flex items-start gap-3 text-sm text-slate-700 md:col-span-2">
                                                <input type="checkbox" checked={experienciaEditando.actualmenteTrabajando} onChange={e => setExperienciaEditando({ ...experienciaEditando, actualmenteTrabajando: e.target.checked, fechaTermino: e.target.checked ? '' : experienciaEditando.fechaTermino })} className="mt-1 h-4 w-4 accent-[#287A96]" />
                                                <span>Actualmente trabajo aquí</span>
                                            </label>
                                            <p className="text-xs leading-5 text-slate-500 md:col-span-2">
                                                La descripción puede aparecer en el CV ciego. No incluyas información de contacto ni datos que permitan identificarte.
                                            </p>
                                            <div className="flex flex-wrap justify-end gap-2 md:col-span-2">
                                                <button type="button" onClick={() => setExperienciaEditando(null)} className={botonSecundario}><X className="h-4 w-4" /> Cancelar</button>
                                                <button type="submit" disabled={guardando === 'experiencia'} className="inline-flex items-center gap-2 rounded-xl bg-[#0F243E] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">
                                                    {guardando === 'experiencia' && <Loader2 className="h-4 w-4 animate-spin" />}
                                                    {experienciaEditando.id ? 'Guardar cambios' : 'Guardar experiencia'}
                                                </button>
                                            </div>
                                        </form>
                                    )}

                                    {experiencias.length === 0 ? (
                                        <p className="rounded-xl bg-slate-50 p-5 text-center text-sm text-slate-500">Aún no has agregado experiencias laborales.</p>
                                    ) : (
                                        <ul className="space-y-3">
                                            {experiencias.map(experiencia => (
                                                <li key={experiencia.id} className="flex flex-col justify-between gap-4 rounded-xl border border-slate-100 p-4 sm:flex-row sm:items-start">
                                                    <div className="min-w-0">
                                                        <h3 className="font-bold text-slate-800">{experiencia.cargo}</h3>
                                                        <p className="mt-1 text-sm text-slate-600">{experiencia.empresa}</p>
                                                        <p className="mt-2 flex items-center gap-1.5 text-xs text-slate-500">
                                                            <Clock3 className="h-3.5 w-3.5" />
                                                            {fechaVisible(experiencia.fechaInicio)} — {experiencia.actualmenteTrabajando ? 'Actualidad' : fechaVisible(experiencia.fechaTermino) || 'Sin fecha de término'}
                                                        </p>
                                                        {experiencia.descripcion && <p className="mt-3 whitespace-pre-line text-sm leading-6 text-slate-600">{experiencia.descripcion}</p>}
                                                    </div>
                                                    <div className="flex shrink-0 flex-wrap gap-2">
                                                        <button type="button" disabled={!!guardando || !!eliminando} onClick={() => { setError(''); setExperienciaEditando({ ...experiencia, fechaTermino: experiencia.fechaTermino || '', descripcion: experiencia.descripcion || '' }); }} aria-label={`Editar ${experiencia.cargo}`} className={botonSecundario}>
                                                            <Pencil className="h-4 w-4" /> Editar
                                                        </button>
                                                        <button type="button" disabled={!!guardando || !!eliminando} onClick={() => eliminarExperiencia(experiencia)} aria-label={`Eliminar ${experiencia.cargo}`} className="inline-flex items-center gap-2 rounded-xl border border-red-200 px-3 py-2 text-sm font-semibold text-red-700 hover:bg-red-50 disabled:opacity-50">
                                                            {eliminando === `experiencia-${experiencia.id}` ? <Loader2 className="h-4 w-4 animate-spin" /> : <Trash2 className="h-4 w-4" />}
                                                            Eliminar
                                                        </button>
                                                    </div>
                                                </li>
                                            ))}
                                        </ul>
                                    )}
                                </section>

                                <section className="space-y-4 rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
                                    <div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-center">
                                        <div className="flex items-center gap-3">
                                            <div className="rounded-xl bg-[#E8F4F7] p-2.5 text-[#287A96]">
                                                <Award className="h-5 w-5" />
                                            </div>
                                            <div>
                                                <h2 className="font-bold text-[#0F243E]">Cursos complementarios</h2>
                                                <p className="text-sm text-slate-500">{cursos.length} curso(s)</p>
                                            </div>
                                        </div>
                                        {!cursoEditando && (
                                            <button
                                                type="button"
                                                onClick={() => { setError(''); setCursoEditando(nuevoCurso()); }}
                                                className="inline-flex items-center justify-center gap-2 rounded-xl bg-[#4198B4] px-4 py-2.5 text-sm font-bold text-white"
                                            >
                                                <Plus className="h-4 w-4" /> Agregar curso
                                            </button>
                                        )}
                                    </div>

                                    {cursoEditando && (
                                        <form onSubmit={guardarCurso} className="grid grid-cols-1 gap-4 rounded-xl border border-[#D4E9EF] bg-[#F7FBFC] p-5 md:grid-cols-2">
                                            <h3 className="font-bold text-[#0F243E] md:col-span-2">
                                                {cursoEditando.id ? 'Editar curso complementario' : 'Nuevo curso complementario'}
                                            </h3>
                                            <label className="text-sm font-semibold text-slate-700 md:col-span-2">
                                                Nombre del curso
                                                <input
                                                    className={inputClass}
                                                    value={cursoEditando.nombre}
                                                    onChange={e => setCursoEditando({ ...cursoEditando, nombre: e.target.value })}
                                                    required
                                                    minLength={2}
                                                    maxLength={150}
                                                />
                                            </label>
                                            <label className="text-sm font-semibold text-slate-700">
                                                Año de obtención
                                                <input
                                                    className={inputClass}
                                                    type="number"
                                                    min="1900"
                                                    max="2100"
                                                    value={cursoEditando.anioObtencion}
                                                    onChange={e => setCursoEditando({ ...cursoEditando, anioObtencion: e.target.value })}
                                                    required
                                                />
                                            </label>
                                            <div className="flex flex-wrap items-end justify-end gap-2">
                                                <button type="button" onClick={() => setCursoEditando(null)} className={botonSecundario}>
                                                    <X className="h-4 w-4" /> Cancelar
                                                </button>
                                                <button type="submit" disabled={guardando === 'curso'} className="inline-flex items-center gap-2 rounded-xl bg-[#0F243E] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">
                                                    {guardando === 'curso' && <Loader2 className="h-4 w-4 animate-spin" />}
                                                    {cursoEditando.id ? 'Guardar cambios' : 'Guardar curso'}
                                                </button>
                                            </div>
                                        </form>
                                    )}

                                    {cursos.length === 0 ? (
                                        <p className="rounded-xl bg-slate-50 p-5 text-center text-sm text-slate-500">Aún no has agregado cursos complementarios.</p>
                                    ) : (
                                        <ul className="space-y-3">
                                            {cursos.map(curso => (
                                                <li key={curso.id} className="flex flex-col justify-between gap-4 rounded-xl border border-slate-100 p-4 sm:flex-row sm:items-center">
                                                    <div className="min-w-0">
                                                        <h3 className="font-bold text-slate-800">{curso.nombre}</h3>
                                                        <p className="mt-1 text-sm text-slate-500">{curso.anioObtencion}</p>
                                                    </div>
                                                    <div className="flex shrink-0 flex-wrap gap-2">
                                                        <button
                                                            type="button"
                                                            disabled={!!guardando || !!eliminando}
                                                            onClick={() => { setError(''); setCursoEditando({ ...curso }); }}
                                                            aria-label={`Editar ${curso.nombre}`}
                                                            className={botonSecundario}
                                                        >
                                                            <Pencil className="h-4 w-4" /> Editar
                                                        </button>
                                                        <button
                                                            type="button"
                                                            disabled={!!guardando || !!eliminando}
                                                            onClick={() => eliminarCurso(curso)}
                                                            aria-label={`Eliminar ${curso.nombre}`}
                                                            className="inline-flex items-center gap-2 rounded-xl border border-red-200 px-3 py-2 text-sm font-semibold text-red-700 hover:bg-red-50 disabled:opacity-50"
                                                        >
                                                            {eliminando === `curso-${curso.id}` ? <Loader2 className="h-4 w-4 animate-spin" /> : <Trash2 className="h-4 w-4" />}
                                                            Eliminar
                                                        </button>
                                                    </div>
                                                </li>
                                            ))}
                                        </ul>
                                    )}
                                </section>
                            </>
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default Antecedentes;
