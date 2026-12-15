import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ArrowLeft, CheckCircle, Loader2 } from 'lucide-react';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import ClaveTemporal from '../../components/admin/ClaveTemporal';
import PoliticaAviso from '../../components/privacy/PoliticaAviso';
import usePoliticaPrivacidad from '../../hooks/usePoliticaPrivacidad';
import { adminService, catalogoService } from '../../services/api';

const VACIO = {
    run: '', nombreCompleto: '', email: '', telefono: '', direccion: '', comunaId: '',
    respaldoConsentimiento: '', aceptaTratamientoDatos: false, aceptaInclusion: false, aceptaContactoEmpresas: false,
};
const inputClass = 'mt-1 w-full rounded-xl border border-slate-200 px-3 py-2 text-sm font-normal';
const labelClass = 'text-xs font-semibold text-slate-600';
const casillaClass = 'flex items-start gap-3 rounded-xl border border-slate-200 bg-white p-4 text-sm text-slate-700';

// T-07: la OMIL crea la cuenta de una persona que atiende en la oficina. La API la deja aprobada y
// registra al ejecutivo como autor.
const NuevoTalentoAdmin = () => {
    const { politica, errorPolitica } = usePoliticaPrivacidad();
    const [comunas, setComunas] = useState([]);
    const [form, setForm] = useState(VACIO);
    const [comprobante, setComprobante] = useState(null);
    const [error, setError] = useState('');
    const [guardando, setGuardando] = useState(false);
    const [creado, setCreado] = useState(null);

    useEffect(() => {
        catalogoService.getComunas().then(res => setComunas(res.data || []))
            .catch(() => setError('No fue posible cargar las comunas. Recarga la página.'));
    }, []);

    const cambiar = ({ target: { name, type, value, checked } }) =>
        setForm(prev => ({ ...prev, [name]: type === 'checkbox' ? checked : value }));

    const crear = async (e) => {
        e.preventDefault();
        setGuardando(true);
        setError('');
        try {
            const { data } = await adminService.crearVecino({ ...form, comprobante });
            setCreado({ ...data, nombre: form.nombreCompleto });
        } catch (err) {
            const data = err.response?.data;
            setError(Object.values(data?.errors ?? {}).flat()[0] || data?.detail || 'No fue posible crear el talento.');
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
                            <Link to="/admin/talentos" aria-label="Volver a Gestión de Talentos" className="rounded-xl border border-slate-200 p-2">
                                <ArrowLeft className="h-4 w-4" />
                            </Link>
                            <div>
                                <h1 className="text-2xl font-black text-[#0F243E]">Crear nuevo talento</h1>
                                <p className="text-sm text-slate-500">Atención presencial · la cuenta queda aprobada y registrada a tu nombre</p>
                            </div>
                        </header>

                        {creado ? (
                            <>
                                <div role="status" className="flex items-center gap-2 rounded-xl border border-green-200 bg-green-50 p-4 text-sm text-green-800">
                                    <CheckCircle className="h-4 w-4 shrink-0" aria-hidden="true" /> Se creó la cuenta de {creado.nombre}.
                                </div>
                                {creado.claveTemporal
                                    ? <ClaveTemporal email={creado.email} clave={creado.claveTemporal} />
                                    : <p className="rounded-2xl border border-slate-100 bg-white p-5 text-sm text-slate-600">Sin correo, la persona no puede ingresar a la plataforma: su perfil lo gestiona la OMIL. Si más adelante tiene correo, agrégalo en su ficha y entrégale el acceso.</p>}
                                <div className="flex flex-wrap gap-3">
                                    <Link to={`/admin/talentos/${creado.id}/perfil`} className="rounded-xl bg-[#287A96] px-4 py-2 text-sm font-bold text-white">Continuar con el perfil laboral</Link>
                                    <Link to={`/admin/talentos/${creado.id}`} className="rounded-xl border border-slate-200 px-4 py-2 text-sm font-bold text-slate-600">Ver ficha</Link>
                                </div>
                            </>
                        ) : (
                            <form onSubmit={crear} aria-label="Crear nuevo talento" className="space-y-6">
                                <section className="rounded-2xl border border-slate-100 bg-white p-5">
                                    <h2 className="mb-3 text-sm font-bold text-[#0F243E]">Datos de la persona</h2>
                                    <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
                                        <label className={labelClass}>RUN
                                            <input name="run" required maxLength={12} value={form.run} onChange={cambiar} placeholder="12.345.678-5" className={inputClass} />
                                        </label>
                                        <label className={labelClass}>Nombre completo
                                            <input name="nombreCompleto" required minLength={3} maxLength={150} value={form.nombreCompleto} onChange={cambiar} className={inputClass} />
                                        </label>
                                        <label className={labelClass}>Correo (opcional)
                                            <input name="email" type="email" maxLength={100} value={form.email} onChange={cambiar} className={inputClass} />
                                            <span className="mt-1 block font-normal text-slate-500">Con correo se genera una clave para que ingrese. Sin correo, la OMIL gestiona su perfil.</span>
                                        </label>
                                        <label className={labelClass}>Teléfono (opcional)
                                            <input name="telefono" type="tel" maxLength={20} value={form.telefono} onChange={cambiar} className={inputClass} />
                                        </label>
                                        <label className={labelClass}>Dirección (opcional)
                                            <input name="direccion" maxLength={250} value={form.direccion} onChange={cambiar} className={inputClass} />
                                        </label>
                                        <label className={labelClass}>Comuna
                                            <select name="comunaId" required value={form.comunaId} onChange={cambiar} className={inputClass}>
                                                <option value="">Selecciona una comuna</option>
                                                {comunas.map(c => <option key={c.id} value={c.id}>{c.nombre}</option>)}
                                            </select>
                                        </label>
                                        <label className={`${labelClass} md:col-span-2`}>Comprobante de residencia (PDF, PNG o JPG, hasta 5 MB)
                                            <input type="file" required accept=".pdf,.png,.jpg,.jpeg" onChange={e => setComprobante(e.target.files?.[0] || null)} className={inputClass} />
                                        </label>
                                    </div>
                                </section>

                                {errorPolitica && <p role="alert" className="rounded-xl bg-red-50 p-4 text-sm text-red-700">{errorPolitica}</p>}
                                {politica && (
                                    <section aria-label="Autorizaciones" className="space-y-3">
                                        <PoliticaAviso politica={politica} texto={politica.textoConsentimientoDatos} />
                                        <label className={casillaClass}>
                                            <input name="aceptaTratamientoDatos" type="checkbox" required checked={form.aceptaTratamientoDatos} onChange={cambiar} className="mt-1 h-4 w-4 accent-[#287A96]" />
                                            <span>La persona conoció este texto y firmó la autorización de tratamiento de datos.</span>
                                        </label>
                                        <PoliticaAviso politica={politica} titulo="Autorización opcional de inclusión laboral (Ley 21.015)" texto={politica.textoConsentimientoInclusion} />
                                        <label className={casillaClass}>
                                            <input name="aceptaInclusion" type="checkbox" checked={form.aceptaInclusion} onChange={cambiar} className="mt-1 h-4 w-4 accent-[#287A96]" />
                                            <span>Opcional: la persona también firmó la autorización de inclusión laboral.</span>
                                        </label>
                                        <PoliticaAviso politica={politica} titulo="Autorización opcional para compartir el contacto con empresas derivadas" texto={politica.textoConsentimientoContacto} />
                                        <label className={casillaClass}>
                                            <input name="aceptaContactoEmpresas" type="checkbox" checked={form.aceptaContactoEmpresas} onChange={cambiar} className="mt-1 h-4 w-4 accent-[#287A96]" />
                                            <span>Opcional: la persona también firmó la autorización para entregar su nombre, correo y teléfono.</span>
                                        </label>
                                        <label className={`${labelClass} block`}>Dónde quedó el documento firmado
                                            <input name="respaldoConsentimiento" required minLength={5} maxLength={200} value={form.respaldoConsentimiento} onChange={cambiar} placeholder="Ejemplo: folio 123, carpeta de atención presencial" className={`${inputClass} bg-white`} />
                                        </label>
                                    </section>
                                )}

                                {error && <p role="alert" className="rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">{error}</p>}
                                <div className="flex gap-3">
                                    <button type="submit" disabled={guardando || !politica} className="inline-flex items-center gap-2 rounded-xl bg-[#287A96] px-4 py-2 text-sm font-bold text-white disabled:opacity-60">
                                        {guardando && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />} Crear talento
                                    </button>
                                    <Link to="/admin/talentos" className="rounded-xl border border-slate-200 px-4 py-2 text-sm font-bold text-slate-600">Cancelar</Link>
                                </div>
                            </form>
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default NuevoTalentoAdmin;
