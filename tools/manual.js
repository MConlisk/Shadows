// Makes docs/manual.pdf, which is the manual that goes out with the game, from docs/manual.html and the pictures in it.
//
//     node tools/manual.js
//
// It needs Node and Playwright with its Chromium (npm install playwright). Run it whenever the manual, one of its pictures or
// the version changes: a test fails until you do.
'use strict';
const { createHash } = require('node:crypto');
const { readFileSync, writeFileSync } = require('node:fs');
const { join } = require('node:path');
const { pathToFileURL } = require('node:url');
const { chromium } = require('playwright');

const root = join(__dirname, '..'), docs = join(root, 'docs'), source = join(docs, 'manual.html');

/** The pages that the names in a PDF lead to, counted from 1. It has to be one that Chromium wrote, with every object laid out plainly. */
function pagesIn(pdf) {
  const text = pdf.toString('latin1');
  const objects = new Map([...text.matchAll(/^(\d+) 0 obj\s([\s\S]*?)\sendobj/gm)].map(m => [m[1], m[2]]));
  const pages = [];
  const walk = id => {
    const node = objects.get(id);
    if (!/\/Type\s*\/Pages/.test(node)) pages.push(id);
    else for (const kid of /\/Kids\s*\[([^\]]*)\]/.exec(node)[1].matchAll(/(\d+) 0 R/g)) walk(kid[1]);
  };
  const catalog = [...objects.values()].find(o => /\/Type\s*\/Catalog/.test(o));
  walk(/\/Pages (\d+) 0 R/.exec(catalog)[1]);
  const names = objects.get(/\/Dests (\d+) 0 R/.exec(catalog)[1]);
  return { count: pages.length, of: new Map([...names.matchAll(/\/([\w-]+)\s*\[(\d+) 0 R/g)].map(m => [m[1], pages.indexOf(m[2]) + 1])) };
}

/** What the test compares, to see that the PDF isn't older than what it is made from. */
function markOf(html, version, pictures) {
  const hash = createHash('sha256').update(html.replaceAll('\r\n', '\n')).update(version);
  for (const picture of pictures) hash.update(readFileSync(join(docs, picture)));
  return hash.digest('hex');
}

(async () => {
  const version = /<Version>(.+?)<\/Version>/.exec(readFileSync(join(root, 'Directory.Build.props'), 'utf8'))[1];
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage();
    await page.goto(pathToFileURL(source).href);
    await page.evaluate(async v => {
      document.getElementById('version').textContent = `Version ${v}`;
      await document.fonts.ready;
      const broken = [...document.images].filter(i => !i.naturalWidth).map(i => i.src);
      if (broken.length) throw new Error(`These pictures are missing: ${broken}`);
    }, version);

    const print = () => page.pdf({ preferCSSPageSize: true, printBackground: true, outline: true, tagged: true });
    // The first time only finds out which page everything is on, for the contents.
    const first = pagesIn(await print());
    if (first.of.size === 0) throw new Error('Chromium lays its PDFs out some other way now: there is no telling which page anything is on.');
    await page.evaluate(pages => {
      for (const link of document.querySelectorAll('nav a')) link.querySelector('b').textContent = pages[link.hash.slice(1)];
    }, Object.fromEntries(first.of));
    const pdf = await print(), last = pagesIn(pdf);
    for (const [name, at] of first.of) if (last.of.get(name) !== at) throw new Error(`${name} moved from page ${at} to ${last.of.get(name)}.`);

    const pictures = await page.evaluate(() => [...document.images].map(i => i.getAttribute('src')));
    const text = pdf.toString('latin1'), end = text.lastIndexOf('startxref');
    writeFileSync(join(docs, 'manual.pdf'), Buffer.from(`${text.slice(0, end)}% made from ${markOf(readFileSync(source, 'utf8'), version, pictures)}\n${text.slice(end)}`, 'latin1'));
    console.log(`docs/manual.pdf: ${last.count} pages, version ${version}`);
  } finally {
    await browser.close();
  }
})().catch(e => { console.error(e.message); process.exitCode = 1; });
