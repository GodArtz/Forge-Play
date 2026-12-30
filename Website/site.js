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
const calm = matchMedia('(prefers-reduced-motion: reduce)');
const fetchAll = box => all('img', box).forEach(i => i.loading = 'eager');
all('.tabs').forEach(tabs => {
  const screen = tabs.closest('.demo,.pair,.sky').querySelector('.screen'), pics = all(':scope>:is(img,video)', screen), keys = all('button', tabs);
  let want = 0, seen = false;
  pics.forEach((p, i) => { p.hidden = false; p.classList.toggle('on', !i); });
  screen.classList.add('swap');
  // Vídeos: só toca o que está na tela, e quem desliga animações vê a capa até apertar o botão.
  const halt = pics.some(p => p.play) && screen.appendChild(document.createElement('button'));
  let held = calm.matches;
  // Com as animações desligadas a capa mostra o momento principal, e não o avatar ainda parado.
  if (held) pics.forEach(p => { if (!p.dataset.still) return; if (p.poster) p.poster = p.dataset.still; else p.dataset.poster = p.dataset.still; });
  const run = () => {
    pics.forEach(p => { if (p.play) p.classList.contains('on') && seen && !held ? p.play().catch(() => { }) : p.pause(); });
    if (!halt) return;
    halt.hidden = !pics[want].play;
    halt.setAttribute('aria-pressed', held);
  };
  if (halt) {
    Object.assign(halt, { type: 'button', className: 'halt', onclick: () => { held = !held; run(); } });
    halt.setAttribute('aria-label', 'Pause');
    halt.dataset.pt = 'Pausar';
    new IntersectionObserver(got => { seen = got.at(-1).isIntersecting; run(); }, { threshold: .2 }).observe(screen);
  }
  // A capa de um vídeo é o primeiro quadro dele: basta ela para trocar, e o filme começa por cima sem salto.
  const ready = p => { if (!p.play) { p.loading = 'eager'; return p.decode(); } p.poster ||= p.dataset.poster; const i = new Image(); i.src = p.poster; return i.decode(); };
  // Climas: a câmera é a mesma em todos, então o novo continua do ponto em que o anterior estava.
  const sync = 'sync' in screen.dataset, follow = p => new Promise(done => { p.addEventListener('seeked', done, { once: true }); setTimeout(done, 400); p.currentTime = pics.find(o => o.classList.contains('on')).currentTime; });
  if (sync && !navigator.connection?.saveData) pics[0].addEventListener('playing', () => pics.forEach(p => p.preload = 'auto'), { once: true });
  near(screen, () => { fetchAll(screen); pics.forEach(p => { if (p.play) ready(p).catch(() => { }); }); });
  const go = async n => {
    want = n;
    keys.forEach((k, i) => k.setAttribute('aria-pressed', i === n));
    const along = sync && pics[n].readyState > 1 && !pics[n].classList.contains('on');
    try { await (along ? follow(pics[n]) : ready(pics[n])); } catch { }
    if (want !== n || pics[n].classList.contains('on')) return;
    screen.classList.add('moved');
    pics.forEach((p, i) => { p.classList.toggle('was', p.classList.contains('on')); p.classList.toggle('on', i === n); });
    if (pics[n].play && pics[n].readyState && !along) pics[n].currentTime = 0;
    run();
  };
  keys.forEach((k, i) => { k.onclick = () => go(i); k.setAttribute('aria-pressed', !i); });
});

// Faixas de fotos: cada fila é repetida uma vez, para dar a volta sem emenda ----------
const belts = document.querySelector('.belts'), hold = belts.querySelector('.hold');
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
  all('[data-pt]').forEach(i => { const at = i.matches('img') ? 'alt' : 'aria-label'; i.dataset.en ??= i.getAttribute(at); i.setAttribute(at, isPt() ? i.dataset.pt : i.dataset.en); });
  words();
};
all('[data-lang]').forEach(b => b.onclick = () => { speak(b.dataset.lang); try { localStorage.setItem('forge-lang', page.lang); } catch { } });
speak(page.lang);
