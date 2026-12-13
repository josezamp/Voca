// Renderiza las mismas rutas que usa el navegador, sin servidor en producción.
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { StaticRouter } from 'react-router';
import { createServer } from 'vite';
import assert from 'node:assert/strict';

// La versión que acepta una cuenta debe seguir identificando el mismo texto en ambos idiomas.
async function verifyArchive(kind, release, dictionaries, operator) {
  assert.match(release.version, /^\d+\.\d+\.\d+$/);
  const directory = '../docs/legal/versions/' + kind;
  const file = directory + '/' + release.version + '.json';
  const texts = Object.fromEntries(
    Object.entries(dictionaries).map(([language, { legal }]) => [language, legal[kind]]),
  );
  const snapshot = JSON.stringify({ release, operator, texts }, null, 2) + '\n';
  if (process.argv.includes('--archive')) {
    await mkdir(directory, { recursive: true });
    try {
      await writeFile(file, snapshot, { flag: 'wx' });
    } catch (error) {
      if (error.code !== 'EEXIST') throw error;
    }
  }
  const saved = await readFile(file, 'utf8');
  assert.ok(
    saved.replaceAll('\r\n', '\n') === snapshot,
    'El texto aprobado cambió. Creá otra versión de ' + kind,
  );
}

const vite = await createServer({
  server: { middlewareMode: true, hmr: false, watch: null },
  appType: 'custom',
  optimizeDeps: { noDiscovery: true },
});
try {
  const { App } = await vite.ssrLoadModule('/src/App.tsx');
  const { releases, isDraft, operator } = await vite.ssrLoadModule('/src/config/legal.ts');
  const { site } = await vite.ssrLoadModule('/src/config/site.ts');
  const { pageMetadata } = await vite.ssrLoadModule('/src/config/metadata.ts');
  const { dictionaries, defaultLocale } = await vite.ssrLoadModule('/src/locales/index.ts');
  const template = await readFile('dist/index.html', 'utf8');
  const urls = [site.origin + '/'];

  for (const [kind, release] of Object.entries(releases)) {
    const path = new URL(release.url).pathname;
    assert.ok(
      !release.approved || !isDraft(kind),
      'Faltan fechas o datos del responsable para ' + kind,
    );
    const structure = ({ legal }) =>
      Object.entries(legal[kind].sections).map(([id, s]) => [id, s.paragraphs.length]);
    assert.deepEqual(structure(dictionaries.es), structure(dictionaries.en), kind);
    if (!isDraft(kind)) await verifyArchive(kind, release, dictionaries, operator);
    const meta = pageMetadata(path, dictionaries[defaultLocale]);
    const html = renderToStaticMarkup(
      createElement(StaticRouter, { location: path }, createElement(App)),
    );
    assert.ok(html.includes('<article') && html.includes('id="contact"'), path);
    const head = renderToStaticMarkup([
      createElement('title', { key: 'title' }, meta.title),
      createElement('link', { key: 'canonical', rel: 'canonical', href: meta.url }),
      createElement('meta', { key: 'description', name: 'description', content: meta.description }),
      createElement('meta', {
        key: 'robots',
        name: 'robots',
        content: meta.noindex ? 'noindex,follow' : 'index,follow',
      }),
      ...['title', 'description', 'url'].map((key) =>
        createElement('meta', { key: 'og:' + key, property: 'og:' + key, content: meta[key] }),
      ),
    ]);
    const page = template
      .replace(
        /<title>.*?<\/title>|<link rel="canonical"[^>]*>|<meta\s+(?:name="(?:description|robots)"|property="og:(?:title|description|url)")[^>]*>|<noscript[\s\S]*?<\/noscript\s*>/g,
        '',
      )
      .replace('</head>', () => head + '</head>')
      .replace('<div id="root"></div>', () => '<div id="root">' + html + '</div>');
    assert.ok(page.includes(html) && page.includes(head));
    await writeFile('dist' + path + '.html', page);
    if (!isDraft(kind)) urls.push(meta.url);
    console.log(path, release.version, meta.noindex ? 'borrador' : 'publicado');
  }
  await writeFile(
    'dist/sitemap.xml',
    '<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n' +
      urls.map((url) => '  <url><loc>' + url + '</loc></url>').join('\n') +
      '\n</urlset>\n',
  );
} finally {
  await vite.close();
}
