const { chromium } = require('playwright');
(async () => {
  const url = process.argv[2];
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const p = await b.newPage({ viewport: { width: 1040, height: 660 } });
  p.on('console', m => console.log('console:', m.text()));
  p.on('pageerror', e => console.log('pageerror:', e.message));
  await p.goto(url);
  await p.waitForTimeout(9000);
  await p.screenshot({ path: 'shots/gpu_page.png' });
  for (let i = 0; i < 40; i++) { await p.waitForTimeout(2000); if (p.isClosed()) break; const t = await p.$eval('#ph', e => e.textContent).catch(() => 'closed'); if (t === 'Završeno' || t === 'Greška' || t === 'closed') { console.log('state', t); break; } }
  if (!p.isClosed()) await p.screenshot({ path: 'shots/gpu_page_end.png' }).catch(()=>{});
  await b.close();
})();
