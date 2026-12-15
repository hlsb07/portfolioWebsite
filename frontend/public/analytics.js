(() => {
  'use strict';
  const sectionKeys = ['hero', 'ueber-mich', 'statements', 'projekte', 'lebenslauf', 'abschluss', 'kontakt'];
  let run = null;
  let generation = 0;
  let pending = false;
  const clock = () => performance.now();
  function sample() {
    if (!run) return;
    const now = clock();
    const delta = Math.min(now - run.tick, 2000);
    run.tick = now;
    if (document.hidden) return;
    run.activeMs += Math.max(0, delta);
    const height = document.documentElement.scrollHeight - window.innerHeight;
    const depth = height <= 0 ? 100 : Math.min(100, Math.max(0, Math.round(100 * window.scrollY / height)));
    run.maxScroll = Math.max(run.maxScroll, depth);
    const section = sectionKeys.map(key => document.getElementById(key)).filter(Boolean)
      .find(el => { const r = el.getBoundingClientRect(); return r.top <= window.innerHeight / 2 && r.bottom > window.innerHeight / 2; });
    if (section) run.sections[section.id] = (run.sections[section.id] || 0) + Math.max(0, delta);
  }
  async function flush(keepalive = false) {
    if (!run || pending || !run.ready || (document.hidden && !keepalive) || ConsentManager.hasConsent() !== 'accepted') return;
    sample();
    const current = run;
    const snapshot = { id: current.id, sequence: ++current.sequence, activeMs: Math.floor(current.activeMs), maxScroll: current.maxScroll,
      sections: Object.fromEntries(Object.entries(current.sections).map(([key, value]) => [key, Math.floor(value)])) };
    pending = true;
    try { await PortfolioApi('analytics/batch', { method: 'POST', keepalive, body: JSON.stringify({ items: [snapshot] }) }); }
    catch (error) {
      if (run === current && error.status === 403) { stop(); if (ConsentManager.hasConsent() === 'accepted' && !document.hidden) start(); }
    } finally { pending = false; }
  }
  function stop() {
    ++generation;
    if (run) { clearInterval(run.timer); clearInterval(run.flushTimer); }
    run = null;
  }
  async function start() {
    if (run || ConsentManager.hasConsent() !== 'accepted' || typeof crypto.randomUUID !== 'function') return;
    const currentGeneration = ++generation;
    const current = { id: crypto.randomUUID(), sequence: 0, activeMs: 0, maxScroll: 0, sections: {}, tick: clock(), ready: false };
    run = current;
    try {
      await PortfolioApi('analytics/session', { method: 'POST', body: JSON.stringify({ device: window.innerWidth < 768 ? 'mobile' : 'desktop' }) });
      if (currentGeneration !== generation) return;
      await PortfolioApi('analytics/views', { method: 'POST', body: JSON.stringify({ id: current.id, page: 'portfolio' }) });
      if (currentGeneration !== generation) return;
      current.ready = true; current.tick = clock();
      current.timer = setInterval(sample, 1000);
      current.flushTimer = setInterval(() => flush(), 15000);
    } catch { if (run === current) stop(); }
  }
  window.addEventListener('portfolio-consent', e => e.detail === 'accepted' ? start() : stop());
  document.addEventListener('visibilitychange', () => {
    if (!run) { if (!document.hidden && ConsentManager.hasConsent() === 'accepted') start(); return; }
    // Last sample was at most one second ago; hidden time is never added.
    run.tick = clock();
    if (document.hidden) flush(true);
  });
  window.addEventListener('pagehide', () => { flush(true); stop(); });
})();
