// Abre a página como uma pessoa abriria, no computador e no celular, com "reduzir movimento" ligado: ela tem que se mexer assim mesmo.
//   node Site/conferir.js                       a pasta docs, num servidor próprio
//   node Site/conferir.js https://endereço [pasta para fotos] [1, 2 ou textos: só essa parte]
const { chromium } = require('playwright');
const http = require('http'), fs = require('fs'), path = require('path');
let [base, fotos, so] = process.argv.slice(2);
const TIPOS = { '.html': 'text/html; charset=utf-8', '.css': 'text/css', '.js': 'text/javascript', '.svg': 'image/svg+xml', '.jpg': 'image/jpeg', '.mp4': 'video/mp4' };
const servidor = http.createServer((q, a) => {
  const docs = path.join(__dirname, '..', 'docs'), arq = path.join(docs, decodeURIComponent(q.url.split('?')[0]).replace(/\/$/, '/index.html'));
  if (!arq.startsWith(docs) || !fs.existsSync(arq)) { a.writeHead(404); return a.end(); }
  const tudo = fs.readFileSync(arq), p = /bytes=(\d+)-(\d*)/.exec(q.headers.range || ''), de = p ? +p[1] : 0, ate = p && p[2] ? +p[2] : tudo.length - 1;
  a.writeHead(p ? 206 : 200, { 'content-type': TIPOS[path.extname(arq)] || 'application/octet-stream', 'accept-ranges': 'bytes', ...(p && { 'content-range': `bytes ${de}-${ate}/${tudo.length}` }) }); a.end(tudo.subarray(de, ate + 1));
});
let falhas = 0;
const ver = (ok, texto) => { console.log(ok ? 'ok   ' : 'FALHA', texto); if (!ok) falhas++; };

async function visita(browser, lang, tela, viewport) {
  const page = await browser.newPage({ viewport, reducedMotion: 'reduce' }), nome = `${lang} ${tela}`, erros = [];
  page.on('pageerror', (e) => erros.push(e.message));
  page.on('response', (r) => r.status() >= 400 && erros.push(`${r.status()} ${r.url()}`));
  await page.goto(`${base}/${lang === 'pt' ? 'pt-br/' : ''}`, { waitUntil: 'load' });
  await page.addStyleTag({ content: 'html{scroll-behavior:auto!important}' });
  const foto = (n) => fotos && page.screenshot({ path: `${fotos}/${lang}-${tela}-${n}.jpg`, type: 'jpeg', quality: 80 });
  await page.waitForTimeout(1200); await foto('topo');
  for (const nomeDoVideo of ['music', 'draw', 'accounts', 'ask', 'captions', 'routine']) {
    const v = page.locator(`video[src*="${nomeDoVideo}-${lang}"]`); await v.evaluate((e) => e.scrollIntoView({ block: 'center' }));
    const andou = await v.evaluate((e) => new Promise((r) => { const fim = Date.now() + 6000, i = setInterval(() => { if (e.currentTime > 0.3 || Date.now() > fim) { clearInterval(i); r(e.currentTime > 0.3 && !e.paused); } }, 50); }));
    if (!andou) erros.push(`vídeo ${nomeDoVideo} não tocou`);
  }
  await foto('cartoes');
  await page.click('.hush'); if (await page.evaluate(() => [...document.querySelectorAll('video')].some((v) => !v.paused))) erros.push('o botão de pausar não pausou');
  await page.locator('.demo').evaluate((e) => e.scrollIntoView({ block: 'center' }));
  const cena = async (s, resposta) => {
    await page.click(`[data-scene=${s}]`);
    if (resposta) { await page.locator(`.d-ask .${resposta}`).click({ timeout: 14000 }); await foto('pergunta'); }
    await page.waitForSelector('.redo', { timeout: 14000 }); await foto(`${s}${resposta || ''}`);
    return page.textContent('.d-txt');
  };
  const ditos = [await cena('notes'), await cena('point'), await cena('ask', 'yes'), await cena('ask', 'no'), await cena('draw')];
  // a pílula, a janela e o cartão têm que caber na telinha o tempo todo, não só no fim
  const cortes = await page.evaluate((lang) => {
    const box = document.createElement('div'), W = innerWidth < 700 ? 390 : 940; box.style.cssText = `position:absolute;left:0;top:0;width:${W}px;height:557px`; document.body.append(box); const ruins = new Set();
    for (const cena of ['notes', 'point', 'ask', 'draw']) {
      const c = Desktop.make(cena, box, W, 557, lang, true), fora = c.desk.el.getBoundingClientRect();
      for (let t = 0; t < c.dur; t += 0.1) { c.desk.frame(t); const p = box.querySelector('.d-pill').getBoundingClientRect(); if (p.left < fora.left + 4 || p.right > fora.right - 4 || (box.querySelector('.d-stop').style.display !== 'none' && parseFloat(box.querySelector('.d-txt').style.textIndent) < 0)) ruins.add(`${cena}: "${box.querySelector('.d-txt').textContent}"`); }
    }
    box.remove(); return [...ruins];
  }, lang);
  if (cortes.length) erros.push(`pílula cortada em ${cortes.join(', ')}`);
  const enviou = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth);
  if (enviou > 0) erros.push(`rolagem lateral de ${enviou}px`);
  if (/Ana/.test(ditos[2]) === false || /Ana/.test(ditos[3])) erros.push(`resposta errada: ${ditos[2]} | ${ditos[3]}`);
  await page.locator('table').evaluate((e) => e.scrollIntoView()); await foto('tabela');
  ver(!erros.length, `${nome}: 6 vídeos, 4 pedidos (${ditos.join(' / ')}) ${erros.join(' | ')}`);
  await page.close();
}

