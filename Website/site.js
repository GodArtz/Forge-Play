const $ = id => document.getElementById(id), all = (q, from = document) => [...from.querySelectorAll(q)];
const page = document.documentElement, list = new URL('index.json', location.href).href;
const owner = location.hostname.split('.')[0], here = owner === 'localhost' ? 'GodArtz' : owner;
const repo = `https://github.com/${here}/${location.pathname.split('/')[1] || 'Forge-Play'}`;
const isPt = () => page.lang.startsWith('pt');

// Endereços ------------------------------------------------------------------------
$('url').value = list;
$('url').onclick = () => $('url').select();
$('add').href = 'vcc://vpm/addRepo?url=' + encodeURIComponent(list);
$('copy').onclick = async () => {
  const show = key => all('span[data-was],span[data-ok],span[data-no]', $('copy')).forEach(s => s.hidden = !s.hasAttribute(key));
  try { await navigator.clipboard.writeText(list); show('data-ok'); } catch { $('url').select(); show('data-no'); }
  setTimeout(show, 2000, 'data-was');
};
const pick = () => { const u = document.querySelector('.pick input:checked').value; all('[data-for]').forEach(e => e.hidden = e.dataset.for !== u); };
all('.pick input').forEach(e => e.onchange = pick);
pick();

// Botões que trocam a imagem -------------------------------------------------------
// A imagem anterior fica na tela até a nova estar pronta, para a troca nunca passar pelo preto.
const near = (what, run) => new IntersectionObserver((got, eye) => { if (got.some(g => g.isIntersecting)) { eye.disconnect(); run(); } }, { rootMargin: '1200px' }).observe(what);
const fetchAll = box => all('img', box).forEach(i => i.loading = 'eager');
all('.tabs').forEach(tabs => {
  const screen = tabs.closest('.demo,.pair,.sky').querySelector('.screen'), pics = all('img', screen), keys = all('button', tabs);
  let want = 0;
  pics.forEach((p, i) => { p.hidden = false; p.classList.toggle('on', !i); });
  screen.classList.add('swap');
  near(screen, () => fetchAll(screen));
  const go = async n => {
    want = n;
    keys.forEach((k, i) => k.setAttribute('aria-pressed', i === n));
    pics[n].loading = 'eager';
    try { await pics[n].decode(); } catch { }
    if (want !== n || pics[n].classList.contains('on')) return;
    screen.classList.add('moved');
    pics.forEach((p, i) => { p.classList.toggle('was', p.classList.contains('on')); p.classList.toggle('on', i === n); });
  };
  keys.forEach((k, i) => { k.onclick = () => go(i); k.setAttribute('aria-pressed', !i); });
});

// Faixas de fotos: cada fila é repetida uma vez, para dar a volta sem emenda ----------
const belts = document.querySelector('.belts'), hold = belts.querySelector('.hold'), calm = matchMedia('(prefers-reduced-motion: reduce)');
all('.belt>div', belts).forEach(row => row.append(...[...row.children].map(i => { const c = i.cloneNode(); c.alt = ''; c.removeAttribute('data-pt'); c.setAttribute('aria-hidden', 'true'); return c; })));
const roll = () => { belts.classList.toggle('run', !calm.matches); hold.hidden = calm.matches; };
calm.onchange = roll;
roll();
hold.onclick = () => {
  const held = belts.classList.toggle('held');
  hold.setAttribute('aria-pressed', held);
  hold.querySelector('[data-go]').hidden = held;
  hold.querySelector('[data-stop]').hidden = !held;
};
near(belts, () => fetchAll(belts));
new IntersectionObserver(got => belts.classList.toggle('seen', got.at(-1).isIntersecting)).observe(belts);

// Downloads: o número de agora vem do GitHub; se ele não responder, vale o da última publicação da página.
let by = null;
const words = () => {
  const say = n => n.toLocaleString(isPt() ? 'pt-BR' : 'en'), total = by ? Object.values(by).reduce((a, b) => a + b, 0) : 0;
  all('[data-got]').forEach(e => e.textContent = by && by[e.dataset.got] != null ? say(by[e.dataset.got]) : '-');
  all('[data-fits]').forEach(e => e.textContent = e.dataset.fits === '6' ? (isPt() ? 'Só Unity 6' : 'Unity 6 only') : isPt() ? '2022 e 6' : '2022 and 6');
  all('[data-see]').forEach(e => e.textContent = isPt() ? 'Ver' : 'See');
  $('count').textContent = total ? isPt() ? `${say(total)} ${total === 1 ? 'download' : 'downloads'} até agora.` : `${say(total)} ${total === 1 ? 'download' : 'downloads'} so far.` : '';
};
const count = async () => {
  const read = async (url, turn) => { const r = await fetch(url); if (!r.ok) throw r.status; return turn(await r.json()); };
  const packs = got => Object.fromEntries(got.map(r => [r.tag_name, r.assets.filter(a => /\.(zip|unitypackage)$/.test(a.name)).reduce((n, a) => n + a.download_count, 0)]));
  try { by = await read(repo.replace('github.com', 'api.github.com/repos') + '/releases?per_page=100', packs); }
  catch { try { by = await read('downloads.json', j => j); } catch { } }
  words();
};
fetch('index.json').then(r => { if (!r.ok) throw r.status; return r.json(); }).then(j => {
  const got = Object.values(j.packages['com.godartz.forge-play'].versions).sort((a, b) => b.version.localeCompare(a.version, 'en', { numeric: true }));
  const file = v => v.url.replace(/\.zip$/, '.unitypackage');
  $('ver').textContent = got[0].version;
  $('unity').href = file(got[0]);
  $('all').replaceChildren(...got.map(v => {
    const tr = document.createElement('tr'), td = () => tr.appendChild(document.createElement('td'));
    const link = (text, to) => { const a = td().appendChild(document.createElement('a')); a.textContent = text; a.href = to; return a; };
    td().textContent = v.version;
    td().dataset.fits = parseInt(v.unity) >= 6000 ? '6' : '2022';
    link('.unitypackage', file(v));
    td().dataset.got = v.version;
    link('', `${repo}/releases/tag/${v.version}`).dataset.see = '';
    return tr;
  }));
  words();
}).catch(() => { $('fail').hidden = false; }).finally(count);

// Idioma ---------------------------------------------------------------------------
const speak = lang => {
  page.lang = lang;
  all('[data-lang]').forEach(b => b.setAttribute('aria-pressed', b.dataset.lang === lang));
  all('img[data-pt]').forEach(i => { i.dataset.en ??= i.alt; i.alt = isPt() ? i.dataset.pt : i.dataset.en; });
  words();
};
all('[data-lang]').forEach(b => b.onclick = () => { speak(b.dataset.lang); try { localStorage.setItem('forge-lang', page.lang); } catch { } });
speak(page.lang);
