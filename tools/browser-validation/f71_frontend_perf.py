"""F7.1 ön yüz performans ölçümü — gerçek Chrome (Playwright, channel=chrome), 1440x900.
Kullanım: python perf_page.py <etiket>   (before | after)
Her sayfa: 2 ısınma + N ölçüm; her ölçüm YENİ bağlam (HTTP önbelleği soğuk, sunucu sıcak).
Ölçülenler (ayrı ayrı):
  backend_ms   = responseStart - requestStart (sunucu HTML'i üretip ilk baytı gönderene kadar; 8 API çağrısı dahil)
  fcp_ms       = first-contentful-paint
  lcp_ms       = largest-contentful-paint (yüklemeden 1,5 sn sonra okunur)
  dcl_ms       = DOMContentLoaded
  usable_ms    = load olayı (bütün kaynaklar + betikler; sayfa etkileşime hazır)
  anim_done_ms = sayfa açılışındaki bütün CSS/WAAPI animasyonlarının ve KPI sayaçlarının bittiği an (yalnız after; before'da animasyon yok → null)
  cls          = cumulative layout shift (yüklemeden 2 sn sonra)
  longtask_ms  = 50 ms üstü ana iş parçacığı görevlerinin toplamı; longtask_n = adedi
Çıktı: docs/perf/results/F71_frontend_<etiket>_runs.csv + F71_frontend_<etiket>_summary.json
"""
import csv, json, sys, pathlib, statistics, time
from playwright.sync_api import sync_playwright

LABEL = sys.argv[1] if len(sys.argv) > 1 else 'before'
N = int(sys.argv[2]) if len(sys.argv) > 2 else 15
BASE = 'https://localhost:7120'
PAGES = {'dashboard_ytd': '/', 'dashboard_30d': '/?range=30d', 'orders': '/Orders', 'sales': '/SalesIntelligence'}
OUT = pathlib.Path(__file__).resolve().parents[2] / 'docs' / 'perf' / 'results'

INIT = r"""
window.__zn = { lcp: 0, cls: 0, lt: [], };
new PerformanceObserver(l => { for (const e of l.getEntries()) window.__zn.lcp = e.startTime; }).observe({ type: 'largest-contentful-paint', buffered: true });
new PerformanceObserver(l => { for (const e of l.getEntries()) if (!e.hadRecentInput) window.__zn.cls += e.value; }).observe({ type: 'layout-shift', buffered: true });
new PerformanceObserver(l => { for (const e of l.getEntries()) window.__zn.lt.push(e.duration); }).observe({ type: 'longtask', buffered: true });
"""

COLLECT = r"""
async () => {
  const nav = performance.getEntriesByType('navigation')[0];
  const fcp = (performance.getEntriesByName('first-contentful-paint')[0] || {}).startTime ?? null;
  // Animasyon bitişi: açılış animasyonları + sayaçlar. ZN.motion yoksa (before) null.
  let animDone = null;
  if (window.ZN && window.ZN.motion && window.ZN.motion.settled) {
    animDone = await window.ZN.motion.settled();
  }
  return {
    backend_ms: nav.responseStart - nav.requestStart,
    fcp_ms: fcp,
    lcp_ms: window.__zn.lcp,
    dcl_ms: nav.domContentLoadedEventEnd,
    usable_ms: nav.loadEventEnd,
    anim_done_ms: animDone,
    cls: window.__zn.cls,
    longtask_ms: window.__zn.lt.reduce((a, b) => a + b, 0),
    longtask_n: window.__zn.lt.length,
  };
}
"""

rows = []
with sync_playwright() as p:
    browser = p.chromium.launch(channel='chrome', headless=True)
    for name, path in PAGES.items():
        for i in range(N + 2):
            ctx = browser.new_context(viewport={'width': 1440, 'height': 900}, ignore_https_errors=True)
            ctx.add_init_script(INIT)
            page = ctx.new_page()
            page.goto(BASE + path, wait_until='load')
            page.wait_for_timeout(2000)
            m = page.evaluate(COLLECT)
            ctx.close()
            if i < 2:
                continue
            m.update({'label': LABEL, 'page': name, 'run': i - 1})
            rows.append(m)
    browser.close()

keys = ['label', 'page', 'run', 'backend_ms', 'fcp_ms', 'lcp_ms', 'dcl_ms', 'usable_ms', 'anim_done_ms', 'cls', 'longtask_ms', 'longtask_n']
with open(OUT / f'F71_frontend_{LABEL}_runs.csv', 'w', newline='', encoding='utf-8') as f:
    w = csv.DictWriter(f, fieldnames=keys)
    w.writeheader()
    for r in rows:
        w.writerow({k: (round(r[k], 4) if isinstance(r[k], float) else r[k]) for k in keys})

summary = {}
for name in PAGES:
    rs = [r for r in rows if r['page'] == name]
    s = {}
    for k in ['backend_ms', 'fcp_ms', 'lcp_ms', 'dcl_ms', 'usable_ms', 'anim_done_ms', 'cls', 'longtask_ms', 'longtask_n']:
        vals = [r[k] for r in rs if r[k] is not None]
        if not vals:
            s[k] = None
            continue
        vals.sort()
        p95 = vals[min(len(vals) - 1, int(round(0.95 * (len(vals) - 1))))]
        s[k] = {'median': round(statistics.median(vals), 3), 'p95': round(p95, 3), 'max': round(max(vals), 3)}
    summary[name] = s
(OUT / f'F71_frontend_{LABEL}_summary.json').write_text(json.dumps({'label': LABEL, 'n': N, 'viewport': '1440x900', 'time': time.strftime('%Y-%m-%d %H:%M:%S'), 'pages': summary}, indent=2, ensure_ascii=False), encoding='utf-8')
print(json.dumps(summary, indent=1, ensure_ascii=False))
