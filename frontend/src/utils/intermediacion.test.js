import { describe, expect, it } from 'vitest';
import { ESTADOS_SUGERIDOS, esEstadoFinalIntermediacion, resumenSolicitudesVecino } from './intermediacion';

describe('transiciones de intermediación OMIL', () => {
    it('solo ofrece transiciones admitidas por el backend', () => {
        expect(ESTADOS_SUGERIDOS.NuevaSolicitud).toEqual(['EnGestion', 'CerradoSinColocacion']);
        expect(ESTADOS_SUGERIDOS.EnGestion).toEqual(['DerivadoEmpresa', 'CerradoSinColocacion']);
        expect(ESTADOS_SUGERIDOS.DerivadoEmpresa).toEqual(['Colocado', 'CerradoSinColocacion']);
    });

    it('no permite continuar un caso finalizado', () => {
        expect(esEstadoFinalIntermediacion('Colocado')).toBe(true);
        expect(esEstadoFinalIntermediacion('CerradoSinColocacion')).toBe(true);
        expect(ESTADOS_SUGERIDOS.Colocado).toEqual([]);
        expect(ESTADOS_SUGERIDOS.CerradoSinColocacion).toEqual([]);
    });
});

describe('indicadores del panel del vecino', () => {
    it('cuenta empresas distintas, procesos activos, derivadas y total', () => {
        const solicitudes = [
            { razonSocialEmpresa: 'Andes SpA', estado: 'EnGestion', procesoActivo: true },
            { razonSocialEmpresa: 'Andes SpA', estado: 'CerradoSinColocacion', procesoActivo: false },
            { razonSocialEmpresa: 'Aromos Ltda', estado: 'DerivadoEmpresa', procesoActivo: true },
        ];
        expect(resumenSolicitudesVecino(solicitudes))
            .toEqual({ empresasInteresadas: 2, procesosActivos: 2, derivadas: 1, total: 3 });
    });

    it('sin solicitudes todo es cero', () => {
        expect(resumenSolicitudesVecino([])).toEqual({ empresasInteresadas: 0, procesosActivos: 0, derivadas: 0, total: 0 });
    });
});
