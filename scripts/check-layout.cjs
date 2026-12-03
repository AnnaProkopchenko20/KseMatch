// Optional verification helper: npm install --no-save playwright, then run:
// node scripts/check-layout.cjs https://localhost:7147
// Screenshots are kept in ignored artifacts/, never in the deployable image.
const { chromium } = require('playwright');
const fs = require('node:fs/promises');
const path = require('node:path');

(async () => {
  const base = process.argv[2] || 'https://localhost:7147';
  const launchOptions = { headless: true };
  if (process.env.PLAYWRIGHT_CHANNEL) launchOptions.channel = process.env.PLAYWRIGHT_CHANNEL;
  const browser = await chromium.launch(launchOptions);
  const output = path.resolve('artifacts');
  await fs.mkdir(output, { recursive: true });
  const errors = [];
  const results = [];
  try {
    for (const width of [320, 375, 390, 768, 1440]) {
      const page = await browser.newPage({ viewport: { width, height: width > 700 ? 1000 : 844 }, ignoreHTTPSErrors: true });
      page.on('pageerror', error => errors.push(error.message));
      for (const route of ['/', '/login', '/privacy', '/login-error?reason=wrong-account']) {
        const failedAssets = [];
        const listener = response => { if (response.status() >= 400) failedAssets.push(response.url()); };
        page.on('response', listener);
        const response = await page.goto(base + route, { waitUntil: 'networkidle' });
        if (response.status() !== 200) throw new Error(`${width} ${route}: HTTP ${response.status()}`);
        const metrics = await page.evaluate(() => ({
          scrollWidth: document.documentElement.scrollWidth, viewport: innerWidth,
          h1Count: document.querySelectorAll('h1').length,
          imageFailures: [...document.images].filter(i => !i.complete || !i.naturalWidth).map(i => i.src),
          externalResources: performance.getEntriesByType('resource').filter(e => new URL(e.name).origin !== location.origin).map(e => e.name)
        }));
        if (metrics.scrollWidth > width + 1) throw new Error(`${width} ${route}: horizontal overflow ${metrics.scrollWidth}`);
        if (metrics.h1Count !== 1) throw new Error(`${width} ${route}: expected one H1`);
        if (metrics.imageFailures.length || failedAssets.length || metrics.externalResources.length) throw new Error(JSON.stringify({width, route, metrics, failedAssets}));
        results.push({ width, route, overflow: false, externalRequests: 0 });
        if ([390, 1440].includes(width) && ['/', '/login'].includes(route)) {
          const name = route === '/' ? 'landing' : 'login';
          await page.screenshot({ path: path.join(output, `${name}-${width}.png`), fullPage: true });
        }
        page.off('response', listener);
      }
      await page.goto(base + '/');
      await page.getByRole('link', { name: 'How it works', exact: true }).first().click();
      if (!page.url().endsWith('#how-it-works')) throw new Error('How-it-works link is broken');
      await page.close();
    }
    if (errors.length) throw new Error(errors.join('\n'));
    await fs.writeFile(path.join(output, 'layout-results.json'), JSON.stringify(results, null, 2));
    console.log(`Passed ${results.length} page/viewport checks; no overflow, failed assets, external resources, or browser errors.`);
  } finally { await browser.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
