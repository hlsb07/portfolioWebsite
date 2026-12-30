import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { createHash } from 'node:crypto';
import path from 'node:path';
import sharp from 'sharp';

const root = path.resolve('frontend/public');
const htmlPath = path.join(root, 'index.html');
let html = await readFile(htmlPath, 'utf8');
await mkdir(path.join(root, 'images/optimized'), { recursive: true });
let originalBytes = 0;
let optimizedBytes = 0;
for (const match of [...html.matchAll(/<img\b[^>]*>/gs)]) {
  const tag = match[0];
  const original = tag.match(/data-original-src="([^"]+)"/)?.[1] ?? tag.match(/src="([^"]+)"/)?.[1];
  if (!original) continue;
  const source = path.resolve(root, original);
  if (!source.startsWith(root + path.sep)) throw new Error('Image path outside webroot');
  const bytes = await readFile(source);
  originalBytes += bytes.length;
  const metadata = await sharp(bytes).metadata();
  const widths = [...new Set([640, 1280, 1920].map(w => Math.min(w, metadata.width)))];
  const variants = [];
  for (const width of widths) {
    const output = await sharp(bytes).rotate().resize({ width, withoutEnlargement: true }).webp({ quality: 82, effort: 5 }).toBuffer();
    const hash = createHash('sha256').update(output).digest('hex').slice(0, 12);
    const url = `images/optimized/${path.parse(original).name}-${width}-${hash}.webp`;
    await writeFile(path.join(root, url), output);
    variants.push({ width, url, bytes: output.length });
  }
  optimizedBytes += variants.at(-1).bytes;
  let replacement = tag.replace(/\s(?:src|srcset|sizes|data-original-src)="[^"]*"/g, '');
  replacement = replacement.replace(/\s*\/?>$/, ` src="${variants.at(-1).url}" srcset="${variants.map(v => `${v.url} ${v.width}w`).join(', ')}" sizes="(max-width: 768px) 100vw, 60vw" data-original-src="${original}">`);
  html = html.replace(tag, replacement);
}
await writeFile(htmlPath, html);
console.log(`Largest variants: ${optimizedBytes} bytes; originals: ${originalBytes} bytes. Originals preserved.`);