// as páginas de texto: abrem sem erro, cabem na tela, têm um título só, dados válidos e nenhum link interno quebrado
async function artigos(browser, tela, viewport) {
  const page = await browser.newPage({ viewport, reducedMotion: 'reduce' });
  for (const p of ['skydive-with-claude/', 'ai-computer-control-speed-test/', 'pt-br/skydive-com-claude/', 'pt-br/teste-de-velocidade/']) {
    const erros = [], ouvir = (e) => erros.push(e.message), resp = (r) => r.status() >= 400 && erros.push(`${r.status()} ${r.url()}`);
    page.on('pageerror', ouvir); page.on('response', resp);
    await page.goto(`${base}/${p}`, { waitUntil: 'load' }); await page.waitForTimeout(700);
    const v = await page.evaluate(async () => {
      const casa = [...document.querySelectorAll('a[href]')].map((a) => a.href.replace(/^https:\/\/snapdive\.antcodex\.pro/, location.origin)).filter((h) => h.startsWith(location.origin)), ruins = [];
      for (const h of new Set(casa)) { const r = await fetch(h.split('#')[0]); if (!r.ok) ruins.push(h); else if (h.includes('#') && !(await r.text()).includes(`id="${h.split('#')[1]}"`)) ruins.push(h); }
      JSON.parse(document.querySelector('script[type="application/ld+json"]').textContent);
      const f = document.querySelector('video'); f?.scrollIntoView({ block: 'center' }); if (f) await new Promise((r) => setTimeout(r, 2500));
      return { lado: document.documentElement.scrollWidth - innerWidth, h1: document.querySelectorAll('h1').length, ruins, filme: !f || f.currentTime > 0.2, links: casa.length };
    });
    if (v.lado > 0) erros.push(`rolagem lateral de ${v.lado}px`); if (v.h1 !== 1) erros.push(`${v.h1} títulos`); if (v.ruins.length) erros.push(`links quebrados: ${v.ruins}`); if (!v.filme) erros.push('vídeo parado');
    if (fotos) await page.screenshot({ path: `${fotos}/artigo-${tela}-${p.replace(/\W+/g, '_')}.jpg`, type: 'jpeg', quality: 70, fullPage: true });
    ver(!erros.length, `${p} ${tela}: ${v.links} links ${erros.join(' | ')}`); page.off('pageerror', ouvir); page.off('response', resp);
  }
  await page.close();
}

(async () => {
  if (!base || base === '-') { await new Promise((r) => servidor.listen(0, '127.0.0.1', r)); base = `http://127.0.0.1:${servidor.address().port}`; }
  if (so === 'textos' || !so) {
    const b = await chromium.launch({ channel: 'chrome' }); await Promise.all([artigos(b, 'pc', { width: 1280, height: 800 }), artigos(b, 'celular', { width: 360, height: 740 })]); await b.close();
  }
  const telas = [['en', 'pc', { width: 1440, height: 900 }], ['pt', 'celular', { width: 390, height: 844 }], ['pt', 'pc', { width: 1280, height: 720 }], ['en', 'celular', { width: 360, height: 740 }]];
  const uma = async (a) => { const b = await chromium.launch({ channel: 'chrome' }); await visita(b, ...a).catch((e) => ver(false, `${a[0]} ${a[1]}: ${e.message.split('\n')[0]}`)); await b.close(); };
  // duas de cada vez: quatro páginas com vídeo juntas deixam o PC lento e o teste mente
  for (let i = 0; i < telas.length; i += 2) if (!so || so - 1 === i / 2) await Promise.all(telas.slice(i, i + 2).map(uma));
  console.log(falhas ? `${falhas} falha(s)` : 'tudo passou'); servidor.close(); process.exitCode = falhas ? 1 : 0;
})();
