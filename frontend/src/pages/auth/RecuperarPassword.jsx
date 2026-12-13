// =============================================
// PROVIEMPLEA - RECUPERAR CONTRASEÑA
// archivo: src/pages/auth/RecuperarPassword.jsx
// descripción: Informa que aún no hay recuperación
// automática y entrega los canales de la OMIL.
// =============================================

import { Link } from 'react-router-dom';
import { CONTACTO_OMIL } from '../../constants/contacto';
import { ArrowLeft, Info, Mail, MapPin, Phone } from 'lucide-react';

const CANALES = [
    { icon: Mail, etiqueta: 'Correo', texto: CONTACTO_OMIL.correo, href: `mailto:${CONTACTO_OMIL.correo}` },
    { icon: Phone, etiqueta: 'Teléfono', texto: CONTACTO_OMIL.telefono, href: `tel:${CONTACTO_OMIL.telefono.replaceAll(' ', '')}` },
    { icon: MapPin, etiqueta: 'Dirección', texto: CONTACTO_OMIL.direccion },
];

const RecuperarPassword = () => {
    return (
        <div className="min-h-screen flex bg-[#F8FAFC]">
            <div className="hidden lg:flex flex-col justify-between w-1/2 p-12"
                style={{ backgroundColor: '#0F243E' }}>
                <div>
                    <img src="/images/logo-proviemplea.png" alt="ProviEmplea"
                        className="h-14 w-auto" style={{ mixBlendMode: 'screen' }} />
                </div>
                <div className="space-y-4">
                    <h2 className="text-4xl font-black text-white leading-tight">
                        Recupera el acceso a tu cuenta de{' '}
                        <span style={{ color: '#4198B4' }}>ProviEmplea</span>
                    </h2>
                    <p className="text-slate-300 leading-relaxed">
                        El equipo de la OMIL de Providencia te orientará para volver
                        a ingresar.
                    </p>
                </div>
                <div>
                    <img src="/images/logo-providencia.png" alt="Municipalidad de Providencia"
                        className="h-16 w-auto opacity-60" style={{ mixBlendMode: 'screen' }} />
                </div>
            </div>

            <div className="flex-1 flex items-center justify-center p-6 lg:p-12">
                <div className="w-full max-w-md space-y-6">
                    <Link to="/login"
                        className="inline-flex items-center gap-2 text-sm text-slate-500 hover:text-slate-700 transition-colors">
                        <ArrowLeft className="w-4 h-4" /> Volver al login
                    </Link>

                    <div>
                        <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>
                            Recuperar contraseña
                        </h1>
                        <p className="text-slate-500 text-sm mt-1">
                            ¿Olvidaste tu clave? La OMIL puede orientarte.
                        </p>
                    </div>

                    <div className="flex gap-3 rounded-xl border border-sky-200 bg-sky-50 p-4 text-sm text-slate-700">
                        <Info className="h-5 w-5 shrink-0 text-[#287A96]" aria-hidden="true" />
                        <p>
                            La recuperación en línea todavía no está disponible. Comunícate con la OMIL de
                            Providencia para recibir orientación. No envíes tu contraseña por correo ni por teléfono.
                        </p>
                    </div>

                    <ul className="space-y-3">
                        {CANALES.map(({ icon: Icon, etiqueta, texto, href }) => (
                            <li key={etiqueta} className="flex items-center gap-3 rounded-xl border border-slate-200 bg-white p-4">
                                <Icon className="h-5 w-5 shrink-0 text-[#287A96]" aria-hidden="true" />
                                <div>
                                    <p className="text-xs text-slate-500">{etiqueta}</p>
                                    {href
                                        ? <a href={href} className="text-sm font-semibold text-[#287A96] hover:underline">{texto}</a>
                                        : <p className="text-sm font-semibold text-slate-700">{texto}</p>}
                                </div>
                            </li>
                        ))}
                    </ul>

                    <p className="text-sm text-slate-500">
                        Si recuerdas tu contraseña y quieres cambiarla, ingresa y elige «Cambiar contraseña» en el menú de tu cuenta.
                    </p>

                    <p className="text-center text-xs text-slate-400">
                        © {new Date().getFullYear()} Municipalidad de Providencia — ProviEmplea
                    </p>
                </div>
            </div>
        </div>
    );
};

export default RecuperarPassword;
