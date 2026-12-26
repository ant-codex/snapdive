// Gera os vídeos da página em docs/video, a partir das cenas de docs/desk.js.
//   npm i playwright && node Site/videos.js            (precisa do Chrome e do ffmpeg)
//   node Site/videos.js draw-en ask-pt                 só esses
//   node Site/videos.js --folha pasta                  uma folha de quadros por cena, sem gerar vídeo
const { chromium } = require('playwright');
const { spawn } = require('child_process');
const fs = require('fs');
const path = require('path');
const { pathToFileURL } = require('url');

const DOCS = path.join(__dirname, '..', 'docs'), OUT = path.join(DOCS, 'video'), FPS = 60, ESCALA = 1.5;
const TAMANHO = { music: [960, 560], draw: [800, 468], accounts: [572, 468], ask: [572, 468], captions: [800, 468], routine: [800, 468] };
const args = process.argv.slice(2), folha = args[0] === '--folha' ? args.splice(0, 2)[1] : null;
const fila = args.length ? args : Object.keys(TAMANHO).flatMap((n) => [`${n}-en`, `${n}-pt`]);

async function gerar(page, qual) {
  const [nome, lang] = qual.split('-'), [w, h] = TAMANHO[nome];
  await page.setViewportSize({ width: w, height: h });
  const dur = await page.evaluate(([n, a, b, l]) => { window.c = Desktop.make(n, document.getElementById('r'), a, b, l); c.desk.frame(0); return c.dur; }, [nome, w, h, lang]);
  const quadro = async (t, extra) => { await page.evaluate((s) => c.desk.frame(s), t); return page.screenshot({ type: 'jpeg', quality: 94, ...extra }); };
  if (folha) {
    for (let i = 0; i < 12; i++) await quadro((dur * i) / 12 + 0.2, { path: path.join(folha, `${qual}-${String(i).padStart(2, '0')}.jpg`), quality: 80 });
    return;
  }
  const ff = spawn('ffmpeg', ['-y', '-loglevel', 'error', '-f', 'image2pipe', '-framerate', String(FPS), '-i', '-', '-vf', 'scale=in_range=full:in_color_matrix=bt601:out_range=tv:out_color_matrix=bt709,format=yuv420p', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-c:v', 'libx264', '-preset', 'slow', '-crf', '23', '-movflags', '+faststart', path.join(OUT, `${qual}.mp4`)], { stdio: ['pipe', 'inherit', 'inherit'] });
  const fim = new Promise((ok, erro) => ff.on('close', (c) => (c ? erro(new Error(`ffmpeg ${c}`)) : ok())));
  for (let f = 0; f < Math.round(dur * FPS); f++) if (!ff.stdin.write(await quadro(f / FPS))) await new Promise((r) => ff.stdin.once('drain', r));
  ff.stdin.end(); await fim;
  const capa = { music: 7.6, draw: 8, accounts: 3, ask: 5.6, captions: 5, routine: 5.8 }[nome];
  await quadro(capa, { path: path.join(OUT, `${qual}.jpg`), quality: 82 });
  console.log('ok', qual, Math.round(fs.statSync(path.join(OUT, `${qual}.mp4`)).size / 1024), 'KB');
}

(async () => {
  fs.mkdirSync(folha || OUT, { recursive: true });
  await Promise.all([1, 2, 3].map(async () => {
    const b = await chromium.launch({ channel: 'chrome' }), page = await b.newPage({ deviceScaleFactor: ESCALA });
    page.on('pageerror', (e) => { console.error(e); process.exit(1); });
    await page.goto(pathToFileURL(path.join(__dirname, 'palco.html')).href);
    while (fila.length) await gerar(page, fila.shift());
    await b.close();
  }));
})().catch((e) => { console.error(e); process.exit(1); });
