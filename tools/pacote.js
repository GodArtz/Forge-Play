// Monta o .zip do VCC, o .unitypackage e o package.json de uma versão. Uso: node tools/pacote.js <dono/repositorio> <pasta de saída>
const fs = require('fs'), path = require('path'), zlib = require('zlib'), crypto = require('crypto');
const [repo, out] = process.argv.slice(2);
const owner = repo.split('/')[0];
const root = path.join(__dirname, '..', 'Packages', 'com.godartz.forge-play');
const info = JSON.parse(fs.readFileSync(path.join(root, 'package.json'), 'utf8'));
const base = `${info.name}-${info.version}`;

const files = (dir, at = '') => fs.readdirSync(path.join(dir, at), { withFileTypes: true }).sort((a, b) => a.name < b.name ? -1 : 1)
  .flatMap(e => e.isDirectory() ? files(dir, at + e.name + '/') : [at + e.name]);
const all = files(root);
const loose = all.filter(f => /\.Local\.cs/.test(f));
if (loose.length) throw new Error('Arquivo particular no pacote: ' + loose);
for (const f of all) if (!f.endsWith('.meta') && !all.includes(f + '.meta')) throw new Error('Sem .meta: ' + f);

// Zip: nomes em UTF-8 e data fixa, para o mesmo conteúdo dar sempre o mesmo arquivo.
const table = Array.from({ length: 256 }, (_, n) => { for (let k = 0; k < 8; k++) n = n & 1 ? 0xEDB88320 ^ n >>> 1 : n >>> 1; return n >>> 0; });
const crc = b => { let c = ~0; for (const x of b) c = table[(c ^ x) & 255] ^ c >>> 8; return ~c >>> 0; };
function zip(list) {
  const body = [], index = [];
  let at = 0;
  for (const [name, data] of list) {
    const n = Buffer.from(name.normalize('NFC')), packed = zlib.deflateRawSync(data, { level: 9 }), h = Buffer.alloc(26);
    h.writeUInt16LE(20, 0); h.writeUInt16LE(0x800, 2); h.writeUInt16LE(8, 4); h.writeUInt16LE(0, 6); h.writeUInt16LE(0x21, 8);
    h.writeUInt32LE(crc(data), 10); h.writeUInt32LE(packed.length, 14); h.writeUInt32LE(data.length, 18); h.writeUInt16LE(n.length, 22);
    body.push(Buffer.from('PK\x03\x04', 'latin1'), h, n, packed);
    const tail = Buffer.alloc(14); tail.writeUInt32LE(at, 10);
    index.push(Buffer.from('PK\x01\x02\x14\x00', 'latin1'), h, tail.subarray(0, 14), n);
    at += 30 + n.length + packed.length;
  }
  const central = Buffer.concat(index), end = Buffer.alloc(22);
  end.write('PK\x05\x06', 0, 'latin1'); end.writeUInt16LE(list.length, 8); end.writeUInt16LE(list.length, 10); end.writeUInt32LE(central.length, 12); end.writeUInt32LE(at, 16);
  return Buffer.concat([...body, central, end]);
}

// .unitypackage: um tar.gz com uma pasta por identificador do Unity.
function tar(list) {
  const parts = [];
  for (const [name, data] of list) {
    const h = Buffer.alloc(512);
    h.write(name, 0); h.write('0000644\0', 100); h.write('0000000\0', 108); h.write('0000000\0', 116);
    h.write(data.length.toString(8).padStart(11, '0') + '\0', 124); h.write('00000000000\0', 136); h.write('        ', 148); h.write('0', 156); h.write('ustar\x0000', 257, 'latin1');
    h.write(h.reduce((a, b) => a + b, 0).toString(8).padStart(6, '0') + '\0 ', 148);
    parts.push(h, data, Buffer.alloc((512 - data.length % 512) % 512));
  }
  return zlib.gzipSync(Buffer.concat([...parts, Buffer.alloc(1024)]), { level: 9 });
}

info.author = { name: 'GodArtz', url: `https://github.com/${owner}` };
info.changelogUrl = `https://github.com/${repo}/blob/main/Packages/${info.name}/CHANGELOG.md`;
info.documentationUrl = `https://github.com/${repo}#readme`;
const read = f => fs.readFileSync(path.join(root, f));
const packed = zip(all.map(f => [f, f === 'package.json' ? Buffer.from(JSON.stringify(info, null, 2) + '\n') : read(f)]));

const unity = [];
for (const meta of all.filter(f => /^(Core|Play)(\/|\.meta$)/.test(f) && f.endsWith('.meta'))) {
  const f = meta.slice(0, -5), id = /guid: (\w{32})/.exec(read(meta))[1];
  if (all.includes(f)) unity.push([id + '/asset', read(f)]);
  unity.push([id + '/asset.meta', read(meta)], [id + '/pathname', Buffer.from('Assets/GodArtz/Forge/' + f)]);
}

fs.mkdirSync(out, { recursive: true });
fs.writeFileSync(path.join(out, base + '.zip'), packed);
fs.writeFileSync(path.join(out, base + '.unitypackage'), tar(unity));
info.url = `https://github.com/${repo}/releases/download/${info.version}/${base}.zip`;
info.zipSHA256 = crypto.createHash('sha256').update(packed).digest('hex');
fs.writeFileSync(path.join(out, 'package.json'), JSON.stringify(info, null, 2) + '\n');

const log = fs.readFileSync(path.join(root, 'CHANGELOG.md'), 'utf8').replace(/\r/g, '');
const news = log.split(/^## /m).find(p => p.startsWith(info.version));
if (!news) throw new Error('O CHANGELOG.md não fala da versão ' + info.version);
fs.writeFileSync(path.join(out, 'notas.md'), news.slice(news.indexOf('\n') + 1).trim() + '\n');
console.log(base, all.length, 'arquivos');
