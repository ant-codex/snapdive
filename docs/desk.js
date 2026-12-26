// A little desktop, drawn by time: every scene is a pure function of t, so the same code
// renders the videos (Site/videos.js) and runs the demo on the page (page.js).
(() => {
  const { min, max, sin, cos, PI, floor, hypot, abs } = Math;
  const clamp = (v) => max(0, min(1, v));
  const io = (x) => (x < 0.5 ? 4 * x * x * x : 1 - (-2 * x + 2) ** 3 / 2);
  const out = (x) => 1 - (1 - x) ** 3;
  const soft = (x) => (x < 0.5 ? 2 * x * x : 1 - (-2 * x + 2) ** 2 / 2);
  const seg = (t, a, b, e = io) => e(clamp((t - a) / (b - a)));
  const FONT = '600 17px "Segoe UI Variable Text","Segoe UI",system-ui,-apple-system,Roboto,sans-serif';
  const pen = document.createElement('canvas').getContext('2d');
  const wide = (text) => { pen.font = FONT; return pen.measureText(text).width + 1; };
  const NS = 'http://www.w3.org/2000/svg';
  const g = (d, w = 2) => `<svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="#fff" stroke-width="${w}" stroke-linecap="round" stroke-linejoin="round">${d}</svg>`;
  const ICON = {
    notes: ['linear-gradient(#ffc95c,#ff9d3c)', g('<path d="M6 7h12M6 12h12M6 17h7"/>', 2.4)],
    web: ['linear-gradient(#9a7bff,#5f38f5)', g('<circle cx="12" cy="12" r="8.500"/><path d="M3.500 12h17M12 3.500c5 5 5 12 0 17M12 3.500c-5 5-5 12 0 17"/>', 1.8)],
    music: ['linear-gradient(#ff7ed8,#d437c9)', g('<path d="M9 18V6l10-2v12"/><circle cx="6.500" cy="18" r="2.500" fill="#fff"/><circle cx="16.500" cy="16" r="2.500" fill="#fff"/>')],
    mail: ['linear-gradient(#5c3aa8,#371c74)', g('<rect x="3.500" y="5.500" width="17" height="13" rx="2.500"/><path d="M4 7.500l8 6 8-6"/>')],
    cal: ['linear-gradient(#ff8a7a,#ee4f6b)', g('<rect x="4" y="5" width="16" height="15" rx="2.500"/><path d="M4 10h16M8.500 3v4M15.500 3v4"/>')],
  };
  const LOGO = `<svg width="26" height="26" viewBox="0 0 256 256"><g fill="#7c58ff"><circle cx="66" cy="146" r="54"/><circle cx="124" cy="88" r="66"/><circle cx="188" cy="130" r="56"/><circle cx="104" cy="180" r="54"/><circle cx="162" cy="184" r="52"/></g><path transform="translate(131,140) scale(.66) translate(-130,-128)" d="M84,58C70,53 58,64 62,79L99,197C104,212 124,213 131,199L149,161C151,156 155,152 160,150L199,132C213,125 212,105 197,100Z" fill="#12063f"/></svg>`;

  class Desk {
    constructor(root, W, H, wall) {
      root.replaceChildren();
      Object.assign(this, { W, H, ups: [], moves: [], rings: [] });
      this.el = this.add(root, `<div class="desk ${wall}" style="width:${W}px;height:${H}px"></div>`);
      const layer = () => this.add(this.el, '<div class="abs" style="inset:0"></div>');
      [this.back, this.low, this.mid, this.top] = [layer(), layer(), layer(), layer()];
      this.svg = this.mid.appendChild(document.createElementNS(NS, 'svg'));
      this.svg.setAttribute('class', 'd-ink'); this.svg.setAttribute('width', W); this.svg.setAttribute('height', H);
    }
    add(parent, html) { const t = document.createElement('template'); t.innerHTML = html.trim(); return parent.appendChild(t.content.firstChild); }
    on(fn) { this.ups.push(fn); }
    frame(t) { for (const u of this.ups) u(t); }

    win({ title, x, y, w, h, html, dark, open, close, from }) {
      const e = this.add(this.back, `<div class="d-win${dark ? ' dark' : ''}" style="left:${x}px;top:${y}px;width:${w}px;height:${h}px"><div class="d-bar">${title}<b></b></div>${html}</div>`);
      if (open != null) this.on((t) => {
        const p = seg(t, open, open + 0.42, out) * (1 - seg(t, close ?? 1e9, (close ?? 1e9) + 0.36));
        e.style.visibility = p > 0.001 ? 'visible' : 'hidden'; e.style.opacity = clamp(p * 5);
        e.style.transform = `translate(${(from[0] - x - w / 2) * (1 - p)}px,${(from[1] - y - h / 2) * (1 - p)}px) scale(${0.07 + 0.93 * p})`;
      });
      return e;
    }
    dock(names) {
      const at = {}, n = names.length, left = this.W / 2 - (n * 52 + 4) / 2;
      const d = this.add(this.low, `<div class="d-dock">${names.map((k) => `<span style="background:${ICON[k][0]}">${ICON[k][1]}</span>`).join('')}</div>`);
      names.forEach((k, i) => { at[k] = [left + 28 + i * 52, this.H - 36]; });
      this.on((t) => names.forEach((k, i) => {
        const hit = this.rings.find((c) => abs(c.x - at[k][0]) < 20 && abs(c.y - at[k][1]) < 24 && t >= c.t && t < c.t + 0.4);
        d.children[i].style.transform = hit ? `scale(${1 - 0.14 * sin(((t - hit.t) / 0.4) * PI)})` : '';
      }));
      return at;
    }

    // states: { t, text, m: 'hear' | 'work' | 'say', cps } in order
    pill(states) {
      const e = this.add(this.top, '<div class="d-pill"><span class="d-led"></span><span class="d-txt"></span><i class="d-stop"></i><i class="d-mic"><u></u><u></u><u></u><u></u></i><i class="d-more"><u></u><u></u><u></u></i></div>');
      const [led, txt, stop, mic] = e.children, bars = [...mic.children], room = this.W - 175;
      const now = (t) => states.findLast((s) => t >= s.t) || states[0];
      const said = (t) => { const s = now(t); return s.cps ? s.text.slice(0, max(1, floor((t - s.t) * s.cps))) : s.text; };
      this.on((t) => {
        const s = now(t), hear = s.m === 'hear', word = said(t);
        let w = 0; for (let i = 0; i < 8; i++) w += wide(said(max(0, t - i * 0.03))) / 8;
        if (s.cps) w = max(w, wide(word));
        // on a narrow screen a long sentence shows its end, the part being said
        txt.textContent = word; txt.style.width = `${min(w, room)}px`; txt.style.textIndent = `${min(0, room - wide(word))}px`; txt.style.opacity = s.t > 0 && !s.cps ? 0.2 + 0.8 * seg(t, s.t, s.t + 0.2) : 1;
        led.style.display = hear ? 'none' : ''; led.style.opacity = s.m === 'work' ? 0.62 + 0.38 * cos((t - s.t) * 6) : 1;
        stop.style.display = hear ? 'none' : ''; mic.style.background = hear ? '#7c58ff' : '#3d3d40';
        const loud = hear ? (s.cps && t < s.t + s.text.length / s.cps + 0.15 ? 1 : 0.22) : 0;
        bars.forEach((b, i) => { b.style.transform = `scaleY(${0.25 + loud * 0.75 * abs(sin(t * (7 + i * 1.7) + i * 1.3))})`; });
      });
      return e;
    }

    // [start, end, x, y]; drawings add their own moves, so the ink always leaves the tip of the arrow
    arrow(home, moves) {
      this.moves.push(...moves.map(([a, b, x, y]) => ({ a, b, x, y }))); this.moves.sort((p, q) => p.a - q.a);
      const e = this.add(this.top, '<svg class="d-arrow" viewBox="0 0 26 26"><path d="M3,3L23,11.6L14.2,15.2L10.6,24Z" fill="#111214" stroke="#fff" stroke-width="2.200" stroke-linejoin="round"/></svg>');
      this.at = (t) => {
        let [x, y] = home;
        for (const m of this.moves) {
          if (t < m.a) break;
          const u = clamp((t - m.a) / (m.b - m.a));
          if (m.path) { [x, y] = m.path(u); continue; }
          const k = io(u), dx = m.x - x, dy = m.y - y, bend = sin(k * PI) * 0.07;
          x += dx * k - dy * bend; y += dy * k + dx * bend;
        }
        return [x, y];
      };
      this.on((t) => {
        const [x, y] = this.at(t), hit = this.rings.find((c) => t >= c.t - 0.06 && t < c.t + 0.16);
        const s = hit ? 1 - 0.16 * sin(((t - hit.t + 0.06) / 0.22) * PI) : 1;
        e.style.transform = `translate(${x - 3.7 * s}px,${y - 3.7 * s}px) scale(${s})`; e.style.transformOrigin = '0 0';
      });
    }
    clicks(...times) {
      for (const t of times) {
        const [x, y] = this.at(t), c = { t, x, y }, r = this.add(this.mid, `<div class="d-ring" style="left:${x}px;top:${y}px"></div>`);
        this.rings.push(c);
        this.on((now) => { const u = clamp((now - t) / 0.45); r.style.opacity = u > 0 && u < 1 ? 1 - u : 0; r.style.transform = `scale(${0.2 + 0.8 * out(u)})`; });
      }
    }
    ink(d, color, a, b, wipe, w = 5) {
      const mk = (c, sw, o) => { const p = this.svg.appendChild(document.createElementNS(NS, 'path')); p.setAttribute('stroke', c); p.setAttribute('stroke-width', sw); p.setAttribute('opacity', o); return p; };
      const halo = mk('#fff', w + 4, 0.85), line = mk(color, w, 1);
      line.setAttribute('d', d); const len = line.getTotalLength(), n = max(24, floor(len / 5));
      const pts = Array.from({ length: n + 1 }, (_, i) => { const p = line.getPointAtLength((len * i) / n); return [p.x, p.y]; });
      const at = (u) => { const f = soft(u) * n, i = min(n - 1, floor(f)), r = f - i; return [pts[i][0] + (pts[i + 1][0] - pts[i][0]) * r, pts[i][1] + (pts[i + 1][1] - pts[i][1]) * r]; };
      this.moves.push({ a, b, path: at });
      this.on((t) => {
        const u = clamp((t - a) / (b - a)), shown = pts.slice(0, floor(soft(u) * n) + 1).concat([at(u)]);
        const s = u > 0 ? `M${shown.map((p) => `${p[0].toFixed(1)} ${p[1].toFixed(1)}`).join('L')}` : '';
        for (const p of [halo, line]) { p.setAttribute('d', s); p.style.opacity = (p === halo ? 0.85 : 1) * (1 - seg(t, wipe, wipe + 0.4)); }
      });
      return pts[0];
    }
    write(text, x, y, color, a, b, wipe) {
      const id = `c${(Desk.n = (Desk.n || 0) + 1)}`, clip = this.svg.appendChild(document.createElementNS(NS, 'clipPath')), r = clip.appendChild(document.createElementNS(NS, 'rect'));
      clip.id = id; r.setAttribute('x', x - 6); r.setAttribute('y', y - 40); r.setAttribute('height', 60);
      const e = this.svg.appendChild(document.createElementNS(NS, 'text')); e.textContent = text;
      for (const [k, v] of Object.entries({ x, y, fill: color, stroke: '#fff', 'stroke-width': 6, 'paint-order': 'stroke', 'stroke-linejoin': 'round', 'clip-path': `url(#${id})` })) e.setAttribute(k, v);
      const w = e.getComputedTextLength(), n = text.length;
      this.moves.push({ a, b, path: (u) => [x + w * u, y - 7 + sin(u * n * PI * 1.5) * 7] });
      this.on((t) => { r.setAttribute('width', 0.01 + (w + 12) * clamp((t - a) / (b - a))); e.style.visibility = t > a ? 'visible' : 'hidden'; e.style.opacity = 1 - seg(t, wipe, wipe + 0.4); });
      return [x, y - 7];
    }
    type(e, text, a, cps, end = 1e9, hint = '') {
      this.on((t) => {
        const n = floor((t - a) * cps), live = t >= a - 0.15 && t < end;
        e.textContent = live ? text.slice(0, max(0, n)) : hint; e.style.opacity = live ? 1 : 0.55;
        if (live) e.insertAdjacentHTML('beforeend', `<span class="d-caret" style="opacity:${n > text.length && floor(t * 2) % 2 ? 0 : 1}"></span>`);
      });
    }
    card(html, cls, open, close) {
      const e = this.add(this.top, `<div class="d-card ${cls}">${html}</div>`);
      this.on((t) => { const p = seg(t, open, open + 0.28, out) * (1 - seg(t, close, close + 0.2)); e.style.visibility = p > 0.01 ? 'visible' : 'hidden'; e.style.opacity = p; e.style.transform = `translateY(${-14 * (1 - p)}px) scale(${0.94 + 0.06 * p})`; });
      return e;
    }
  }

  const circle = (x, y, rx, ry = rx, from = -PI / 2, turn = 2 * PI) => {
    const n = 40; let d = '';
    for (let i = 0; i <= n; i++) { const k = from + (turn * i) / n; d += `${i ? 'L' : 'M'}${(x + rx * cos(k)).toFixed(2)} ${(y + ry * sin(k)).toFixed(2)}`; }
    return d;
  };
  const COVER = ['radial-gradient(circle at 30% 30%,#ffd9a0,#ff7ed8 60%,#7c58ff)', 'conic-gradient(from 40deg,#7c58ff,#c4b5ff,#d437c9,#7c58ff)', 'linear-gradient(150deg,#2b1660 50%,#ffb45c 50%)'];

  // Every scene: (root, W, H, lang) -> { desk, dur, rest?, hold? }. "rest" is where the demo stops, "hold" where it waits for an answer.
  const SCENES = {
    music(root, W, H, L) {
      const d = new Desk(root, W, H, 'dusk'), w = min(W - 40, 600), h = 350, x = (W - w) / 2, y = (H - h) / 2 - 2;
      const dock = d.dock(['notes', 'web', 'music', 'mail', 'cal']), home = [W * 0.72, H * 0.62];
      const songs = L.songs.map((s, i) => `<div class="d-row"><span class="cov" style="background:${COVER[i]}"></span><span>${s[0]}<small>${s[1]}</small></span><span class="abs" style="right:36px;display:flex;gap:3px;align-items:end;height:20px">${'<u style="width:4px;height:20px;border-radius:2px;background:#ff7ed8;transform-origin:bottom"></u>'.repeat(4)}</span></div>`).join('');
      const win = d.win({ title: L.music, dark: 1, x, y, w, h, open: 3.55, close: 10.05, from: dock.music, html: `<div style="padding:4px 22px"><div class="d-field"><span></span></div><div class="list" style="margin-top:16px;display:grid;gap:5px">${songs}</div></div>` });
      d.type(win.querySelector('.d-field span'), L.calm, 5, 15, 1e9, L.search);
      const rows = [...win.querySelectorAll('.d-row')];
      d.on((t) => rows.forEach((r, i) => {
        const p = seg(t, 5.75 + i * 0.09, 6.05 + i * 0.09, out), on = i ? 0 : seg(t, 6.95, 7.15);
        r.style.opacity = p; r.style.transform = `translateY(${(1 - p) * 10}px)`; r.style.background = `rgba(124,88,255,${on * 0.45})`;
        [...r.lastElementChild.children].forEach((b, k) => { b.style.transform = `scaleY(${on * (0.25 + 0.75 * abs(sin(t * (4 + k) + k * 1.4)))})`; });
      }));
      d.pill([{ t: 0, text: L.talk, m: 'hear' }, { t: 1, text: L.askMusic, m: 'hear', cps: 17 }, { t: 2.65, text: L.opening, m: 'work' }, { t: 5, text: L.looking, m: 'work' }, { t: 7.05, text: L.playing, m: 'say' }, { t: 10.3, text: L.talk, m: 'hear' }]);
      d.arrow(home, [[2.7, 3.4, ...dock.music], [4.15, 4.7, x + 90, y + 62], [6.15, 6.8, x + w * 0.55, y + 128], [7.5, 8.1, x + w * 0.66, y + h * 0.72], [9.2, 9.9, x + w - 21, y + 19], [10.3, 11, ...home]]);
      d.clicks(3.5, 4.8, 6.9, 10);
      return { desk: d, dur: 11 };
    },

    notes(root, W, H, L) {
      const d = new Desk(root, W, H, 'rose'), w = min(W - 40, 440), h = 300, x = (W - w) / 2, y = (H - h) / 2 - 4, dock = d.dock(['notes', 'web', 'music', 'mail', 'cal']);
      const win = d.win({ title: L.notes, x, y, w, h, open: 2.75, from: dock.notes, html: '<div class="pg" style="padding:10px 26px;font-size:21px;line-height:1.55;white-space:pre-line"></div>' });
      d.type(win.querySelector('.pg'), L.list, 4.1, 22);
      const end = 4.1 + L.list.length / 22;
      d.pill([{ t: 0, text: L.askList, m: 'hear', cps: 20 }, { t: 1.9, text: L.openNotes, m: 'work' }, { t: 4, text: L.writing, m: 'work' }, { t: end + 0.2, text: L.listDone, m: 'say' }]);
      d.arrow([W * 0.7, H * 0.5], [[1.9, 2.6, ...dock.notes], [3.3, 3.8, x + w * 0.6, y + 80], [end + 0.1, end + 0.7, x + w * 0.8, y + h * 0.75]]);
      d.clicks(2.7, 3.9);
      return { desk: d, dur: end + 1, rest: end + 1 };
    },

    point(root, W, H, L) {
      const d = new Desk(root, W, H, 'lilac'), w = min(W - 30, 640), h = min(370, H - 130), x = (W - w) / 2, y = 84, bx = x + 74, by = y + h - 30;
      d.win({ title: L.film, dark: 1, x, y, w, h, html: `<div class="abs" style="inset:38px 0 60px;background:radial-gradient(circle at 70% 34%,#ffe3b8 0 9%,transparent 9.500%),linear-gradient(#5c2fb8,#f08be8 72%,#2b1660 72%)"></div><div class="abs" style="left:18px;right:20px;bottom:18px;height:24px;display:flex;align-items:center;gap:18px">${g('<path d="M7 5l12 7-12 7z" fill="#fff"/>')}<span style="margin-left:2px">${g('<path d="M4 9.500v5h3.500L12 18.500v-13L7.500 9.500z" fill="#fff"/><path d="M15.500 9a4.500 4.500 0 010 6M18 6.500a8 8 0 010 11"/>')}</span><span style="flex:1;height:5px;border-radius:3px;background:linear-gradient(90deg,#ff7ed8 38%,#ffffff40 38%)"></span></div>` });
      const p0 = d.ink(circle(bx, by, 27, 25, -PI * 0.3), '#7c58ff', 2.8, 3.7, 1e9), ty = by - 84;
      const p1 = d.ink(`M${bx + 62} ${ty + 12}C${bx + 60} ${ty + 34} ${bx + 48} ${ty + 48} ${bx + 30} ${by - 28}`, '#7c58ff', 5.5, 6, 1e9);
      const p2 = d.write(L.here, bx + 40, ty, '#7c58ff', 4.1, 5.1, 1e9);
      d.pill([{ t: 0, text: L.askMute, m: 'hear', cps: 20 }, { t: 2, text: L.showing, m: 'work' }, { t: 6.1, text: L.muteThere, m: 'say' }]);
      d.arrow([W * 0.72, H * 0.42], [[2, 2.75, ...p0], [3.75, 4.08, ...p2], [5.15, 5.48, ...p1]]);
      return { desk: d, dur: 6.8, rest: 6.8 };
    },

    draw(root, W, H, L) {
      const d = new Desk(root, W, H, 'lilac'), cx = W / 2, cy = H * 0.56, rx = min(W * 0.34, 235), ry = min(H * 0.33, 150), k = -0.72, mx = cx + rx * cos(k), my = cy + ry * sin(k), end = 8.6;
      const a = d.ink(circle(cx, cy, 54), '#6a45ff', 2.6, 3.5, end, 6), b = d.ink(circle(cx, cy, rx, ry, k + 0.22, 2 * PI - 0.44), '#d437c9', 4.7, 6.1, end);
      const m = d.ink(circle(mx, my, 21), '#6a45ff', 6.4, 6.9, end, 6), tw = L.earth.length * 14;
      const e = d.write(L.earth, cx - tw / 2, cy + 9, '#33206f', 3.7, 4.3, end), n = d.write(L.moon, W < 500 ? mx - 30 : mx + 34, W < 500 ? my - 34 : my + 2, '#33206f', 7.15, 7.65, end);
      d.pill([{ t: 0, text: L.talk, m: 'hear' }, { t: 0.5, text: L.askMoon, m: 'hear', cps: 21 }, { t: 2.05, text: L.drawing, m: 'work' }, { t: 7.75, text: L.month, m: 'say' }, { t: 9.1, text: L.talk, m: 'hear' }]);
      const home = [W * 0.8, H * 0.86];
      d.arrow(home, [[2.05, 2.55, ...a], [3.52, 3.69, ...e], [4.32, 4.68, ...b], [6.12, 6.38, ...m], [6.92, 7.14, ...n], [8.8, 9.5, ...home]]);
      return { desk: d, dur: 9.8, rest: 8.5 };
    },

    accounts(root, W, H, L) {
      const d = new Desk(root, W, H, 'rose'), names = [['ChatGPT', L.your, 'GPT-6 Luna'], ['Claude', L.your, 'Haiku'], ['Antigravity', L.google, 'Gemini Hydrogen'], ['OpenRouter', L.key, 'GPT-6 Luna']];
      const e = d.card(`<h6>${LOGO}Snapdive</h6><small>${L.connection}</small><div style="position:relative"><div class="d-sel" style="left:0;right:0"></div>${names.map((n) => `<div class="d-opt"><s></s>${n[0]}<em>${n[1]}</em></div>`).join('')}</div><small style="padding-top:10px">${L.model}</small><span class="d-chip"></span>`, 'd-menu', 0.95, 8.5);
      const sel = e.querySelector('.d-sel'), opts = [...e.querySelectorAll('.d-opt')], chip = e.querySelector('.d-chip'), picks = [[-1, 0], [2.4, 1], [4, 2], [5.6, 3], [7.2, 0]];
      d.on((t) => {
        let y = 0; picks.forEach(([at, i], k) => { if (k) y += (i - picks[k - 1][1]) * seg(t, at, at + 0.3); });
        const [at, now] = picks.findLast((p) => t >= p[0]); sel.style.transform = `translateY(${y * 50}px)`;
        opts.forEach((o, i) => o.style.setProperty('--on', max(0, 1 - abs(y - i)))); chip.textContent = names[now][2]; chip.style.opacity = at < 0 ? 1 : seg(t, at, at + 0.35);
      });
      const pw = wide(L.talk) / 2 + 52, more = [W / 2 + pw - 20, 33], top = 62 + 74 + 25, home = [W * 0.86, H * 0.8], col = W / 2 + 60;
      d.pill([{ t: 0, text: L.talk, m: 'hear' }]);
      d.arrow(home, [[0.2, 0.8, ...more], [1.6, 2.3, col, top + 50], [3.4, 3.9, col, top + 100], [5, 5.5, col, top + 150], [6.5, 7.1, col, top], [7.8, 8.35, ...more], [8.8, 9.5, ...home]]);
      d.clicks(0.9, 2.4, 4, 5.6, 7.2, 8.45);
      return { desk: d, dur: 9.8 };
    },

    ask(root, W, H, L, demo) {
      const d = new Desk(root, W, H, demo ? 'rose' : 'dusk'), w = min(W - 40, 500), h = 262, x = (W - w) / 2, y = min(H - h - 18, 196), hold = 5.4, go = demo ? hold : 7.2, end = go + 2.6;
      const win = d.win({ title: 'Ana', x, y, w, h, html: `<div style="padding:6px 18px;display:grid;gap:9px"><div class="d-bub">${L.ana}</div><div class="d-bub me">${L.reply}</div></div><div class="abs" style="left:16px;right:16px;bottom:14px;display:flex;gap:10px"><div class="d-field" style="flex:1"><span></span></div><span style="height:40px;padding:0 18px;border-radius:11px;background:#7c58ff;color:#fff;font-weight:600;display:grid;place-items:center">${L.send}</span></div>` });
      const me = win.querySelector('.me'), send = win.querySelector('.abs').lastElementChild, sx = x + w - 16 - send.offsetWidth / 2, sy = y + h - 34;
      let no = false;
      d.type(win.querySelector('.d-field span'), L.reply, 3.1, 17, go + 0.75, L.message);
      d.on((t) => { const p = no ? 0 : seg(t, go + 0.75, go + 1.05, out) * (demo ? 1 : 1 - seg(t, end, end + 0.35)); me.style.opacity = p; me.style.transform = `translateY(${(1 - p) * 70}px)`; });
      const c = d.card(`<b>${L.can}</b><p>${L.toAna}</p><div><button type="button" class="no">${L.no}</button><button type="button" class="yes">${L.yesSend}</button></div>`, 'd-ask', 4.7, go);
      if (!demo) d.on((t) => { c.querySelector('.yes').style.boxShadow = `0 0 0 ${3 * seg(t, 6.55, 6.75)}px #fff`; });
      const talk = [{ t: 0, text: L.talk, m: 'hear' }, { t: 0.4, text: L.askAna, m: 'hear', cps: 19 }, { t: 2.1, text: L.writing, m: 'work' }, { t: 4.7, text: L.waiting, m: 'say' }];
      const tail = demo ? [{ t: go + 0.05, text: L.sending, m: 'work' }, { t: go + 1, text: L.sent, m: 'say' }] : [{ t: 5.9, text: L.yes, m: 'hear', cps: 9 }, { t: go, text: L.sending, m: 'work' }, { t: go + 1, text: L.sent, m: 'say' }, { t: end + 0.2, text: L.talk, m: 'hear' }];
      const states = talk.concat(tail); d.pill(states);
      const home = [W * 0.8, y + 90];
      d.arrow(home, [[2.1, 2.75, x + 90, sy], [4.1, 4.65, sx - 74, sy - 46], [go + 0.15, go + 0.6, sx, sy], [end - 0.3, end + 0.4, ...home]]);
      d.clicks(2.85, go + 0.7);
      return { desk: d, dur: end + 0.9, rest: go + 1.4, hold, card: c, answer(yes) { no = !yes; if (no) { states.splice(4, 9, { t: go, text: L.notSent, m: 'say' }); d.moves.length = 2; d.rings.length = 1; d.mid.lastElementChild.remove(); d.type(win.querySelector('.d-field span'), L.reply, 3.1, 17); } } };
    },

    captions(root, W, H, L) {
      const d = new Desk(root, W, H, 'dusk'), dur = 11, sea = (i) => H * (0.6 + i * 0.12);
      const s = d.back.appendChild(document.createElementNS(NS, 'svg')); s.setAttribute('width', W); s.setAttribute('height', H);
      s.innerHTML = `<defs><linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2b1660"/><stop offset=".62" stop-color="#d978d8"/></linearGradient></defs><rect width="${W}" height="${H}" fill="url(#sky)"/><circle cx="${W * 0.7}" cy="${H * 0.42}" r="${H * 0.13}" fill="#ffe3b8"/><g stroke="#ffffff" stroke-opacity=".38" stroke-width="2" stroke-linecap="round"></g><path fill="#7a3fd0"/><g class="boat"><path d="M-46 0h92l-16 22h-60z" fill="#1d0f45"/><path d="M-2 -8V-84L44 -8z" fill="#fff3e0"/><path d="M-8 -8V-62L-34 -8z" fill="#ffb45c"/></g><path fill="#5526ab"/><path fill="#34157a"/>`;
      const drops = s.querySelector('g'), waves = [...s.querySelectorAll(':scope>path')], boat = s.querySelector('.boat');
      const rain = Array.from({ length: 46 }, (_, i) => [((i * 97) % 101) / 101, ((i * 61) % 89) / 89, 7 + (i % 4)]);
      drops.innerHTML = rain.map(() => '<path/>').join('');
      const cap = d.add(d.low, '<div class="d-cap"><small></small><span></span></div>'), lines = L.lines, step = 3.1, t0 = 0.9;
      d.on((t) => {
        waves.forEach((p, i) => { let q = `M0 ${H}`; for (let x = 0; x <= W; x += 16) q += `L${x} ${(sea(i) + sin(x / (70 + i * 22) + ((t * 2 * PI) / dur) * (i + 2)) * (7 + i * 2)).toFixed(1)}`; p.setAttribute('d', `${q}L${W} ${H}Z`); });
        const bx = W * 0.34, by = sea(0.45) + sin(((t * 2 * PI) / dur) * 3) * 6; boat.setAttribute('transform', `translate(${bx} ${by - 12}) rotate(${sin(((t * 2 * PI) / dur) * 3 + 1) * 3})`);
        rain.forEach(([x, y, n], i) => { const v = (y + (t * n) / dur) % 1, px = x * (W + 60) - v * 30, py = v * (H + 40) - 20; drops.children[i].setAttribute('d', `M${px} ${py}l-4 15`); });
        const i = min(lines.length - 1, floor((t - t0) / step)), on = t >= t0 && t < dur - 0.7;
        cap.style.opacity = on ? 1 : 0; if (!on) return;
        const words = lines[i].split(' '), shown = words.slice(0, max(1, floor((t - t0 - i * step) * 6)));
        cap.firstElementChild.textContent = i ? lines[i - 1] : ''; cap.lastElementChild.textContent = shown.join(' ');
      });
      d.pill([{ t: 0, text: L.captioning, m: 'work' }]);
      d.arrow([W * 0.86, H * 0.3], []);
      return { desk: d, dur };
    },

    routine(root, W, H, L) {
      const d = new Desk(root, W, H, 'rose'), dock = d.dock(['notes', 'web', 'music', 'mail', 'cal']), y = 70, h = H - 146, gap = 14, half = (W - gap * 3) / 2, low = (h - gap) / 2, close = 7.6;
      const lines = (n, c) => Array.from({ length: n }, (_, i) => `<div style="display:flex;gap:12px;align-items:center;margin-bottom:15px"><span style="width:30px;height:30px;border-radius:50%;background:${c[i % c.length]}"></span><span style="flex:1"><span style="display:block;height:9px;width:${[62, 48, 70, 55, 40][i]}%;border-radius:5px;background:#33206f"></span><span style="display:block;height:8px;width:${[88, 76, 82, 90, 70][i]}%;border-radius:5px;background:#d9d0f5;margin-top:7px"></span></span></div>`).join('');
      d.win({ title: L.mail, x: gap, y, w: half, h, open: 2.95, close, from: dock.mail, html: `<div style="padding:8px 20px">${lines(5, ['#c4b5ff', '#ff9ddf', '#ffc95c'])}</div>` });
      const days = Array.from({ length: 21 }, (_, i) => `<span style="height:${(low - 60) / 3 - 5}px;border-radius:6px;background:${{ 9: '#7c58ff', 4: '#ffc95c', 16: '#ff9ddf' }[i] || '#f1ecff'}"></span>`).join('');
      d.win({ title: L.calendar, x: gap * 2 + half, y, w: half, h: low, open: 3.95, close: close + 0.05, from: dock.cal, html: `<div style="padding:4px 18px;display:grid;grid-template-columns:repeat(7,1fr);gap:5px">${days}</div>` });
      const mus = d.win({ title: L.music, dark: 1, x: gap * 2 + half, y: y + low + gap, w: half, h: low, open: 4.95, close: close + 0.1, from: dock.music, html: `<div style="display:flex;gap:18px;align-items:center;padding:4px 20px"><span style="width:${low - 62}px;height:${low - 62}px;border-radius:13px;background:${COVER[0]}"></span><span class="eq" style="display:flex;gap:6px;align-items:center;height:${low - 62}px">${'<u style="width:8px;height:100%;border-radius:4px;background:#ff7ed8"></u>'.repeat(12)}</span></div>` });
      const eq = [...mus.querySelector('.eq').children];
      d.on((t) => eq.forEach((b, i) => { b.style.transform = `scaleY(${0.14 + 0.7 * abs(sin(t * (2.2 + (i % 5) * 0.6) + i))})`; }));
      const far = [W - 9, H - 30]; d.add(d.low, `<div class="abs" style="right:6px;bottom:12px;width:7px;height:36px;border-radius:4px;background:#ffffffb0"></div>`);
      d.pill([{ t: 0, text: L.talk, m: 'hear' }, { t: 0.4, text: L.askRoutine, m: 'hear', cps: 19 }, { t: 2.05, text: L.routine, m: 'work' }, { t: 5.5, text: L.ready, m: 'say' }, { t: 8.1, text: L.talk, m: 'hear' }]);
      const home = [W * 0.62, H * 0.5];
      d.arrow(home, [[2.2, 2.8, ...dock.mail], [3.4, 3.8, ...dock.cal], [4.4, 4.8, ...dock.music], [5.5, 6, W * 0.5, H * 0.6], [6.9, 7.4, ...far], [8, 8.6, ...home]]);
      d.clicks(2.9, 3.9, 4.9, 7.52);
      return { desk: d, dur: 9 };
    },
  };

  const T = {
    en: { talk: 'Go ahead, talk', music: 'Music', calm: 'calm piano', search: 'Search', askMusic: 'play something calm', opening: 'Opening Music', looking: 'Looking for calm piano', playing: 'Playing Slow rain', songs: [['Slow rain', 'Evening keys'], ['Paper boats', 'Evening keys'], ['Last tram home', 'North window']],
      notes: 'Notepad', askList: 'write a shopping list in Notepad', openNotes: 'Opening Notepad', writing: 'Writing', list: 'Shopping\n- coffee\n- eggs\n- tomatoes\n- bread', listDone: 'Your list is ready',
      film: 'Video', askMute: 'where do I turn off the sound?', showing: 'Showing you', here: 'the sound is here', muteThere: 'Click the speaker',
      askMoon: 'show me how the Moon goes around us', drawing: 'Drawing', earth: 'Earth', moon: 'Moon', month: 'It takes about 27 days',
      connection: 'Connection', model: 'Model', your: 'Your account', google: 'With your Google account', key: 'With your key',
      ana: 'Are we still on for Friday?', reply: 'Yes, at eight!', send: 'Send', message: 'Message', askAna: 'tell Ana yes, at eight', can: 'Can I send it?', toAna: 'To Ana: Yes, at eight!', no: 'No', yesSend: 'Yes, send', yes: 'yes, send it', waiting: 'Waiting for your OK', sending: 'Sending', sent: 'Sent to Ana', notSent: 'Okay, I did not send it',
      captioning: 'Translating French', lines: ['It has been raining for three days.', 'But the sea is calm tonight.', 'Tomorrow we leave early.'],
      mail: 'Mail', calendar: 'Calendar', askRoutine: 'run the routine morning', routine: 'Routine: morning', ready: 'Your morning is ready' },
    pt: { talk: 'Pode falar', music: 'Música', calm: 'piano calmo', search: 'Buscar', askMusic: 'toca alguma coisa calma', opening: 'Abrindo a Música', looking: 'Procurando piano calmo', playing: 'Tocando Chuva lenta', songs: [['Chuva lenta', 'Teclas da noite'], ['Barcos de papel', 'Teclas da noite'], ['Último bonde', 'Janela norte']],
      notes: 'Bloco de Notas', askList: 'escreve uma lista de compras', openNotes: 'Abrindo o Bloco de Notas', writing: 'Escrevendo', list: 'Compras\n- café\n- ovos\n- tomate\n- pão', listDone: 'Sua lista está pronta',
      film: 'Vídeo', askMute: 'onde eu desligo o som?', showing: 'Mostrando', here: 'o som fica aqui', muteThere: 'Clica no alto-falante',
      askMoon: 'mostra como a Lua gira em volta da gente', drawing: 'Desenhando', earth: 'Terra', moon: 'Lua', month: 'Uma volta leva uns 27 dias',
      connection: 'Conexão', model: 'Modelo', your: 'Com a sua conta', google: 'Com a sua conta Google', key: 'Com a sua chave',
      ana: 'Sexta ainda está de pé?', reply: 'Sim, às oito!', send: 'Enviar', message: 'Mensagem', askAna: 'fala pra Ana que sim, às oito', can: 'Posso enviar?', toAna: 'Para Ana: Sim, às oito!', no: 'Não', yesSend: 'Sim, enviar', yes: 'sim, pode enviar', waiting: 'Esperando seu ok', sending: 'Enviando', sent: 'Enviado para a Ana', notSent: 'Beleza, não enviei',
      captioning: 'Traduzindo do francês', lines: ['Está chovendo há três dias.', 'Mas o mar está calmo hoje.', 'Amanhã a gente sai cedo.'],
      mail: 'E-mail', calendar: 'Agenda', askRoutine: 'roda a rotina manhã', routine: 'Rotina: manhã', ready: 'Sua manhã está pronta' },
  };
  window.Desktop = { names: Object.keys(SCENES), make: (name, root, W, H, lang, demo) => SCENES[name](root, W, H, T[lang], demo) };
})();
