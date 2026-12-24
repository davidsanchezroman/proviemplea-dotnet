import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { Link } from 'react-router-dom';
import { FileText, Info } from 'lucide-react';

const CargaArchivos = () => (
    <div className="min-h-screen bg-[#F8FAFC]">
        <Navbar />
        <div className="max-w-7xl mx-auto px-4 py-8 sm:px-6 lg:px-8">
            <div className="flex gap-8">
                <Sidebar />
                <main className="flex-1 max-lg:min-w-0 max-lg:pb-20 space-y-6">
                    <header>
                        <h1 className="text-2xl font-black text-[#0F243E]">Documentación</h1>
                        <p className="mt-1 text-sm text-slate-500">
                            Consulta qué documentos requiere actualmente tu cuenta.
                        </p>
                    </header>

                    <section className="flex items-start gap-4 rounded-2xl border border-blue-100 bg-blue-50 p-5">
                        <Info className="mt-0.5 h-5 w-5 shrink-0 text-blue-600" />
                        <div>
                            <h2 className="text-sm font-bold text-blue-900">No se carga el CV original</h2>
                            <p className="mt-1 text-sm leading-6 text-blue-800">
                                En esta etapa, la plataforma no recibe ni analiza archivos de currículum.
                                Tu CV ciego se construye con los datos que ingresas en el perfil y sus antecedentes.
                            </p>
                            <Link to="/talento/completar-perfil" className="mt-3 inline-block text-sm font-bold text-blue-900 underline">
                                Completar mi perfil laboral
                            </Link>
                        </div>
                    </section>

                    <section className="flex items-start gap-4 rounded-2xl border border-slate-100 bg-white p-6 shadow-sm">
                        <FileText className="mt-0.5 h-5 w-5 shrink-0 text-[#4198B4]" />
                        <div>
                            <h2 className="text-sm font-bold text-[#0F243E]">Comprobante de residencia</h2>
                            <p className="mt-1 text-sm leading-6 text-slate-600">
                                Este documento se adjunta al registrar la cuenta. Si la OMIL rechaza tu cuenta, puedes adjuntar uno nuevo desde el inicio de sesión (opción "Subir nuevo comprobante") o acudir a la OMIL.
                            </p>
                        </div>
                    </section>
                </main>
            </div>
        </div>
    </div>
);

export default CargaArchivos;
