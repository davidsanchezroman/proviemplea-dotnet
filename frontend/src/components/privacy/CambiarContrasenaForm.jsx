// =============================================
// PROVIEMPLEA - CAMBIAR CONTRASEÑA
// archivo: src/components/privacy/CambiarContrasenaForm.jsx
// descripción: Cambio de contraseña de la cuenta autenticada, para los tres
// roles (PUT /api/usuarios/me/contrasena). Pide la actual; la nueva debe
// tener entre 8 y 128 caracteres y ser distinta (lo valida también la API).
// =============================================

import { useEffect, useRef, useState } from 'react';
import { useLocation } from 'react-router-dom';
import { CheckCircle, KeyRound, Loader2 } from 'lucide-react';
import { mensajeError, privacidadService } from '../../services/api';

const VACIO = { contrasenaActual: '', contrasenaNueva: '', confirmacion: '' };
const CAMPOS = [
    { name: 'contrasenaActual', label: 'Contraseña actual', autoComplete: 'current-password' },
    { name: 'contrasenaNueva', label: 'Contraseña nueva (8 a 128 caracteres)', autoComplete: 'new-password' },
    { name: 'confirmacion', label: 'Repite la contraseña nueva', autoComplete: 'new-password' },
];

const validar = ({ contrasenaActual, contrasenaNueva, confirmacion }) => {
    const errores = {};
    if (!contrasenaActual) errores.contrasenaActual = 'Ingresa tu contraseña actual.';
    if (contrasenaNueva.length < 8 || contrasenaNueva.length > 128)
        errores.contrasenaNueva = 'La contraseña debe tener entre 8 y 128 caracteres.';
    else if (contrasenaNueva === contrasenaActual)
        errores.contrasenaNueva = 'La contraseña nueva debe ser distinta de la actual.';
    if (confirmacion !== contrasenaNueva) errores.confirmacion = 'Las contraseñas no coinciden.';
    return errores;
};

const CambiarContrasenaForm = ({ alCambiar }) => {
    const [form, setForm] = useState(VACIO);
    const [errores, setErrores] = useState({});
    const [error, setError] = useState('');
    const [listo, setListo] = useState(false);
    const [guardando, setGuardando] = useState(false);
    const seccionRef = useRef(null);
    const { hash, key } = useLocation();

    // El menú de usuario enlaza a #cambiar-contrasena. El formulario aparece después de cargar
    // los datos de la página, así que el navegador no puede desplazarse solo.
    useEffect(() => {
        if (hash !== '#cambiar-contrasena') return;
        seccionRef.current?.scrollIntoView({ block: 'center' });
        seccionRef.current?.querySelector('input')?.focus({ preventScroll: true });
    }, [hash, key]);

    const cambiar = (e) => {
        setForm((prev) => ({ ...prev, [e.target.name]: e.target.value }));
        setErrores((prev) => ({ ...prev, [e.target.name]: '' }));
        setListo(false);
    };

    const enviar = async (e) => {
        e.preventDefault();
        const encontrados = validar(form);
        setErrores(encontrados);
        setError('');
        if (Object.keys(encontrados).length) return;
        setGuardando(true);
        try {
            await privacidadService.cambiarContrasena({
                contrasenaActual: form.contrasenaActual, contrasenaNueva: form.contrasenaNueva,
            });
            setForm(VACIO);
            setListo(true);
            alCambiar?.();
        } catch (err) {
            const data = err.response?.data;
            const api = data?.errors ?? {};
            setErrores({
                contrasenaActual: api.ContrasenaActual?.[0] ?? '',
                contrasenaNueva: api.ContrasenaNueva?.[0] ?? '',
            });
            if (err.response?.status === 429) setError('Demasiados intentos. Espera un minuto y vuelve a intentarlo.');
            else if (!api.ContrasenaActual && !api.ContrasenaNueva)
                setError(mensajeError(err, 'No fue posible cambiar la contraseña.'));
        } finally {
            setGuardando(false);
        }
    };

    return (
        <section ref={seccionRef} id="cambiar-contrasena" aria-labelledby="titulo-contrasena" className="rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
            <div className="mb-4 flex items-center gap-2">
                <KeyRound className="h-5 w-5 text-[#287A96]" aria-hidden="true" />
                <h2 id="titulo-contrasena" className="font-bold text-[#0F243E]">Cambiar contraseña</h2>
            </div>
            {listo && (
                <p role="status" className="mb-4 flex items-center gap-2 text-sm text-green-700">
                    <CheckCircle className="h-4 w-4" aria-hidden="true" /> Tu contraseña fue cambiada.
                </p>
            )}
            {error && <p role="alert" className="mb-4 text-sm text-red-700">{error}</p>}
            <form onSubmit={enviar} className="grid gap-4 md:grid-cols-3" noValidate>
                {CAMPOS.map(({ name, label, autoComplete }) => (
                    <div key={name} className="space-y-1">
                        <label htmlFor={`clave-${name}`} className="text-xs font-semibold text-slate-700">{label}</label>
                        <input id={`clave-${name}`} name={name} type="password" autoComplete={autoComplete}
                            value={form[name]} onChange={cambiar} aria-invalid={Boolean(errores[name])}
                            aria-describedby={errores[name] ? `clave-${name}-error` : undefined}
                            className="w-full rounded-xl border border-slate-200 px-4 py-2.5 text-sm outline-none focus:border-[#4198B4]" />
                        {errores[name] && <p id={`clave-${name}-error`} className="text-xs text-red-600">{errores[name]}</p>}
                    </div>
                ))}
                <div className="md:col-span-3">
                    <button type="submit" disabled={guardando}
                        className="inline-flex items-center gap-2 rounded-xl bg-[#4198B4] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">
                        {guardando && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />}
                        Cambiar contraseña
                    </button>
                </div>
            </form>
        </section>
    );
};

export default CambiarContrasenaForm;
