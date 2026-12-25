// Junta o package.json de cada versão publicada na lista que o VCC lê. Uso: node tools/lista.js <dono/repositorio> <pasta dos package.json> <pasta da página>
const fs = require('fs'), path = require('path');
const [repo, from, site] = process.argv.slice(2);
const [owner, name] = repo.split('/');
const packages = {};
for (const f of fs.readdirSync(from).filter(f => f.endsWith('.json'))) {
  const p = JSON.parse(fs.readFileSync(path.join(from, f), 'utf8'));
  (packages[p.name] ??= { versions: {} }).versions[p.version] = p;
}
if (!Object.keys(packages).length) throw new Error('Nenhuma versão publicada');
const list = { name: 'GodArtz Forge', id: 'com.godartz.forge.listing', url: `https://${owner.toLowerCase()}.github.io/${name}/index.json`, author: 'GodArtz', packages };
fs.writeFileSync(path.join(site, 'index.json'), JSON.stringify(list, null, 2));
console.log(list.url, Object.values(packages).map(p => Object.keys(p.versions).join(', ')).join(' | '));
