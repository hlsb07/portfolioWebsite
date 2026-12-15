import { writeFile } from 'node:fs/promises';

// Run during maintenance/build, never in a visitor's browser.
const response = await fetch('https://api.github.com/users/hlsb07/repos?per_page=100&sort=updated', {
  headers: { Accept: 'application/vnd.github+json', 'X-GitHub-Api-Version': '2022-11-28' },
  signal: AbortSignal.timeout(15000)
});
if (!response.ok) throw new Error(`GitHub returned ${response.status}; existing metadata retained`);
const repos = await response.json();
const projects = repos.filter(r => !r.fork).sort((a, b) => b.stargazers_count - a.stargazers_count || new Date(b.pushed_at) - new Date(a.pushed_at)).slice(0, 3)
  .map(r => ({ name: r.name, url: r.html_url, description: r.description || '', language: r.language || '', stars: r.stargazers_count }));
await writeFile('frontend/public/projects.json', JSON.stringify(projects, null, 2) + '\n');
console.log(`Saved ${projects.length} public project summaries locally`);
