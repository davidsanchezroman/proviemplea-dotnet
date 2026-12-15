import { useState } from 'react';
import { Loader2 } from 'lucide-react';
import PoliticaAviso from '../privacy/PoliticaAviso';
import usePoliticaPrivacidad from '../../hooks/usePoliticaPrivacidad';
import { adminService } from '../../services/api';

const VACIO = {
    run: '', nombreCompleto: '', email: '', telefono: '', rol: '', respaldoConsentimiento: '', aceptaTratamientoDatos: false,
};
const inputClass = 'mt-1 w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-normal';
const labelClass = 'text-xs font-semibold text-slate-600';

// T-07: la OMIL suma un usuario a una empresa aprobada, desde su ficha. onCreado recibe { email, claveTemporal }.
const NuevoUsuarioEmpresa = ({ empresaId, dominio, onCreado, onCancelar }) => {
    const { politica, errorPolitica } = usePoliticaPrivacidad();
    const [form, setForm] = useState(VACIO);
    const [error, setError] = useState('');
    const [guardando, setGuardando] = useState(false);

    const cambiar = ({ target: { name, type, value, checked } }) =>
        setForm(prev => ({ ...prev, [name]: type === 'checkbox' ? checked : value }));

    const crear = async (e) => {
        e.preventDefault();
        setGuardando(true);
        setError('');
        try {
            const { data } = await adminService.crearUsuarioEmpresa(empresaId, { ...form, telefono: form.telefono || null });
            onCreado(data, form.nombreCompleto);
        } catch (err) {
            const data = err.response?.data;
            setError(Object.values(data?.errors ?? {}).flat()[0] || data?.detail || 'No fue posible crear el usuario.');
            setGuardando(false);
        }
    };

    return (
        <form onSubmit={crear} aria-label="Crear nuevo usuario" className="space-y-4 rounded-2xl border border-slate-100 bg-white p-5">
            <div>
                <h2 className="text-sm font-bold text-[#0F243E]">Crear nuevo usuario</h2>
                <p className="text-xs text-slate-500">Atención presencial · la cuenta queda aprobada y registrada a tu nombre</p>
            </div>
            <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
                <label className={labelClass}>RUN
                    <input autoFocus name="run" required maxLength={12} value={form.run} onChange={cambiar} placeholder="12.345.678-5" className={inputClass} />
                </label>
                <label className={labelClass}>Nombre completo
                    <input name="nombreCompleto" required minLength={3} maxLength={150} value={form.nombreCompleto} onChange={cambiar} className={inputClass} />
                </label>
                <label className={labelClass}>Correo corporativo
                    <input name="email" type="email" required maxLength={100} value={form.email} onChange={cambiar} className={inputClass} />
                    {dominio && <span className="mt-1 block font-normal text-slate-500">Debe terminar en @{dominio}</span>}
                </label>
                <label className={labelClass}>Teléfono (opcional)
                    <input name="telefono" type="tel" maxLength={20} value={form.telefono} onChange={cambiar} className={inputClass} />
                </label>
                <label className={labelClass}>Rol
                    <select name="rol" required value={form.rol} onChange={cambiar} className={inputClass}>
                        <option value="">Selecciona un rol</option>
                        <option value="Reclutador">Reclutador</option>
                        <option value="Administrador">Administrador</option>
                    </select>
                    <span className="mt-1 block font-normal text-slate-500">El administrador también edita la empresa y gestiona a sus usuarios.</span>
                </label>
            </div>

            {errorPolitica && <p role="alert" className="rounded-xl bg-red-50 p-4 text-sm text-red-700">{errorPolitica}</p>}
            {politica && (
                <section aria-label="Autorización" className="space-y-3">
                    <PoliticaAviso politica={politica} texto={politica.textoConsentimientoDatos} />
                    <label className="flex items-start gap-3 rounded-xl border border-slate-200 bg-white p-4 text-sm text-slate-700">
                        <input name="aceptaTratamientoDatos" type="checkbox" required checked={form.aceptaTratamientoDatos} onChange={cambiar} className="mt-1 h-4 w-4 accent-[#287A96]" />
                        <span>La persona conoció este texto y firmó la autorización de tratamiento de datos.</span>
                    </label>
                    <label className={`${labelClass} block`}>Dónde quedó el documento firmado
                        <input name="respaldoConsentimiento" required minLength={5} maxLength={200} value={form.respaldoConsentimiento} onChange={cambiar} placeholder="Ejemplo: folio 123, carpeta de atención presencial" className={inputClass} />
                    </label>
                </section>
            )}

            {error && <p role="alert" className="rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">{error}</p>}
            <div className="flex gap-3">
                <button type="submit" disabled={guardando || !politica} className="inline-flex items-center gap-2 rounded-xl bg-[#287A96] px-4 py-2 text-sm font-bold text-white disabled:opacity-60">
                    {guardando && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />} Crear usuario
                </button>
                <button type="button" onClick={onCancelar} className="rounded-xl border border-slate-200 px-4 py-2 text-sm font-bold text-slate-600">Cancelar</button>
            </div>
        </form>
    );
};

export default NuevoUsuarioEmpresa;
