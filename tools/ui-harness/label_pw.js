const { chromium } = require('playwright');
(async () => { const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: 520, height: 330 }, deviceScaleFactor: 3 });
  await p.goto('file://' + process.argv[2]); const el = await p.$('.label'); await el.screenshot({ path: process.argv[3] }); await b.close(); })();
