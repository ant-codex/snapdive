// Cloudflare's static assets ignore Range, and Safari on iPhone will not play a video without a 206 answer
export default {
  async fetch(req, env) {
    const url = new URL(req.url); // the old github.io address may send people here without the padlock
    if (url.protocol === 'http:' && url.hostname.endsWith('antcodex.pro')) { url.protocol = 'https:'; return Response.redirect(url.href, 301); }
    const headers = new Headers(req.headers), range = headers.get('range');
    headers.delete('range');
    const res = await env.ASSETS.fetch(new Request(req.url, { method: req.method, headers }));
    if (res.status !== 200 || req.method !== 'GET') return res;
    const out = new Headers(res.headers), m = /^bytes=(\d*)-(\d*)$/.exec(range || '');
    out.set('accept-ranges', 'bytes');
    if (!m || (!m[1] && !m[2])) return new Response(res.body, { headers: out });
    const all = await res.arrayBuffer(), size = all.byteLength; // every video is under 1 MB
    const start = m[1] ? +m[1] : Math.max(0, size - m[2]), end = m[1] && m[2] ? Math.min(+m[2], size - 1) : size - 1;
    if (start > end) return new Response(null, { status: 416, headers: { 'content-range': `bytes */${size}` } });
    out.set('content-range', `bytes ${start}-${end}/${size}`); out.set('content-length', String(end - start + 1));
    return new Response(all.slice(start, end + 1), { status: 206, headers: out });
  },
};
