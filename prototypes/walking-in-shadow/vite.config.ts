import { defineConfig, type Plugin } from 'vite';

/** Folds the script, styles and fonts into index.html, so the whole game is one file that runs from anywhere. */
const singleFile = (): Plugin => ({
  name: 'single-file',
  enforce: 'post',
  generateBundle(_options, bundle) {
    const page = bundle['index.html'];
    if (page?.type !== 'asset') return;
    let html = String(page.source);
    for (const [name, file] of Object.entries(bundle)) {
      if (file.type === 'chunk') {
        html = html.replace(new RegExp(`\\s*<script[^>]*src="[^"]*${file.fileName}"[^>]*></script>`), '');
        const code = file.code.replaceAll('</script', '<\\/script');
        html = html.replace('</body>', () => `<script type="module">${code}</script>\n</body>`);
        delete bundle[name];
      } else if (name.endsWith('.css')) {
        html = html.replace(new RegExp(`\\s*<link[^>]*href="[^"]*${file.fileName}"[^>]*>`), () => `\n<style>${String(file.source)}</style>`);
        delete bundle[name];
      }
    }
    page.source = html;
  },
});

export default defineConfig({
  base: './',
  plugins: [singleFile()],
  build: { target: 'es2022', assetsInlineLimit: Number.MAX_SAFE_INTEGER, modulePreload: false, chunkSizeWarningLimit: 2000 },
});
