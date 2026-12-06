// =============================================
// PROVIEMPLEA - AVISO DE CONTRATACIÓN
// archivo: src/components/talento/AvisoColocado.jsx
// descripción: Si la OMIL registró la contratación del vecino, su perfil
// sale de la vitrina. Este aviso lo explica y le permite volver a
// publicarlo (PATCH /api/vecinos/me/perfil/disponibilidad).
// No muestra nada si el perfil está disponible o aún no existe.
// ponytail: consulta el perfil por su cuenta (en Mi Perfil se repite ese GET) para servir
// igual en el panel, que no lo carga; pasarlo por prop si el perfil pasa a un contexto.
// =============================================

import { useState, useEffect } from 'react';
import { Briefcase, Loader2 } from 'lucide-react';
import { talentoService } from '../../services/api';
import { formatearFecha } from '../../utils/formatters';

const AvisoColocado = () => {
    const [fechaContratacion, setFechaContratacion] = useState(null);
    const [publicando, setPublicando] = useState(false);
    const [error, setError] = useState('');

    useEffect(() => {
        let activo = true;
        talentoService.getPerfil()
            .then((res) => { if (activo) setFechaContratacion(res.data?.fechaContratacionUtc ?? null); })
            .catch(() => { /* sin perfil (404) o error: la página ya informa lo suyo */ });
        return () => { activo = false; };
    }, []);

    const volverAPublicar = async () => {
        setPublicando(true);
        setError('');
        try {
            const res = await talentoService.cambiarDisponibilidad(true);
            setFechaContratacion(res.data?.fechaContratacionUtc ?? null);
        } catch (err) {
            setError(err.response?.data?.detail || 'No fue posible volver a publicar tu perfil.');
        } finally {
            setPublicando(false);
        }
    };

    if (!fechaContratacion) return null;

    return (
        <section role="status" aria-labelledby="aviso-colocado-titulo"
            className="bg-blue-50 border border-blue-200 rounded-2xl p-5 flex items-start gap-4">
            <div className="w-10 h-10 bg-blue-100 rounded-xl flex items-center justify-center shrink-0">
                <Briefcase className="w-5 h-5 text-blue-700" aria-hidden="true" />
            </div>
            <div className="flex-1">
                <p id="aviso-colocado-titulo" className="font-bold text-blue-900 text-sm">
                    Registramos tu contratación el {formatearFecha(fechaContratacion)}
                </p>
                <p className="text-blue-800 text-xs mt-1">
                    Tu perfil no aparece en la vitrina de empresas. Si vuelves a buscar empleo, puedes publicarlo de nuevo.
                </p>
                {error && <p role="alert" className="text-red-700 text-xs mt-2">{error}</p>}
            </div>
            <button type="button" onClick={volverAPublicar} disabled={publicando}
                className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl text-white text-xs font-bold
                    shrink-0 disabled:opacity-60" style={{ backgroundColor: '#4198B4' }}>
                {publicando && <Loader2 className="w-3.5 h-3.5 animate-spin" aria-hidden="true" />}
                Volver a publicar mi perfil
            </button>
        </section>
    );
};

export default AvisoColocado;
