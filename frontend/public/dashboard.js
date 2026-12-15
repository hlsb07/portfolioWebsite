(() => {
  'use strict';
  const get = id => document.getElementById(id);
  let csrf;
  async function token() { csrf = (await PortfolioApi('admin/csrf')).token; }
  function loggedOut(message) { get('dashboard').hidden = true; get('login').hidden = false; get('metrics').replaceChildren(); get('trend').replaceChildren(); get('sections').replaceChildren(); get('devices').replaceChildren(); get('status').textContent = message; }
  async function load() {
    try {
      const data = await PortfolioApi(`admin/stats?period=${encodeURIComponent(get('period').value)}`);
      if (location.pathname.endsWith('/login.html')) { location.replace('dashboard.html'); return; }
      get('login').hidden = true; get('dashboard').hidden = false; get('status').textContent = 'Statistik geladen.'; get('scope').textContent = data.scope;
      get('metrics').replaceChildren();
      for (const [label, value] of [['Seitenansichten', data.views], ['Sitzungen', data.sessions], ['Aktive Zeit je Seitenansicht', `${data.averageActiveSeconds.toFixed(1)} Sekunden`], ['Maximale Scrolltiefe im Mittel', `${data.averageMaxScroll.toFixed(1)} %`], ['Engagement je Seitenansicht', `${data.engagementRate.toFixed(1)} %`]]) {
        const dt = document.createElement('dt'); dt.textContent = label; const dd = document.createElement('dd'); dd.textContent = value; get('metrics').append(dt,dd);
      }
      get('trend').replaceChildren();
      for (const day of data.trend) { const row = document.createElement('tr'); for (const value of [day.day, day.views, day.sessions]) { const cell = document.createElement('td'); cell.textContent = value; row.append(cell); } get('trend').append(row); }
      get('devices').replaceChildren();
      for (const device of data.devices || []) { const item = document.createElement('li'); item.textContent = `${device.device}: ${device.sessions} Sitzungen`; get('devices').append(item); }
      get('sections').replaceChildren();
      for (const section of data.sections) { const item = document.createElement('li'); item.textContent = `${section.section}: ${section.activeSeconds.toFixed(0)} aktive Sekunden`; get('sections').append(item); }
    } catch (e) { if (e.status === 401 || e.status === 403) loggedOut('Bitte erneut anmelden.'); else get('status').textContent = 'Statistik derzeit nicht verfügbar.'; }
  }
  get('login').addEventListener('submit', async e => {
    e.preventDefault(); const button = e.submitter; button.disabled = true;
    try { await token(); await PortfolioApi('admin/login', { method:'POST', headers:{'X-CSRF-TOKEN':csrf}, body:JSON.stringify({password:get('password').value,code:get('code').value}) }); get('password').value=''; get('code').value=''; await token(); await load(); }
    catch { get('status').textContent='Anmeldung fehlgeschlagen. Zugangsdaten prüfen oder später erneut versuchen.'; }
    finally { get('password').value=''; get('code').value=''; button.disabled=false; }
  });
  get('logout').addEventListener('click', async () => { try { await PortfolioApi('admin/logout', {method:'POST',headers:{'X-CSRF-TOKEN':csrf},body:'{}'}); await token(); loggedOut('Abgemeldet.'); } catch { get('status').textContent='Abmeldung fehlgeschlagen. Bitte erneut versuchen.'; } });
  get('period').addEventListener('change', load); get('refresh').addEventListener('click', load);
  token().then(load).catch(() => loggedOut('Anmeldung derzeit nicht verfügbar.'));
})();
