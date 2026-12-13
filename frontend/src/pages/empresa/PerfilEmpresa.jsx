// =============================================
// PROVIEMPLEA - PERFIL EMPRESA
// archivo: src/pages/empresa/PerfilEmpresa.jsx
// descripción: Gestión del perfil empresarial.
// Permite ver y editar información de la empresa.
// Solo el Administrador edita los datos corporativos (T-01); el
// reclutador los ve en modo lectura y edita sus datos en "Mis datos".
// =============================================

import { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { MODALIDADES_CONTRATACION } from '../../constants/api';
import { empresaService, catalogoService } from '../../services/api';
import { Building2, Edit, Save, Loader2, AlertCircle, CheckCircle, Users, X } from 'lucide-react';


// ValidationProblemDetails trae el motivo en errors; ProblemDetails, en detail.
const mensajeApi = (err, porDefecto) => {
    const data = err.response?.data;
    return Object.values(data?.errors ?? {})[0]?.[0] || data?.detail || porDefecto;
};

const PerfilEmpresa = () => {
    const [perfil, setPerfil] = useState(null);
    const [rubros, setRubros] = useState([]);
    const [loading, setLoading] = useState(true);
    const [editando, setEditando] = useState(false);
    const [guardando, setGuardando] = useState(false);
    const [exito, setExito] = useState(false);
    const [errorApi, setErrorApi] = useState('');
    const [logoUrl, setLogoUrl] = useState(null);
    const [subiendoLogo, setSubiendoLogo] = useState(false);
    const [versionLogo, setVersionLogo] = useState(0);   // sube al cambiar el logo: fuerza a pedirlo de nuevo
    const [form, setForm] = useState({
        razonSocial: '',
        beneficios: '',
        sectorIndustrialId: '',
        tipoEmpresa: '',
        resenaEmpresa: '',
        modalidadContratacion: '',
        telefono: '',
    });
    const [miembros, setMiembros] = useState(null);   // null = cargando
    const [errorMiembros, setErrorMiembros] = useState(false);
    const esAdministrador = perfil?.miRol === 'Administrador';

    // Solo el administrador puede leer el equipo (la API responde 403 al reclutador).
    useEffect(() => {
        if (!esAdministrador) return undefined;
        let vigente = true;
        empresaService.getUsuarios()
            .then(({ data }) => { if (vigente) setMiembros(data || []); })
            .catch(() => { if (vigente) setErrorMiembros(true); });
        return () => { vigente = false; };
    }, [esAdministrador]);

    // El logo se pide con el token (no es público) y se muestra como URL local del blob.
    const tieneLogo = perfil?.tieneLogo;
    useEffect(() => {
        if (!tieneLogo) return undefined;
        let url = null;
        let vigente = true;
        empresaService.getLogo()
            .then(({ data }) => {
                if (!vigente) return;
                url = URL.createObjectURL(data);
                setLogoUrl(url);
            })
            .catch(() => { if (vigente) setLogoUrl(null); });
        return () => {
            vigente = false;
            if (url) URL.revokeObjectURL(url);
            setLogoUrl(null);
        };
    }, [tieneLogo, versionLogo]);

    useEffect(() => {
        const cargar = async () => {
            try {
                const [perfilRes, rubrosRes] = await Promise.all([
                    empresaService.getPerfil(),
                    catalogoService.getRubros(),
                ]);
                const datos = perfilRes.data;
                setPerfil(datos);
                setRubros(rubrosRes.data || []);
                setForm({
                    razonSocial: datos?.razonSocial || '',
                    beneficios: datos?.beneficios || '',
                    sectorIndustrialId: datos?.sectorIndustrialId || '',
                    tipoEmpresa: datos?.tipoEmpresa || '',
                    resenaEmpresa: datos?.resenaEmpresa || '',
                    modalidadContratacion: datos?.modalidadContratacion || '',
                    telefono: datos?.telefono || '',
                });
            } catch {
                setPerfil(null);
            } finally {
                setLoading(false);
            }
        };
        cargar();
    }, []);

    const handleGuardar = async () => {
        setGuardando(true);
        setErrorApi('');
        try {
            const payload = {
                razonSocial: form.razonSocial,
                sectorIndustrialId: Number(form.sectorIndustrialId),
                tipoEmpresa: form.tipoEmpresa,
                beneficios: form.beneficios,
                resenaEmpresa: form.resenaEmpresa,
                modalidadContratacion: form.modalidadContratacion || null,
                telefono: form.telefono.trim(),
            };
            const res = await empresaService.updatePerfil(payload);
            setPerfil(res.data);
            setEditando(false);
            setExito(true);
            setTimeout(() => setExito(false), 3000);
        } catch (err) {
            setErrorApi(mensajeApi(err, 'Error al guardar.'));
        } finally {
            setGuardando(false);
        }
    };

    const handleLogo = async (e) => {
        const archivo = e.target.files?.[0];
        e.target.value = '';
        if (!archivo) return;
        setSubiendoLogo(true);
        setErrorApi('');
        try {
            const res = await empresaService.subirLogo(archivo);
            setPerfil(res.data);
            setVersionLogo(v => v + 1);
        } catch (err) {
            setErrorApi(mensajeApi(err, 'No se pudo subir el logo.'));
        } finally {
            setSubiendoLogo(false);
        }
    };

    const inputClass = "w-full px-4 py-3 rounded-xl border border-slate-200 text-sm outline-none transition-all focus:border-[#4198B4] focus:ring-2 focus:ring-[#4198B4]/20";

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 max-lg:min-w-0 max-lg:pb-20 space-y-6">

                        {/* Header */}
                        <div className="flex items-center justify-between max-sm:flex-col max-sm:items-start max-sm:gap-3">
                            <div>
                                <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>
                                    Perfil de Empresa
                                </h1>
                                <p className="text-slate-500 text-sm mt-1">
                                    Gestiona la información de tu empresa.
                                </p>
                            </div>
                            {!esAdministrador ? null : !editando ? (
                                <button onClick={() => setEditando(true)}
                                    className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl
                    text-white text-sm font-semibold transition-opacity hover:opacity-90"
                                    style={{ backgroundColor: '#4198B4' }}>
                                    <Edit className="w-4 h-4" /> Editar
                                </button>
                            ) : (
                                <div className="flex gap-2">
                                    <button onClick={() => setEditando(false)}
                                        className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl
                      text-sm font-semibold border-2 border-slate-200 text-slate-600
                      hover:bg-slate-50 transition-all">
                                        <X className="w-4 h-4" /> Cancelar
                                    </button>
                                    <button onClick={handleGuardar} disabled={guardando}
                                        className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl
                      text-white text-sm font-semibold transition-opacity hover:opacity-90
                      disabled:opacity-60"
                                        style={{ backgroundColor: '#4198B4' }}>
                                        {guardando
                                            ? <><Loader2 className="w-4 h-4 animate-spin" /> Guardando...</>
                                            : <><Save className="w-4 h-4" /> Guardar</>}
                                    </button>
                                </div>
                            )}
                        </div>

                        {perfil && !esAdministrador && (
                            <div role="note" className="p-4 rounded-xl bg-sky-50 border border-sky-200 text-sm text-sky-800">
                                Solo el administrador de la empresa puede editar estos datos. Tus datos de contacto
                                los editas en{' '}
                                <Link to="/cuenta/privacidad" className="font-bold underline">Mis datos</Link>.
                            </div>
                        )}

                        {/* Alertas */}
                        {exito && (
                            <div className="flex items-center gap-3 p-4 rounded-xl bg-green-50 border border-green-200">
                                <CheckCircle className="w-5 h-5 text-green-500" />
                                <p className="text-sm text-green-700 font-semibold">Perfil actualizado correctamente.</p>
                            </div>
                        )}
                        {errorApi && (
                            <div className="flex items-center gap-3 p-4 rounded-xl bg-red-50 border border-red-200">
                                <AlertCircle className="w-5 h-5 text-red-500" />
                                <p className="text-sm text-red-700">{errorApi}</p>
                            </div>
                        )}

                        {/* Card perfil */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6 space-y-6">

                            {/* Avatar empresa */}
                            <div className="flex items-center gap-5 max-sm:flex-wrap">
                                {logoUrl ? (
                                    <img src={logoUrl} alt={`Logo de ${perfil?.razonSocial || 'la empresa'}`}
                                        className="w-16 h-16 rounded-2xl object-contain border border-slate-100 shrink-0" />
                                ) : (
                                    <div className="w-16 h-16 rounded-2xl flex items-center justify-center
                  text-white font-black text-2xl shrink-0"
                                        style={{ backgroundColor: '#0F243E' }} aria-hidden="true">
                                        {(form.razonSocial || perfil?.razonSocial || 'E').charAt(0)}
                                    </div>
                                )}
                                <div>
                                    <h2 className="text-lg font-black" style={{ color: '#0F243E' }}>
                                        {perfil?.razonSocial || 'Mi Empresa'}
                                    </h2>
                                    <p className="text-sm text-slate-500">RUT {perfil?.rutEmpresa}</p>
                                    {esAdministrador && (
                                        <label className="inline-block mt-1 text-xs font-bold text-[#4198B4] cursor-pointer hover:underline">
                                            {subiendoLogo ? 'Subiendo logo…' : (perfil?.tieneLogo ? 'Cambiar logo' : 'Subir logo')}
                                            <input type="file" accept="image/png,image/jpeg" className="sr-only"
                                                aria-label="Logo de la empresa (PNG o JPEG, máximo 1 MB)"
                                                disabled={subiendoLogo} onChange={handleLogo} />
                                        </label>
                                    )}
                                </div>

                                <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                                    <div>
                                        <label className="text-sm font-semibold text-slate-700 block mb-1.5">Dominio corporativo</label>
                                        <p className="text-sm text-slate-700">{perfil?.dominioCorreo ? `@${perfil.dominioCorreo}` : '—'}</p>
                                    </div>
                                    <div>
                                        <label className="text-sm font-semibold text-slate-700 block mb-1.5">Estado OMIL</label>
                                        <p className="text-sm font-bold text-green-700">{perfil?.estadoValidacion || '—'}</p>
                                    </div>
                                </div>
                            </div>

                            <div className="border-t border-slate-100 pt-6 space-y-5">

                                {/* Nombre empresa */}
                                <div>
                                    <label className="text-sm font-semibold text-slate-700 block mb-1.5">
                                        Nombre de la empresa
                                    </label>
                                    {editando ? (
                                        <input type="text" value={form.razonSocial}
                                            onChange={e => setForm({ ...form, razonSocial: e.target.value })}
                                            className={inputClass} />
                                    ) : (
                                        <p className="text-sm text-slate-700">{perfil?.razonSocial || '—'}</p>
                                    )}
                                </div>

                                {/* Teléfono de contacto: el del representante, visible para la OMIL */}
                                {esAdministrador && (
                                    <div>
                                        <label htmlFor="telefono" className="text-sm font-semibold text-slate-700 block mb-1.5">
                                            Teléfono de contacto
                                        </label>
                                        {editando ? (
                                            <>
                                                <input id="telefono" type="tel" value={form.telefono} maxLength={20}
                                                    onChange={e => setForm({ ...form, telefono: e.target.value })}
                                                    placeholder="+56 9 8765 4321" autoComplete="tel"
                                                    aria-describedby="telefono-ayuda" className={inputClass} />
                                                <p id="telefono-ayuda" className="mt-1.5 text-xs text-slate-500">
                                                    La OMIL lo usa para comunicarse contigo sobre tus solicitudes.
                                                </p>
                                            </>
                                        ) : (
                                            <p className="text-sm text-slate-700">{perfil?.telefono || '—'}</p>
                                        )}
                                    </div>
                                )}

                                {/* Rubro */}
                                <div>
                                    <label className="text-sm font-semibold text-slate-700 block mb-1.5">
                                        Rubro
                                    </label>
                                    {editando ? (
                                        <select value={form.sectorIndustrialId}
                                            onChange={e => setForm({ ...form, sectorIndustrialId: e.target.value })}
                                            className={inputClass}>
                                            <option value="">Selecciona rubro</option>
                                            {rubros.map(r => (
                                                <option key={r.id} value={r.id}>{r.nombre}</option>
                                            ))}
                                        </select>
                                    ) : (
                                        <p className="text-sm text-slate-700">{perfil?.rubro || '—'}</p>
                                    )}
                                </div>

                                {/* Tipo de empresa */}
                                <div>
                                    <label className="text-sm font-semibold text-slate-700 block mb-1.5">
                                        Tipo de empresa
                                    </label>
                                    {editando ? (
                                        <select value={form.tipoEmpresa}
                                            onChange={e => setForm({ ...form, tipoEmpresa: e.target.value })}
                                            className={inputClass}>
                                            <option value="">Selecciona tipo</option>
                                            {['Micro','Pequeña','Mediana','Grande','Sin fines de lucro','Pública'].map(v =>
                                                <option key={v} value={v}>{v}</option>
                                            )}
                                        </select>
                                    ) : (
                                        <p className="text-sm text-slate-700">{perfil?.tipoEmpresa || '—'}</p>
                                    )}
                                </div>

                                {/* Modalidad de contratación */}
                                <div>
                                    <label htmlFor="modalidad" className="text-sm font-semibold text-slate-700 block mb-1.5">
                                        Modalidad de contratación
                                    </label>
                                    {editando ? (
                                        <select id="modalidad" value={form.modalidadContratacion}
                                            onChange={e => setForm({ ...form, modalidadContratacion: e.target.value })}
                                            className={inputClass}>
                                            <option value="">Sin indicar</option>
                                            {MODALIDADES_CONTRATACION.map(m => <option key={m} value={m}>{m}</option>)}
                                        </select>
                                    ) : (
                                        <p className="text-sm text-slate-700">{perfil?.modalidadContratacion || '—'}</p>
                                    )}
                                </div>

                                {/* Reseña */}
                                <div>
                                    <label htmlFor="resena" className="text-sm font-semibold text-slate-700 block mb-1.5">
                                        Reseña de la empresa
                                    </label>
                                    {editando ? (
                                        <textarea id="resena" value={form.resenaEmpresa} maxLength={1000}
                                            onChange={e => setForm({ ...form, resenaEmpresa: e.target.value })}
                                            placeholder="Qué hace la empresa y qué la distingue..."
                                            rows={4}
                                            className={inputClass + ' resize-none'} />
                                    ) : (
                                        <p className="text-sm text-slate-700 leading-relaxed whitespace-pre-line">
                                            {perfil?.resenaEmpresa || '—'}
                                        </p>
                                    )}
                                </div>

                                {/* Beneficios */}
                                <div>
                                    <label className="text-sm font-semibold text-slate-700 block mb-1.5">
                                        Beneficios para empleados
                                    </label>
                                    {editando ? (
                                        <textarea value={form.beneficios}
                                            onChange={e => setForm({ ...form, beneficios: e.target.value })}
                                            placeholder="Ej: Seguro médico, trabajo remoto, bono anual..."
                                            rows={3}
                                            className={inputClass + ' resize-none'} />
                                    ) : (
                                        <p className="text-sm text-slate-700 leading-relaxed">
                                            {perfil?.beneficios || '—'}
                                        </p>
                                    )}
                                </div>
                            </div>
                        </div>

                        {/* Usuarios de la empresa */}
                        {esAdministrador && <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                            <div className="flex items-center justify-between mb-4">
                                <h3 className="font-bold text-sm flex items-center gap-2"
                                    style={{ color: '#0F243E' }}>
                                    <Users className="w-4 h-4" style={{ color: '#4198B4' }} />
                                    Usuarios de la empresa{miembros && ` (${miembros.length})`}
                                </h3>
                            </div>
                            {errorMiembros ? (
                                <p role="alert" className="mb-4 text-sm text-red-700">No fue posible cargar los usuarios.</p>
                            ) : !miembros ? (
                                <p className="mb-4 text-sm text-slate-500">Cargando usuarios…</p>
                            ) : (
                                <ul aria-label="Usuarios de la empresa" className="mb-4 divide-y divide-slate-100">
                                    {miembros.map(m => (
                                        <li key={m.usuarioId} className="flex flex-wrap items-center justify-between gap-2 py-3">
                                            <div className="min-w-0">
                                                <p className="text-sm font-semibold text-slate-700">{m.nombreCompleto}</p>
                                                <p className="break-all text-xs text-slate-500">{m.email}</p>
                                            </div>
                                            <div className="flex gap-2 text-[11px] font-bold">
                                                <span className="rounded-full bg-[#E8F4F7] px-2.5 py-1 text-[#287A96]">{m.rol}</span>
                                                <span className={`rounded-full px-2.5 py-1 ${m.activo ? 'bg-green-100 text-green-800' : 'bg-slate-100 text-slate-600'}`}>
                                                    {m.activo ? 'Activo' : 'Desactivado'}
                                                </span>
                                            </div>
                                        </li>
                                    ))}
                                </ul>
                            )}
                            <p className="text-sm text-slate-500">
                                Agrega reclutadores, cambia roles o desactiva accesos.{' '}
                                <Link to="/empresa/equipo" className="font-bold text-[#4198B4] hover:underline">
                                    Gestionar equipo
                                </Link>
                            </p>
                        </div>}

                    </main>
                </div>
            </div>
        </div>
    );
};

export default PerfilEmpresa;
