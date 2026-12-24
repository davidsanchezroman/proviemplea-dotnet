// =============================================
// PROVIEMPLEA - EQUIPO DE LA EMPRESA
// archivo: src/pages/empresa/EquipoEmpresa.jsx
// descripción: Miembros de la empresa (GET /api/empresas/me/usuarios).
// El administrador agrega reclutadores (POST) y los desactiva (DELETE,
// baja lógica). Las reglas (dominio corporativo, consentimiento, solo
// el administrador, conservar un administrador activo) las aplica la API.
// Solo el administrador ve esta pantalla: la lista trae correos (T-02).
// =============================================

import { useState, useEffect } from 'react';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import PoliticaAviso from '../../components/privacy/PoliticaAviso';
import usePoliticaPrivacidad from '../../hooks/usePoliticaPrivacidad';
import { empresaService } from '../../services/api';
import { useAuth } from '../../context/AuthContext';
import { formatearFecha } from '../../utils/formatters';
import { AlertCircle, CheckCircle, Loader2, UserPlus, Users } from 'lucide-react';
import { tablaMovil, cabeceraMovil, cuerpoMovil, celdaMovil, rotuloMovil } from '../../constants/tablaMovil';

const FORM_VACIO = { run: '', nombreCompleto: '', email: '', password: '', telefono: '', aceptaTratamientoDatos: false };
const CAMPOS = [
    { name: 'run', label: 'RUN', autoComplete: 'off', placeholder: '12.345.678-5' },
    { name: 'nombreCompleto', label: 'Nombre completo', autoComplete: 'off' },
    { name: 'email', label: 'Correo corporativo', type: 'email', autoComplete: 'off' },
    { name: 'password', label: 'Contraseña inicial (8 a 128 caracteres)', type: 'password', autoComplete: 'new-password' },
    { name: 'telefono', label: 'Teléfono (opcional)', type: 'tel', autoComplete: 'off' },
];
const entrada = 'w-full px-4 py-2.5 rounded-xl border border-slate-200 text-sm outline-none focus:border-[#4198B4]';

// Errores de validación de la API ({ errors: { Email: [...] } }) indexados en minúscula inicial.
const erroresPorCampo = (data) => Object.fromEntries(Object.entries(data?.errors ?? {})
    .map(([campo, mensajes]) => [campo.charAt(0).toLowerCase() + campo.slice(1), mensajes[0]]));

