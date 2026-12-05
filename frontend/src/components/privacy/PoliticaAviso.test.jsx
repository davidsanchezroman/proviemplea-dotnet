// Runtime validation coverage for: provisional privacy notice rendering
import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import PoliticaAviso from './PoliticaAviso';

const politica = {
    esProvisional: true,
    version: 'MUESTRA-1',
    urlPolitica: 'https://privacidad.example.invalid',
    textoConsentimientoDatos: 'Intermediación laboral municipal mediante currículum ciego.',
};

describe('PoliticaAviso', () => {
    it('identifies provisional copy and links the current privacy policy', () => {
        const markup = renderToStaticMarkup(createElement(PoliticaAviso, {
            politica,
            texto: politica.textoConsentimientoDatos,
        }));

        expect(markup).toContain('Aviso de muestra');
        expect(markup).toContain('área jurídica municipal');
        expect(markup).toContain(politica.textoConsentimientoDatos);
        expect(markup).toContain('href="https://privacidad.example.invalid"');
        expect(markup).toContain('Versión MUESTRA-1');
    });

    it('does not label an approved policy as provisional', () => {
        const markup = renderToStaticMarkup(createElement(PoliticaAviso, {
            politica: { ...politica, esProvisional: false },
            texto: politica.textoConsentimientoDatos,
            titulo: 'Autorización diferenciada para inclusión laboral',
        }));

        expect(markup).not.toContain('Aviso de muestra');
        expect(markup).toContain('Revisar política de privacidad');
        expect(markup).toContain('Autorización diferenciada para inclusión laboral');
    });
});
