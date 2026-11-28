import { useEffect, useState } from 'react';
import { privacidadService } from '../services/api';

export default function usePoliticaPrivacidad() {
    const [politica, setPolitica] = useState(null);
    const [cargandoPolitica, setCargandoPolitica] = useState(true);
    const [errorPolitica, setErrorPolitica] = useState('');

    useEffect(() => {
        let activo = true;

        privacidadService.getDeclaraciones()
            .then(({ data }) => {
                if (activo) setPolitica(data);
            })
            .catch(() => {
                if (activo) {
                    setErrorPolitica('No se pudo cargar la política de privacidad. Intenta nuevamente más tarde.');
                }
            })
            .finally(() => {
                if (activo) setCargandoPolitica(false);
            });

        return () => {
            activo = false;
        };
    }, []);

    return { politica, cargandoPolitica, errorPolitica };
}
