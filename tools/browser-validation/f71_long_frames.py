"""Uzun görev kaynağı: Long Animation Frames (LoAF) betik atfı."""
import json, sys
from playwright.sync_api import sync_playwright
INIT = r"""
window.__loaf = [];
new PerformanceObserver(l => { for (const e of l.getEntries()) window.__loaf.push({
  start: Math.round(e.startTime), dur: Math.round(e.duration), block: Math.round(e.blockingDuration),
  render: Math.round(e.renderStart ? (e.startTime + e.duration - e.renderStart) : 0), style: Math.round(e.styleAndLayoutStart ? (e.startTime + e.duration - e.styleAndLayoutStart) : 0),
  scripts: e.scripts.map(s => ({ src: (s.sourceURL || '').split('/').pop(), fn: s.sourceFunctionName, inv: s.invoker, dur: Math.round(s.duration), layout: Math.round(s.forcedStyleAndLayoutDuration) })) }); })
  .observe({ type: 'long-animation-frame', buffered: true });
"""
path = sys.argv[1] if len(sys.argv) > 1 else '/'
with sync_playwright() as p:
    b = p.chromium.launch(channel='chrome', headless=True)
    for i in range(4):
        ctx = b.new_context(viewport={'width': 1440, 'height': 900}, ignore_https_errors=True)
        ctx.add_init_script(INIT)
        pg = ctx.new_page()
        pg.goto('https://localhost:7120' + path, wait_until='load')
        pg.wait_for_timeout(2000)
        if i >= 2:
            print(json.dumps([x for x in pg.evaluate('window.__loaf') if x['dur'] > 50], ensure_ascii=False, indent=1))
        ctx.close()
    b.close()
