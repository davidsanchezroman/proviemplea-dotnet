// =============================================
// PROVIEMPLEA - EXPORTACIÓN ADMIN
// archivo: src/pages/admin/Exportacion.jsx
// descripción: Descarga del reporte Excel de
// gestión de la OMIL (T-10), sin datos personales.
// =============================================

import { useState } from 'react';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { adminService } from '../../services/api';
import { Download, FileSpreadsheet, Loader2 } from 'lucide-react';

const hojas = [
    ['Resumen', 'Las mismas cifras del panel de estadísticas para el rango elegido.'],
    ['Solicitudes', 'Código del talento, empresa, estado, etapa y fechas de cada solicitud del rango.'],
    ['Empresas', 'Razón social, RUT, estado de validación y fecha de registro.'],
    ['Talentos', 'Código, carrera, nivel educacional y años de experiencia de los talentos en la vitrina.'],
];

// Con responseType 'blob' el error también llega como Blob: se lee su texto para mostrar el detalle.
const mensajeDeError = async (e) => {
    try {
        const cuerpo = JSON.parse(await e.response.data.text());
        return Object.values(cuerpo.errors ?? {}).flat()[0] ?? cuerpo.title;
    } catch {
        return null;
    }
};

const Exportacion = () => {
    const [desde, setDesde] = useState('');
    const [hasta, setHasta] = useState('');
    const [descargando, setDescargando] = useState(false);
    const [error, setError] = useState('');
    const rangoInvalido = Boolean(desde && hasta && desde > hasta);

    const descargar = async () => {
        setDescargando(true);
        setError('');
        try {
            const res = await adminService.descargarReporteExcel({ desde, hasta });
            const url = window.URL.createObjectURL(res.data);
            const enlace = document.createElement('a');
            enlace.href = url;
            // El nombre se arma aquí: CORS no expone Content-Disposition entre orígenes.
            enlace.download = `proviemplea-reporte_${desde || 'inicio'}_${hasta || 'hoy'}.xlsx`;
            document.body.appendChild(enlace);
            enlace.click();
            enlace.remove();
            setTimeout(() => window.URL.revokeObjectURL(url), 0);
        } catch (e) {
            setError((await mensajeDeError(e)) || 'No se pudo generar el reporte. Intenta nuevamente.');
        } finally {
            setDescargando(false);
        }
    };

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 max-lg:min-w-0 max-lg:pb-20 space-y-6">

                        <div>
                            <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>
                                Exportación de reportes
                            </h1>
                            <p className="text-slate-500 text-sm mt-1">
                                Reporte Excel de gestión, sin nombres, RUN, correos ni teléfonos de vecinos.
                            </p>
                        </div>

                        <section aria-label="Reporte Excel" className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6 space-y-5">
                            <div className="flex items-start gap-4">
                                <div className="w-12 h-12 rounded-xl flex items-center justify-center shrink-0 bg-[#22C55E15]">
                                    <FileSpreadsheet className="w-6 h-6 text-[#22C55E]" aria-hidden="true" />
                                </div>
                                <div>
                                    <h2 className="font-bold text-sm" style={{ color: '#0F243E' }}>Reporte de gestión (Excel)</h2>
                                    <ul className="mt-2 space-y-1 text-xs text-slate-500">
                                        {hojas.map(([nombre, desc]) => (
                                            <li key={nombre}><span className="font-semibold text-slate-700">{nombre}:</span> {desc}</li>
                                        ))}
                                    </ul>
                                </div>
                            </div>

                            <div className="flex flex-wrap items-end gap-3">
                                <label className="text-xs font-semibold text-slate-600">
                                    Desde
                                    <input type="date" value={desde} max={hasta || undefined} onChange={e => setDesde(e.target.value)}
                                        className="mt-1 block rounded-lg border border-slate-200 px-2 py-1.5 text-sm" />
                                </label>
                                <label className="text-xs font-semibold text-slate-600">
                                    Hasta
                                    <input type="date" value={hasta} min={desde || undefined} onChange={e => setHasta(e.target.value)}
                                        className="mt-1 block rounded-lg border border-slate-200 px-2 py-1.5 text-sm" />
                                </label>
                                <button type="button" onClick={descargar} disabled={descargando || rangoInvalido} aria-busy={descargando}
                                    className="inline-flex items-center gap-1.5 rounded-xl bg-[#287A96] px-4 py-2 text-xs font-bold text-white disabled:opacity-60">
                                    {descargando
                                        ? <Loader2 className="w-3.5 h-3.5 animate-spin" aria-hidden="true" />
                                        : <Download className="w-3.5 h-3.5" aria-hidden="true" />}
                                    {descargando ? 'Generando…' : 'Descargar Excel'}
                                </button>
                            </div>
                            <p className="text-xs text-slate-400">
                                El rango acota las solicitudes por su fecha de creación; sin fechas se incluye todo el período.
                                La cifra Ley 21.015 siempre es del período completo y se oculta si está entre 1 y 4.
                                Cada descarga queda registrada en la auditoría.
                            </p>
                            {(error || rangoInvalido) && (
                                <p role="alert" className="text-sm text-red-600">
                                    {rangoInvalido ? 'La fecha inicial no puede ser posterior a la final.' : error}
                                </p>
                            )}
                        </section>

                    </main>
                </div>
            </div>
        </div>
    );
};

export default Exportacion;
