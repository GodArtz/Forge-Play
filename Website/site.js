const $ = id => document.getElementById(id), list = new URL('index.json', location.href).href;
const owner = location.hostname.split('.')[0], repo = `https://github.com/${owner}/${location.pathname.split('/')[1] || 'Forge-Play'}`;
$('url').value = list;
$('url').onclick = () => $('url').select();
$('add').href = 'vcc://vpm/addRepo?url=' + encodeURIComponent(list);
$('repo').href = repo;
$('issue').href = repo + '/issues/new/choose';
$('unity').href = repo + '/releases/latest';
$('lic').href = repo + '/blob/main/LICENSE.md';
$('copy').onclick = async () => {
  try { await navigator.clipboard.writeText(list); $('copy').textContent = 'Copiado'; }
  catch { $('url').select(); $('copy').textContent = 'Use Ctrl+C'; }
  setTimeout(() => $('copy').textContent = 'Copiar', 2000);
};
const pick = () => { const u = document.querySelector('.pick input:checked').value; document.querySelectorAll('.needs [data-for]').forEach(e => e.hidden = e.dataset.for !== u); };
document.querySelectorAll('.pick input').forEach(e => e.onchange = pick);
pick();
// Downloads: o número de agora vem do GitHub; se ele não responder, vale o da última publicação da página.
const count = async () => {
  const read = async (url, turn) => { const r = await fetch(url); if (!r.ok) throw r.status; return turn(await r.json()); };
  const packs = all => Object.fromEntries(all.map(r => [r.tag_name, r.assets.filter(a => /\.(zip|unitypackage)$/.test(a.name)).reduce((n, a) => n + a.download_count, 0)]));
  let by = null;
  try { by = await read(`https://api.github.com/repos/${owner}/${repo.split('/').pop()}/releases?per_page=100`, packs); }
  catch { try { by = await read('downloads.json', j => j); } catch { } }
  const say = n => n.toLocaleString('pt-BR');
  document.querySelectorAll('[data-got]').forEach(e => e.textContent = by && by[e.dataset.got] != null ? say(by[e.dataset.got]) : '-');
  const total = by ? Object.values(by).reduce((a, b) => a + b, 0) : 0;
  $('count').hidden = !total;
  $('count').textContent = `${say(total)} ${total === 1 ? 'download' : 'downloads'} até agora, somando VCC e .unitypackage.`;
};
fetch('index.json').then(r => { if (!r.ok) throw r.status; return r.json(); }).then(j => {
  const all = Object.values(j.packages['com.godartz.forge-play'].versions).sort((a, b) => b.version.localeCompare(a.version, 'en', { numeric: true }));
  const file = v => v.url.replace(/\.zip$/, '.unitypackage');
  $('ver').textContent = all[0].version;
  $('unity').href = file(all[0]);
  $('all').replaceChildren(...all.map(v => {
    const tr = document.createElement('tr');
    const link = (text, to) => { const a = document.createElement('a'); a.textContent = text; a.href = to; const td = document.createElement('td'); td.append(a); return td; };
    const td = document.createElement('td'); td.textContent = v.version;
    const fits = document.createElement('td'); fits.textContent = parseInt(v.unity) >= 6000 ? 'Só Unity 6' : '2022 e 6';
    const got = document.createElement('td'); got.dataset.got = v.version; got.textContent = '…';
    tr.append(td, fits, link('.unitypackage', file(v)), got, link('Ver', `${repo}/releases/tag/${v.version}`));
    return tr;
  }));
  count();
}).catch(() => { $('all').innerHTML = '<tr><td colspan="5">Não deu para ler a lista. Veja as versões no GitHub.</td></tr>'; });

// Animação ao rolar: a posição da página decide quanto de cada imagem já apareceu.
const calm = matchMedia('(prefers-reduced-motion: reduce)');
const clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v)), ease = t => t * t * (3 - 2 * t);
const pct = v => (v * 100).toFixed(2) + '%';
const ways = {
  up: r => ({ clipPath: `inset(${pct(1 - r)} 0 0 0)` }),
  left: r => ({ clipPath: `inset(0 ${pct(1 - r)} 0 0)` }),
  right: r => ({ clipPath: `inset(0 0 0 ${pct(1 - r)})` }),
  circle: r => ({ clipPath: `circle(${pct(r * 1.2)} at 48% 58%)` }),
  slant: r => ({ clipPath: `polygon(0 0,${pct(r * 1.3)} 0,${pct(r * 1.3 - .3)} 100%,0 100%)` }),
  drop: r => ({ opacity: clamp(r * 1.6), transform: `scale(${1.28 - r * .28})` })
};
const scenes = [...document.querySelectorAll('.scene')].map(el => {
  const n = +el.dataset.steps, layers = [...el.querySelectorAll('.stage img')];
  el.style.setProperty('--n', n);
  // A foto final já vem com a moldura; na animação ela entra separada, por cima do cenário.
  const mold = layers.find(l => l.classList.contains('mold'));
  if (mold) { layers.find(l => l.classList.contains('base')).style.display = 'none'; }
  const live = layers.filter(l => l.style.display !== 'none');
  return { el, n, live, steps: [...el.querySelectorAll('.steps>div')], dots: [...el.querySelectorAll('.dots i')], now: -1 };
});
const belts = [...document.querySelectorAll('.belt')], fan = document.querySelector('.fan'), nav = document.querySelector('nav');
let asked = false;
const draw = () => {
  asked = false;
  const high = innerHeight, page = document.documentElement;
  nav.style.setProperty('--page', clamp(scrollY / Math.max(1, page.scrollHeight - high)));
  if (!calm.matches) fan.style.setProperty('--go', clamp(scrollY / high));
  for (const s of scenes) {
    const box = s.el.getBoundingClientRect();
    if (box.bottom < -high || box.top > high * 2) continue;
    const at = clamp(-box.top / (box.height - high)) * s.n, now = Math.min(s.n - 1, Math.floor(at + .12));
    s.live.forEach((l, i) => {
      if (!i) return;
      const r = clamp((at - i + .15) / .55);
      Object.assign(l.style, ways[l.dataset.in](calm.matches ? +(r > .3) : ease(r)));
    });
    s.dots.forEach((d, i) => d.style.setProperty('--fill', clamp(at - i)));
    if (now !== s.now) {
      s.now = now;
      s.steps.forEach((d, i) => { d.classList.toggle('on', i === now); d.classList.toggle('past', i < now); });
    }
  }
  for (const b of belts) {
    const box = b.parentElement.getBoundingClientRect();
    if (box.bottom < 0 || box.top > high) continue;
    const spare = Math.max(0, b.scrollWidth - innerWidth), go = calm.matches ? .5 : clamp((high - box.top) / (high + box.height));
    b.style.setProperty('--move', b.dataset.way < 0 ? -spare * go : -spare * .4 * (1 - go));
  }
};
const ask = () => { if (!asked) { asked = true; requestAnimationFrame(draw); } };
addEventListener('scroll', ask, { passive: true });
addEventListener('resize', ask);
calm.addEventListener('change', ask);
draw();
const seen = new IntersectionObserver(all => all.forEach(e => { if (e.isIntersecting) { e.target.classList.add('in'); seen.unobserve(e.target); } }), { threshold: .15 });
document.querySelectorAll('.show').forEach(e => seen.observe(e));
