// The arrow circles the words once, the way the app does it on your screen.
(() => {
  const ring = document.querySelector('.ring'), line = ring?.querySelector('.line path'), arrow = ring?.querySelector('.arrow');
  if (!line) return;
  const size = line.getTotalLength(), box = line.ownerSVGElement.viewBox.baseVal, ms = 1700, n = 90;
  const pts = Array.from({ length: n + 1 }, (_, i) => line.getPointAtLength(size * i / n));
  const put = (t) => {
    const last = Math.round(n * t), p = pts[last], svg = line.ownerSVGElement.getBoundingClientRect(), r = ring.getBoundingClientRect();
    arrow.style.transform = `translate(${svg.left - r.left + (p.x / box.width) * svg.width}px,${svg.top - r.top + (p.y / box.height) * svg.height}px)`;
    line.setAttribute('d', 'M' + pts.slice(0, last + 1).map((q) => `${q.x.toFixed(1)} ${q.y.toFixed(1)}`).join('L'));
  };
  let done = false, start;
  const step = (now) => {
    start ??= now;
    const x = Math.min((now - start) / ms, 1);
    put(x < .5 ? 2 * x * x : 1 - (2 - 2 * x) ** 2 / 2);
    if (x < 1) requestAnimationFrame(step); else done = true;
  };
  put(0);
  setTimeout(() => requestAnimationFrame(step), 450);
  addEventListener('resize', () => done && put(1));
})();
