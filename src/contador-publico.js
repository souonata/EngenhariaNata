export const CONTADOR_PUBLICO = 'https://contador.engnata.eu/publico';

export function lerContagemPublica(dados) {
    if (!dados || typeof dados !== 'object') return null;
    const unicos = Number(dados.unicos);
    const totais = Number(dados.totais);
    if (!Number.isFinite(unicos) || !Number.isFinite(totais) || unicos < 0 || totais < 0) {
        return null;
    }
    return { unicos: Math.floor(unicos), totais: Math.floor(totais) };
}
