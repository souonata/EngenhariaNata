/**
 * Envia um hit ao contador do homelab.
 * Falha de rede não interrompe a página.
 */
(function () {
    'use strict';

    var hit = 'https://contador.engnata.eu/hit';
    window.engnataContadorHit = fetch(hit, {
        method: 'POST',
        cache: 'no-store',
        mode: 'cors',
        credentials: 'omit'
    }).catch(function () {
        return null;
    });
})();
