# Gera, publica no Cloudflare e avisa o Bing e os outros buscadores do IndexNow (o Google não participa).
#   python Site/publicar.py            tudo
#   python Site/publicar.py --avisar   só o aviso
import json, re, subprocess, sys, urllib.request
CHAVE = '07a1ea43b8e72364fb98dce9facbff7d'  # não é segredo: o protocolo pede que ela fique pública em /CHAVE.txt, para provar que o site é nosso
if '--avisar' not in sys.argv:
    subprocess.run([sys.executable, 'Site/gerar.py'], check=True)
    subprocess.run('npx wrangler deploy -c Site/wrangler.jsonc', shell=True, check=True)
urls = re.findall('<loc>(.*?)</loc>', open('docs/sitemap.xml', encoding='utf-8').read()); casa = urls[0]
corpo = dict(host=casa.split('/')[2], key=CHAVE, keyLocation=f'{casa}{CHAVE}.txt', urlList=urls)
q = urllib.request.Request('https://api.indexnow.org/indexnow', json.dumps(corpo).encode(), {'Content-Type': 'application/json; charset=utf-8'})
print('IndexNow', urllib.request.urlopen(q, timeout=20).status, len(urls), 'páginas')
