(() => {
  // videos play only while they are on screen, and one button stops them all
  const videos = [...document.querySelectorAll('video')], hush = document.querySelector('.hush');
  let quiet = false;
  const seen = new Set(), sync = (v) => (seen.has(v) && !quiet ? v.play().catch(() => {}) : v.pause());
  const watch = new IntersectionObserver((list) => list.forEach((e) => { seen[e.isIntersecting ? 'add' : 'delete'](e.target); sync(e.target); }), { threshold: 0.25 });
  videos.forEach((v) => watch.observe(v));
  hush?.addEventListener('click', () => { quiet = !quiet; hush.textContent = quiet ? hush.dataset.play : hush.dataset.pause; videos.forEach(sync); });

  // the demo: the same little desktop as the videos, running live
  const box = document.querySelector('.demo'), picks = [...document.querySelectorAll('.picks button')];
  if (!box) return;
  let run = 0;
  function play(button, live = true) {
    const id = ++run, small = box.clientWidth < 700, W = small ? 390 : 940, H = Math.round((W * box.clientHeight) / box.clientWidth);
    picks.forEach((p) => p.setAttribute('aria-pressed', p === button && live));
    const c = Desktop.make(button.dataset.scene, box, W, H, box.dataset.lang, true);
    const fit = () => { if (id === run) c.desk.el.style.transform = `scale(${box.clientWidth / W})`; };
    fit(); new ResizeObserver(fit).observe(box);
    let t = 0, last, asked = c.hold == null;
    c.card?.addEventListener('click', (e) => { const b = e.target.closest('button'); if (!b || asked) return; asked = true; t = c.hold; c.answer(b.classList.contains('yes')); });
    const tick = (now) => {
      if (id !== run) return;
      t += Math.min(0.25, (now - (last ?? now)) / 1000); last = now;
      if (!asked) t = Math.min(t, c.hold);
      c.desk.frame(t);
      if (t < c.rest) return requestAnimationFrame(tick);
      const redo = document.createElement('button'); redo.type = 'button'; redo.className = 'redo'; redo.textContent = box.dataset.again;
      redo.addEventListener('click', () => play(button)); box.append(redo);
    };
    c.desk.frame(0); if (live) requestAnimationFrame(tick);
  }
  picks.forEach((p) => p.addEventListener('click', () => { play(p); box.scrollIntoView({ block: 'nearest', behavior: 'smooth' }); }));
  // it waits until the visitor gets there, then does the first request once
  play(picks[0], false);
  const start = new IntersectionObserver(([e]) => { if (e.isIntersecting) { start.disconnect(); if (run === 1) play(picks[0]); } }, { threshold: 0.6 });
  start.observe(box);
})();
