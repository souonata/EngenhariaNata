import { expect, test } from 'vitest';
import { lerContagemPublica } from './contador-publico.js';

test('leitura publica aceita so unicos e totais', () => {
    expect(lerContagemPublica({ unicos: 2, totais: 5, pais: 'Brasil', cidade: 'Recife' })).toEqual({
        unicos: 2,
        totais: 5
    });
});

test('leitura publica recusa resposta incompleta', () => {
    expect(lerContagemPublica({ unicos: 2 })).toBeNull();
    expect(lerContagemPublica(null)).toBeNull();
});
