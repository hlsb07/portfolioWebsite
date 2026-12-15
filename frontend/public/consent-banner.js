(() => {
  'use strict';
  let state = 'undecided';
  let generation = 0;
  const channel = typeof BroadcastChannel === 'function' ? new BroadcastChannel('portfolio-privacy-v2') : null;
  const banner = () => document.getElementById('consent-banner');
  const notify = () => window.dispatchEvent(new CustomEvent('portfolio-consent', { detail: state }));
  function display(value) {
    state = value;
    if (banner()) banner().hidden = value !== 'undecided';
    notify();
  }
  async function refresh() {
    const current = ++generation;
    try { const result = await PortfolioApi('privacy/state'); if (current === generation) display(result.state); }
    catch { if (current === generation) display('undecided'); }
  }
  async function choose(accepted) {
    ++generation;
    // Stop immediately, even when the network is unavailable during revocation.
    display('undecided');
    channel?.postMessage('stop');
    const buttons = banner()?.querySelectorAll('button') || [];
    buttons.forEach(b => b.disabled = true);
    try {
      const result = await PortfolioApi('privacy/consent', { method: 'POST', body: JSON.stringify({ accepted }) });
      display(result.state);
      channel?.postMessage('refresh');
      document.getElementById('privacy-status').textContent = accepted ? 'Analyse aktiviert.' : 'Analyse deaktiviert.';
    } catch {
      document.getElementById('privacy-status').textContent = 'Die Entscheidung konnte nicht gespeichert werden. Die Analyse bleibt in diesem Tab gestoppt. Bitte erneut versuchen.';
    } finally { buttons.forEach(b => b.disabled = false); }
  }
  window.ConsentManager = { hasConsent: () => state, refresh };
  function init() {
    document.getElementById('consent-accept')?.addEventListener('click', () => choose(true));
    document.getElementById('consent-reject')?.addEventListener('click', () => choose(false));
    document.getElementById('privacy-settings')?.addEventListener('click', () => {
      banner().hidden = false;
      document.getElementById('consent-reject').focus();
    });
    refresh();
  }
  channel?.addEventListener('message', e => {
    display('undecided');
    if (e.data === 'refresh') refresh();
  });
  window.addEventListener('pageshow', e => { if (e.persisted) refresh(); });
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init, { once: true }); else init();
})();