const EquipoEmpresa = () => {
    const { usuario, identidad } = useAuth();
    const esAdministrador = identidad?.rolEmpresa === 'Administrador';
    const { politica } = usePoliticaPrivacidad();
    const [miembros, setMiembros] = useState([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState('');
    const [exito, setExito] = useState('');
    const [form, setForm] = useState(FORM_VACIO);
    const [errores, setErrores] = useState({});
    const [guardando, setGuardando] = useState(false);
    const [porDesactivar, setPorDesactivar] = useState(null);

    const cargar = () => empresaService.getUsuarios()
        .then((res) => setMiembros(res.data || []))
        .catch((err) => setError(err.response?.data?.detail || 'No fue posible cargar el equipo.'))
        .finally(() => setLoading(false));

    useEffect(() => { if (esAdministrador) cargar(); }, [esAdministrador]);

    const cambiar = (e) => {
        const { name, value, type, checked } = e.target;
        setForm((prev) => ({ ...prev, [name]: type === 'checkbox' ? checked : value }));
        setErrores((prev) => ({ ...prev, [name]: '' }));
    };

    const agregar = async (e) => {
        e.preventDefault();
        setGuardando(true);
        setError('');
        setExito('');
        try {
            const res = await empresaService.addUsuario({ ...form, telefono: form.telefono || null });
            setExito(`${res.data.nombreCompleto} ya puede ingresar con la contraseña inicial.`);
            setForm(FORM_VACIO);
            setErrores({});
            await cargar();
        } catch (err) {
            const data = err.response?.data;
            const porCampo = erroresPorCampo(data);
            setErrores(porCampo);
            // Un error que no corresponde a un campo del formulario se muestra arriba.
            const enFormulario = Object.keys(porCampo).some((campo) => campo in FORM_VACIO);
            if (!enFormulario) setError(Object.values(porCampo)[0] || data?.detail || 'No fue posible agregar al reclutador.');
        } finally {
            setGuardando(false);
        }
    };

    const desactivar = async (miembro) => {
        setError('');
        setExito('');
        try {
            await empresaService.deleteUsuario(miembro.usuarioId);
            setExito(`${miembro.nombreCompleto} fue desactivado y ya no puede ingresar.`);
            setPorDesactivar(null);
            await cargar();
        } catch (err) {
            setError(err.response?.data?.detail || 'No fue posible desactivar al usuario.');
        }
    };

    const cambiarRol = async (miembro, rol) => {
        setError('');
        setExito('');
        try {
            await empresaService.cambiarRolUsuario(miembro.usuarioId, rol);
            setExito(`${miembro.nombreCompleto} ahora es ${rol}.`);
            await cargar();
        } catch (err) {
            const data = err.response?.data;
            setError(Object.values(data?.errors ?? {})[0]?.[0] || data?.detail || 'No fue posible cambiar el rol.');
        }
    };

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main id="main-content" className="flex-1 max-lg:min-w-0 max-lg:pb-20 space-y-6">
                        <header>
                            <h1 className="text-2xl font-black text-[#0F243E]">Equipo</h1>
                            <p className="text-slate-500 text-sm mt-1">
                                Personas de tu empresa con acceso a la vitrina de talentos.
                            </p>
                        </header>

                        {identidad && !esAdministrador && (
                            <div role="note" className="p-4 rounded-xl bg-sky-50 border border-sky-200 text-sm text-sky-800">
                                Solo el administrador de la empresa gestiona el equipo.
                            </div>
                        )}

                        {error && (
                            <div role="alert" className="flex items-start gap-3 p-4 rounded-xl border bg-red-50 border-red-200">
                                <AlertCircle className="w-5 h-5 text-red-500 shrink-0" aria-hidden="true" />
                                <p className="text-sm text-red-700">{error}</p>
                            </div>
                        )}
                        {exito && (
                            <div role="status" className="flex items-start gap-3 p-4 rounded-xl border bg-green-50 border-green-200">
                                <CheckCircle className="w-5 h-5 text-green-600 shrink-0" aria-hidden="true" />
                                <p className="text-sm text-green-800">{exito}</p>
                            </div>
                        )}

                        {esAdministrador && <section aria-labelledby="titulo-miembros" className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                            <h2 id="titulo-miembros" className="font-bold text-sm flex items-center gap-2 text-[#0F243E] mb-4">
                                <Users className="w-4 h-4 text-[#4198B4]" aria-hidden="true" /> Miembros
                            </h2>
                            {loading ? (
                                <Loader2 className="w-6 h-6 animate-spin text-[#4198B4]" aria-label="Cargando" />
                            ) : (
                                <table className={`w-full text-sm ${tablaMovil}`} role="table" aria-labelledby="titulo-miembros">
                                    <thead className={cabeceraMovil}>
                                        <tr className="text-left text-xs text-slate-500">
                                            <th scope="col" className="py-2">Nombre</th>
                                            <th scope="col">Correo</th>
                                            <th scope="col">Rol</th>
                                            <th scope="col">Estado</th>
                                            <th scope="col">Alta</th>
                                            {esAdministrador && <th scope="col"><span className="sr-only">Acciones</span></th>}
                                        </tr>
                                    </thead>
                                    <tbody className={cuerpoMovil} role="rowgroup">
                                        {miembros.map((m) => (
                                            <tr key={m.usuarioId} role="row" className={`border-t border-slate-100 ${cuerpoMovil} max-lg:py-3`}>
                                                <td role="cell" className={`py-3 font-semibold text-slate-800 ${celdaMovil}`}>{m.nombreCompleto}</td>
                                                <td role="cell" data-label="Correo" className={`text-slate-600 max-lg:break-all ${celdaMovil} ${rotuloMovil}`}>{m.email}</td>
                                                <td role="cell" data-label="Rol" className={`${celdaMovil} ${rotuloMovil}`}>
                                                    {m.activo && m.usuarioId !== usuario?.id_usuario ? (
                                                        <select value={m.rol} aria-label={`Rol de ${m.nombreCompleto}`}
                                                            onChange={(e) => cambiarRol(m, e.target.value)}
                                                            className="px-2 py-1 text-xs border border-slate-200 rounded-lg">
                                                            <option value="Administrador">Administrador</option>
                                                            <option value="Reclutador">Reclutador</option>
                                                        </select>
                                                    ) : m.rol}
                                                </td>
                                                <td role="cell" data-label="Estado" className={`${celdaMovil} ${rotuloMovil}`}>{m.activo ? 'Activo' : 'Desactivado'}</td>
                                                <td role="cell" data-label="Alta" className={`${celdaMovil} ${rotuloMovil}`}>{formatearFecha(m.fechaAltaUtc)}</td>
                                                {esAdministrador && (
                                                    <td role="cell" className={`text-right ${celdaMovil} max-lg:text-left max-lg:pt-2`}>
                                                        {m.activo && m.usuarioId !== usuario?.id_usuario && (porDesactivar === m.usuarioId ? (
                                                            <span className="inline-flex gap-2 max-lg:flex-wrap">
                                                                <button type="button" onClick={() => desactivar(m)}
                                                                    className="text-xs font-bold text-red-700 underline">
                                                                    Confirmar desactivación
                                                                </button>
                                                                <button type="button" onClick={() => setPorDesactivar(null)}
                                                                    className="text-xs text-slate-500 underline">
                                                                    Cancelar
                                                                </button>
                                                            </span>
                                                        ) : (
                                                            <button type="button" onClick={() => setPorDesactivar(m.usuarioId)}
                                                                aria-label={`Desactivar a ${m.nombreCompleto}`}
                                                                className="text-xs font-bold text-red-600 hover:underline">
                                                                Desactivar
                                                            </button>
                                                        ))}
                                                    </td>
                                                )}
                                            </tr>
                                        ))}
                                    </tbody>
                                </table>
                            )}
                        </section>}

                        {esAdministrador && (
                            <section aria-labelledby="titulo-agregar" className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                                <h2 id="titulo-agregar" className="font-bold text-sm flex items-center gap-2 text-[#0F243E] mb-1">
                                    <UserPlus className="w-4 h-4 text-[#4198B4]" aria-hidden="true" /> Agregar reclutador
                                </h2>
                                <p className="text-xs text-slate-500 mb-4">
                                    El correo debe ser del dominio de tu empresa. Comparte la contraseña inicial por un canal seguro.
                                </p>
                                <form onSubmit={agregar} className="grid md:grid-cols-2 gap-4" noValidate>
                                    {CAMPOS.map(({ name, label, type = 'text', ...resto }) => (
                                        <div key={name} className="space-y-1">
                                            <label htmlFor={`reclutador-${name}`} className="text-xs font-semibold text-slate-700">{label}</label>
                                            <input id={`reclutador-${name}`} name={name} type={type} value={form[name]}
                                                onChange={cambiar} className={entrada} aria-invalid={Boolean(errores[name])}
                                                aria-describedby={errores[name] ? `reclutador-${name}-error` : undefined} {...resto} />
                                            {errores[name] && (
                                                <p id={`reclutador-${name}-error`} className="text-xs text-red-600">{errores[name]}</p>
                                            )}
                                        </div>
                                    ))}
                                    <div className="md:col-span-2 space-y-3">
                                        {politica && <PoliticaAviso politica={politica} texto={politica.textoConsentimientoDatos} />}
                                        <label className="flex items-start gap-3 rounded-xl border border-slate-200 p-4 text-sm text-slate-700">
                                            <input type="checkbox" name="aceptaTratamientoDatos" checked={form.aceptaTratamientoDatos}
                                                onChange={cambiar} className="mt-1 h-4 w-4 accent-[#287A96]" />
                                            <span>El reclutador aceptó expresamente el tratamiento de sus datos personales para esta finalidad.</span>
                                        </label>
                                        {errores.aceptaTratamientoDatos && (
                                            <p className="text-xs text-red-600">{errores.aceptaTratamientoDatos}</p>
                                        )}
                                    </div>
                                    <button type="submit" disabled={guardando || !form.aceptaTratamientoDatos}
                                        className="md:col-span-2 py-3 rounded-xl bg-[#4198B4] text-white text-sm font-bold
                                            flex justify-center items-center gap-2 disabled:opacity-50">
                                        {guardando && <Loader2 className="w-4 h-4 animate-spin" aria-hidden="true" />}
                                        Agregar reclutador
                                    </button>
                                </form>
                            </section>
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default EquipoEmpresa;
