import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ArrowLeft, CheckCircle, Loader2 } from 'lucide-react';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import ClaveTemporal from '../../components/admin/ClaveTemporal';
import PoliticaAviso from '../../components/privacy/PoliticaAviso';
import { TIPOS_EMPRESA } from '../../constants/api';
import usePoliticaPrivacidad from '../../hooks/usePoliticaPrivacidad';
import { adminService, catalogoService } from '../../services/api';

const VACIO = {
    rutEmpresa: '', razonSocial: '', sectorIndustrialId: '', tipoEmpresa: '', comunaId: '', beneficios: '',
    run: '', nombreCompleto: '', email: '', telefono: '', respaldoConsentimiento: '', aceptaTratamientoDatos: false,
};
const inputClass = 'mt-1 w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-normal';
const labelClass = 'text-xs font-semibold text-slate-600';

// T-07: la OMIL crea una empresa con su primer administrador. La API la deja aprobada y registra al
// ejecutivo como autor.
const NuevaEmpresaAdmin = () => {
    const { politica, errorPolitica } = usePoliticaPrivacidad();
    const [catalogos, setCatalogos] = useState({ rubros: [], comunas: [] });
    const [form, setForm] = useState(VACIO);
    const [error, setError] = useState('');
    const [guardando, setGuardando] = useState(false);
    const [creada, setCreada] = useState(null);

    useEffect(() => {
        Promise.all([catalogoService.getRubros(), catalogoService.getComunas()])
            .then(([r, c]) => setCatalogos({ rubros: r.data || [], comunas: c.data || [] }))
            .catch(() => setError('No fue posible cargar los rubros y comunas. Recarga la página.'));
    }, []);

    const cambiar = ({ target: { name, type, value, checked } }) =>
        setForm(prev => ({ ...prev, [name]: type === 'checkbox' ? checked : value }));

    const crear = async (e) => {
        e.preventDefault();
        setGuardando(true);
        setError('');
        try {
            const { data } = await adminService.crearEmpresa({
                ...form,
                sectorIndustrialId: Number(form.sectorIndustrialId),
                comunaId: Number(form.comunaId),
                telefono: form.telefono || null,
                beneficios: form.beneficios || null,
            });
            setCreada({ ...data, nombre: form.razonSocial });
        } catch (err) {
            const data = err.response?.data;
            setError(Object.values(data?.errors ?? {}).flat()[0] || data?.detail || 'No fue posible crear la empresa.');
        } finally {
            setGuardando(false);
        }
    };

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="min-w-0 flex-1 space-y-6 max-lg:pb-20">
                        <header className="flex items-center gap-4">
                            <Link to="/admin/empresas" aria-label="Volver a Gestión de Empresas" className="rounded-xl border border-slate-200 p-2">
                                <ArrowLeft className="h-4 w-4" />
                            </Link>
                            <div>
                                <h1 className="text-2xl font-black text-[#0F243E]">Crear nueva empresa</h1>
                                <p className="text-sm text-slate-500">Atención presencial · la empresa queda aprobada y registrada a tu nombre</p>
                            </div>
                        </header>

                        {creada ? (
                            <>
                                <div role="status" className="flex items-center gap-2 rounded-xl border border-green-200 bg-green-50 p-4 text-sm text-green-800">
                                    <CheckCircle className="h-4 w-4 shrink-0" aria-hidden="true" /> Se creó la empresa {creada.nombre}.
                                </div>
                                <ClaveTemporal email={creada.email} clave={creada.claveTemporal} />
                                <div className="flex flex-wrap gap-3">
                                    <Link to={`/admin/empresas/${creada.id}`} className="rounded-xl bg-[#287A96] px-4 py-2 text-sm font-bold text-white">Ver ficha de la empresa</Link>
                                    <Link to="/admin/empresas" className="rounded-xl border border-slate-200 px-4 py-2 text-sm font-bold text-slate-600">Volver al listado</Link>
                                </div>
                            </>
                        ) : (
                            <form onSubmit={crear} aria-label="Crear nueva empresa" className="space-y-6">
                                <section className="rounded-2xl border border-slate-100 bg-white p-5">
                                    <h2 className="mb-3 text-sm font-bold text-[#0F243E]">Datos de la empresa</h2>
                                    <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
                                        <label className={labelClass}>RUT de la empresa
                                            <input name="rutEmpresa" required maxLength={12} value={form.rutEmpresa} onChange={cambiar} placeholder="76.123.456-0" className={inputClass} />
                                        </label>
                                        <label className={labelClass}>Razón social
                                            <input name="razonSocial" required minLength={2} maxLength={150} value={form.razonSocial} onChange={cambiar} className={inputClass} />
                                        </label>
                                        <label className={labelClass}>Rubro
                                            <select name="sectorIndustrialId" required value={form.sectorIndustrialId} onChange={cambiar} className={inputClass}>
                                                <option value="">Selecciona un rubro</option>
                                                {catalogos.rubros.map(r => <option key={r.id} value={r.id}>{r.nombre}</option>)}
                                            </select>
                                        </label>
                                        <label className={labelClass}>Tipo de empresa
                                            <select name="tipoEmpresa" required value={form.tipoEmpresa} onChange={cambiar} className={inputClass}>
                                                <option value="">Selecciona un tipo</option>
                                                {TIPOS_EMPRESA.map(t => <option key={t} value={t}>{t}</option>)}
                                            </select>
                                        </label>
                                        <label className={labelClass}>Comuna
                                            <select name="comunaId" required value={form.comunaId} onChange={cambiar} className={inputClass}>
                                                <option value="">Selecciona una comuna</option>
                                                {catalogos.comunas.map(c => <option key={c.id} value={c.id}>{c.nombre}</option>)}
                                            </select>
                                        </label>
                                        <label className={labelClass}>Beneficios (opcional)
                                            <input name="beneficios" maxLength={500} value={form.beneficios} onChange={cambiar} className={inputClass} />
                                        </label>
                                    </div>
                                </section>

                                <section className="rounded-2xl border border-slate-100 bg-white p-5">
                                    <h2 className="text-sm font-bold text-[#0F243E]">Representante</h2>
                                    <p className="mb-3 text-xs text-slate-500">Será el primer administrador de la empresa y podrá agregar a los demás usuarios.</p>
                                    <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
                                        <label className={labelClass}>RUN del representante
                                            <input name="run" required maxLength={12} value={form.run} onChange={cambiar} placeholder="12.345.678-5" className={inputClass} />
                                        </label>
                                        <label className={labelClass}>Nombre completo
                                            <input name="nombreCompleto" required minLength={3} maxLength={150} value={form.nombreCompleto} onChange={cambiar} className={inputClass} />
                                        </label>
                                        <label className={labelClass}>Correo corporativo
                                            <input name="email" type="email" required maxLength={100} value={form.email} onChange={cambiar} className={inputClass} />
                                            <span className="mt-1 block font-normal text-slate-500">No se aceptan Gmail, Hotmail ni similares. Los demás usuarios deberán usar el mismo dominio.</span>
                                        </label>
                                        <label className={labelClass}>Teléfono de contacto (opcional)
                                            <input name="telefono" type="tel" maxLength={20} value={form.telefono} onChange={cambiar} className={inputClass} />
                                        </label>
                                    </div>
                                </section>

                                {errorPolitica && <p role="alert" className="rounded-xl bg-red-50 p-4 text-sm text-red-700">{errorPolitica}</p>}
                                {politica && (
                                    <section aria-label="Autorización" className="space-y-3">
                                        <PoliticaAviso politica={politica} texto={politica.textoConsentimientoDatos} />
                                        <label className="flex items-start gap-3 rounded-xl border border-slate-200 bg-white p-4 text-sm text-slate-700">
                                            <input name="aceptaTratamientoDatos" type="checkbox" required checked={form.aceptaTratamientoDatos} onChange={cambiar} className="mt-1 h-4 w-4 accent-[#287A96]" />
                                            <span>El representante conoció este texto y firmó la autorización de tratamiento de datos.</span>
                                        </label>
                                        <label className={`${labelClass} block`}>Dónde quedó el documento firmado
                                            <input name="respaldoConsentimiento" required minLength={5} maxLength={200} value={form.respaldoConsentimiento} onChange={cambiar} placeholder="Ejemplo: folio 123, carpeta de atención presencial" className={inputClass} />
                                        </label>
                                    </section>
                                )}

                                {error && <p role="alert" className="rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">{error}</p>}
                                <div className="flex gap-3">
                                    <button type="submit" disabled={guardando || !politica} className="inline-flex items-center gap-2 rounded-xl bg-[#287A96] px-4 py-2 text-sm font-bold text-white disabled:opacity-60">
                                        {guardando && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />} Crear empresa
                                    </button>
                                    <Link to="/admin/empresas" className="rounded-xl border border-slate-200 px-4 py-2 text-sm font-bold text-slate-600">Cancelar</Link>
                                </div>
                            </form>
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default NuevaEmpresaAdmin;
