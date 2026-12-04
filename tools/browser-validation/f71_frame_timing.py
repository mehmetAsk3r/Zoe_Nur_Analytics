"""Kare aralığı ölçümü (rAF zaman damgaları) — açılış girişi, kenar çubuğu daralt, mobil çekmece.
Gerçek Chrome; headless=False (gerçek pencere, ekranın yenileme hızı) ve headless=True ayrı raporlanır."""
import json, statistics as st, sys
from playwright.sync_api import sync_playwright

REC = r"""(ms) => new Promise(res => { const t = []; const t0 = performance.now();
  (function f(now){ t.push(now); if (now - t0 < ms) requestAnimationFrame(f); else res(t); })(t0); })"""

def stats(ts):
    d = [b - a for a, b in zip(ts, ts[1:])]
    if not d:
        return None
    d.sort()
    p95 = d[min(len(d) - 1, int(round(0.95 * (len(d) - 1))))]
    span = ts[-1] - ts[0]
    return {'frames': len(d), 'fps_avg': round(len(d) / span * 1000, 1), 'interval_median_ms': round(st.median(d), 2),
            'interval_p95_ms': round(p95, 2), 'interval_max_ms': round(d[-1], 2), 'over_25ms': sum(1 for x in d if x > 25)}

headless = (sys.argv[1] if len(sys.argv) > 1 else 'headless') == 'headless'
out = {'headless': headless}
with sync_playwright() as p:
    b = p.chromium.launch(channel='chrome', headless=headless)
    for run in range(3):
        ctx = b.new_context(viewport={'width': 1440, 'height': 900}, ignore_https_errors=True)
        pg = ctx.new_page()
        pg.goto('https://localhost:7120/', wait_until='commit')
        pg.wait_for_selector('main')
        ent = pg.evaluate(REC, 1400)
        pg.wait_for_timeout(800)
        pg.click('[data-zn-sidebar-toggle]', no_wait_after=True)
        sb = pg.evaluate(REC, 500)
        pg.wait_for_timeout(300)
        pg.click('[data-zn-sidebar-toggle]')
        ctx.close()
        ctx = b.new_context(viewport={'width': 390, 'height': 844}, ignore_https_errors=True)
        pg = ctx.new_page()
        pg.goto('https://localhost:7120/', wait_until='load')
        pg.wait_for_timeout(1800)
        pg.click('[data-zn-drawer-open="zn-mobile-nav"]', no_wait_after=True)
        dr = pg.evaluate(REC, 500)
        ctx.close()
        out[f'run{run + 1}'] = {'giris_1400ms': stats(ent), 'kenar_cubugu_500ms': stats(sb), 'mobil_cekmece_500ms': stats(dr)}
    b.close()
print(json.dumps(out, ensure_ascii=False, indent=1))
