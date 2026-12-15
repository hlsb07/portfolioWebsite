(() => {
  'use strict';
  const base = new URL('.', document.currentScript.src);
  window.PortfolioApi = async (path, options = {}) => {
    const response = await fetch(new URL(`api/${path}`, base), {
      ...options, credentials: 'same-origin', cache: 'no-store',
      headers: { 'Content-Type': 'application/json', 'X-Portfolio-Request': '1', ...options.headers }
    });
    if (!response.ok) throw Object.assign(new Error('Anfrage fehlgeschlagen'), { status: response.status });
    return response.status === 204 ? null : response.json();
  };
})();
