// =============================================
// PROVIEMPLEA - NUEVO COMPROBANTE TRAS RECHAZO
// archivo: src/pages/auth/NuevoComprobante.jsx
// descripción: Un vecino cuya cuenta rechazó la OMIL no puede iniciar
// sesión; aquí adjunta un comprobante de residencia nuevo con su correo
// y contraseña (POST /api/vecinos/comprobante). La cuenta vuelve a
// "Pendiente" y la OMIL la revisa otra vez.
// =============================================

import { useState } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { authService } from '../../services/api';
import { validarCorreo, validarRequerido } from '../../utils/validators';
import { AlertCircle, ArrowLeft, CheckCircle, Loader2 } from 'lucide-react';

const campo = 'w-full px-4 py-3 rounded-xl border border-slate-200 text-sm outline-none focus:border-[#4198B4]';

const NuevoComprobante = () => {
    const { state } = useLocation();
    const [correo, setCorreo] = useState(state?.correo ?? '');
    const [password, setPassword] = useState('');
    const [archivo, setArchivo] = useState(null);
    const [error, setError] = useState('');
    const [loading, setLoading] = useState(false);
    const [listo, setListo] = useState(false);

    const enviar = async (e) => {
        e.preventDefault();
        const falta = validarCorreo(correo) || validarRequerido(password, 'La contraseña')
            || (!archivo && 'Adjunta tu comprobante de residencia (PDF, PNG o JPG, hasta 5 MB).');
        if (falta) { setError(falta); return; }
        setLoading(true);
        setError('');
        try {
            await authService.subirComprobante({ Email: correo, Password: password, Comprobante: archivo });
            setListo(true);
        } catch (err) {
            const data = err.response?.data;
            setError(Object.values(data?.errors ?? {})[0]?.[0] || data?.detail || 'No fue posible enviar el comprobante.');
        } finally {
            setLoading(false);
        }
    };

    return (
        <div className="min-h-screen flex items-center justify-center bg-[#F8FAFC] p-6">
            <main className="w-full max-w-md space-y-6 bg-white rounded-3xl shadow-xl p-8">
                <Link to="/login" className="inline-flex items-center gap-2 text-sm text-slate-500 hover:text-slate-700">
                    <ArrowLeft className="w-4 h-4" aria-hidden="true" /> Volver al login
                </Link>

                {listo ? (
                    <section role="status" className="text-center space-y-4">
                        <CheckCircle className="w-12 h-12 text-green-500 mx-auto" aria-hidden="true" />
                        <h1 className="text-2xl font-black text-[#0F243E]">Comprobante recibido</h1>
                        <p className="text-sm text-slate-600">
                            La OMIL revisará tu cuenta nuevamente. Mientras tanto puedes iniciar sesión:
                            tu cuenta queda pendiente de validación.
                        </p>
                        <Link to="/login" className="block rounded-xl py-3 text-sm font-bold text-white bg-[#4198B4]">
                            Ir al login
                        </Link>
                    </section>
                ) : (
                    <>
                        <div>
                            <h1 className="text-2xl font-black text-[#0F243E]">Subir nuevo comprobante</h1>
                            <p className="text-slate-500 text-sm mt-1">
                                Si la OMIL rechazó tu cuenta, adjunta un comprobante de residencia actualizado.
                                Te identificas con el correo y la contraseña de tu cuenta.
                            </p>
                        </div>

                        {error && (
                            <div role="alert" className="flex items-start gap-3 p-4 rounded-xl border bg-red-50 border-red-200">
                                <AlertCircle className="w-5 h-5 text-red-500 shrink-0 mt-0.5" aria-hidden="true" />
                                <p className="text-sm text-red-700">{error}</p>
                            </div>
                        )}

                        <form onSubmit={enviar} className="space-y-4" noValidate>
                            <div className="space-y-1.5">
                                <label htmlFor="correo" className="text-sm font-semibold text-slate-700">Correo electrónico</label>
                                <input id="correo" type="email" autoComplete="email" value={correo}
                                    onChange={(e) => setCorreo(e.target.value)} className={campo} />
                            </div>
                            <div className="space-y-1.5">
                                <label htmlFor="password" className="text-sm font-semibold text-slate-700">Contraseña</label>
                                <input id="password" type="password" autoComplete="current-password" value={password}
                                    onChange={(e) => setPassword(e.target.value)} className={campo} />
                            </div>
                            <div className="space-y-1.5">
                                <label htmlFor="comprobante" className="text-sm font-semibold text-slate-700">
                                    Comprobante de residencia (PDF, PNG o JPG, hasta 5 MB)
                                </label>
                                <input id="comprobante" type="file" accept=".pdf,.png,.jpg,.jpeg"
                                    onChange={(e) => setArchivo(e.target.files?.[0] || null)} className="text-sm w-full min-w-0" />
                            </div>
                            <button type="submit" disabled={loading}
                                className="w-full py-3 rounded-xl text-white font-bold text-sm bg-[#4198B4]
                                    flex items-center justify-center gap-2 disabled:opacity-60">
                                {loading && <Loader2 className="w-4 h-4 animate-spin" aria-hidden="true" />}
                                Enviar comprobante
                            </button>
                        </form>
                    </>
                )}
            </main>
        </div>
    );
};

export default NuevoComprobante;
