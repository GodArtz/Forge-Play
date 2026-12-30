// Impede publicar uma versão que ainda não aparece nas Novidades da página, nos dois idiomas. Uso: node tools/novidades.js
const fs = require('fs'), path = require('path'), root = path.join(__dirname, '..');
const version = JSON.parse(fs.readFileSync(path.join(root, 'Packages', 'com.godartz.forge-play', 'package.json'), 'utf8')).version;
const page = fs.readFileSync(path.join(root, 'Website', 'index.html'), 'utf8');
const first = /<ol class="news">\s*<li>([\s\S]*?)<\/li>/.exec(page)?.[1] ?? '', shown = /<b>([^<]*)<\/b>/.exec(first)?.[1];
const stop = why => { console.error(`::error::${why}`); process.exit(1); };
if (shown !== version) stop(`A versão é ${version}, mas a primeira das Novidades da página é ${shown ?? 'nenhuma'}. Atualize Website/index.html.`);
for (const part of ['h3', 'p']) for (const lang of ['en', 'pt'])
  if (!new RegExp(`<${part}>(?:(?!</${part}>)[\\s\\S])*<span lang="${lang}">[^<]+</span>`).test(first)) stop(`Novidades da ${version}: falta o texto em ${lang} (${part}).`);
console.log(`Novidades em dia: ${version}.`);
