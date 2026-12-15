import { build } from 'vite';
import { mkdir, readFile, writeFile } from 'node:fs/promises';

// Embed the trusted scene with the application. No web server or writable scripts at runtime.
const [{ output }] = await build({
  build: { write: false, lib: { entry: 'src/main.ts', formats: ['iife'], name: 'DeskScene' } }
});
const css = output.find(file => file.fileName.endsWith('.css')).source;
const js = output.find(file => file.type === 'chunk').code;
const html = (await readFile('index.html', 'utf8'))
  .replace('</head>', () => '<style>' + css + '</style></head>')
  .replace('<script type="module" src="/src/main.ts"></script>', () => '<script>' + js + '</script>');
if (Buffer.byteLength(html) > 2_000_000 || html.includes('src="/src/')) throw Error('Scene cannot be embedded');
await mkdir('dist', { recursive: true });
await writeFile('dist/scene.html', html);
