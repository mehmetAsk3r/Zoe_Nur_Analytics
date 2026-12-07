"""
Zonurix Analytics — F7.1 Motion Design System GERÇEK TARAYICI doğrulaması.

Gerçek Chrome (Playwright, channel="chrome") ile ÇALIŞAN uygulamayı kullanıcı gibi gezer: tıklar, klavyeye basar,
fareyle üzerine gelir, geri/ileri yapar. Uygulamayı DEĞİŞTİRMEZ (yalnız GET istekleri, tıklama, çerez).
Proje bağımlılığı DEĞİLDİR (dotnet test'e girmez); geliştirici makinesinde kanıt üretmek içindir.

Ön koşul: API https://localhost:7110 ve WebUI https://localhost:7120 (Development) çalışıyor.
    pip install playwright  (Chrome yüklü olmalı; tarayıcı indirilmez, channel="chrome")

Kullanım:
    python f71_motion_validation.py live [interactions-only]  # API açık: 5 ekran boyutu + 12 etkileşim senaryosu + ekran kayıtları
    python f71_motion_validation.py apidown   # API KAPALI (yalnız WebUI): bağlantı yok durumları, tekrar dene

Çıktı (repo): docs/ui/f7.1/screenshots/*.png · docs/ui/f7.1/recordings/*.webm · docs/ui/f7.1/browser-validation[-apidown].json
Her kontrol {ad, geçti, ölçülen} olarak yazılır; başarısız kontrol de olduğu gibi raporlanır (gizlenmez).
"""
import json
import pathlib
import re
import sys
import time

from playwright.sync_api import sync_playwright

MODE = sys.argv[1] if len(sys.argv) > 1 else 'live'
BASE = 'https://localhost:7120'
API_PORT = ':7110'
REPO = pathlib.Path(__file__).resolve().parents[2]
OUT = REPO / 'docs' / 'ui' / 'f7.1'
SHOTS = OUT / 'screenshots'
RECS = OUT / 'recordings'
SHOTS.mkdir(parents=True, exist_ok=True)
RECS.mkdir(parents=True, exist_ok=True)

VIEWPORTS = {'1920x1080': (1920, 1080), '1440x900': (1440, 900), '1024x768': (1024, 768), '768x1024': (768, 1024), '390x844': (390, 844)}
PAGES = {'dashboard': '/', 'orders': '/Orders', 'sales': '/SalesIntelligence', 'status': '/Home'}

# Her yeni belgeye (sayfaya) tarayıcı tarafından enjekte edilir: CLS, uzun görev ve sayfa geçişi kaydı.
INIT = r"""
(() => {
  window.__zn = { cls: 0, lt: [], vt: null };
  try {
    new PerformanceObserver(l => { for (const e of l.getEntries()) if (!e.hadRecentInput) window.__zn.cls += e.value; }).observe({ type: 'layout-shift', buffered: true });
    new PerformanceObserver(l => { for (const e of l.getEntries()) window.__zn.lt.push(Math.round(e.duration)); }).observe({ type: 'longtask', buffered: true });
  } catch (e) {}
  window.addEventListener('pagereveal', e => { window.__zn.vt = !!e.viewTransition; });
})();
"""

CONTRAST_JS = r"""
() => {
  function parse(c){ const m=c.match(/rgba?\(([^)]+)\)/); if(!m) return null; const p=m[1].split(',').map(x=>parseFloat(x)); return {r:p[0],g:p[1],b:p[2],a:p.length>3?p[3]:1}; }
  function lum(c){ const f=v=>{v/=255; return v<=0.03928? v/12.92 : Math.pow((v+0.055)/1.055,2.4)}; return 0.2126*f(c.r)+0.7152*f(c.g)+0.0722*f(c.b); }
  function blend(top,bottom){ const a=top.a; return {r:top.r*a+bottom.r*(1-a), g:top.g*a+bottom.g*(1-a), b:top.b*a+bottom.b*(1-a), a:1}; }
  function bgOf(el){ const stack=[]; let e=el; while(e){ const c=parse(getComputedStyle(e).backgroundColor); if(c && c.a>0){ stack.push(c); if(c.a>=1) break; } e=e.parentElement; } let base={r:255,g:255,b:255,a:1}; for(let i=stack.length-1;i>=0;i--) base=blend(stack[i],base); return base; }
  const out=[]; const walker=document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  while(walker.nextNode()){
    const t=walker.currentNode; const txt=t.textContent.trim(); if(!txt) continue;
    const el=t.parentElement; const cs=getComputedStyle(el);
    if(cs.visibility==='hidden'||cs.display==='none'||el.getClientRects().length===0) continue;
    if(el.closest('.sr-only')||el.classList.contains('material-symbols-outlined')) continue;
    // aria-hidden metin atlanır — SAYAÇ hariç: sayacın görünen sayısı gözle okunur, kontrastı ölçülür.
    if(el.closest('[aria-hidden="true"]') && !el.closest('[data-zn-count]')) continue;
    if(el.closest('[disabled]')||el.closest('[aria-disabled="true"]')) continue;
    if(el.closest('[data-zn-loading-overlay]')) continue;
    const r=el.getBoundingClientRect(); if(r.width===0||r.height===0) continue;
    let fg=parse(cs.color); const bg=bgOf(el); fg=blend(fg,bg);
    const L1=lum(fg), L2=lum(bg); const ratio=(Math.max(L1,L2)+0.05)/(Math.min(L1,L2)+0.05);
    const size=parseFloat(cs.fontSize), bold=parseInt(cs.fontWeight)>=700;
    const need = (size>=24 || (size>=18.66 && bold)) ? 3 : 4.5;
    if(ratio<need) out.push({text:txt.slice(0,40), ratio:Math.round(ratio*100)/100, need, size});
  }
  return out;
}
"""

STATE_JS = r"""
() => {
  const charts = window.ZN && window.ZN.charts ? window.ZN.charts.instances : {};
  const counters = [...document.querySelectorAll('[data-zn-count]')].map(e => ({
    shown: e.textContent.trim(),
    truth: (e.nextElementSibling && e.nextElementSibling.classList.contains('sr-only')) ? e.nextElementSibling.textContent.trim() : null,
    visible: getComputedStyle(e).visibility === 'visible',
    cls: e.className }));
  const trend = charts['dashboard-trend'];
  return {
    url: location.pathname + location.search,
    htmlClass: document.documentElement.className,
    overflowX: document.documentElement.scrollWidth - window.innerWidth,
    sections: [...document.querySelectorAll('[data-zn-section]')].map(s => s.dataset.state || s.dataset.kpiState),
    counters,
    chartIds: Object.keys(charts),
    chartJsInstances: window.Chart ? Object.keys(window.Chart.instances).length : 0,
    trendAxisTitle: trend ? trend.options.scales.y.title.display : null,
    trendWidth: trend ? trend.width : null,
    busy: document.querySelectorAll('[data-zn-section][aria-busy="true"]').length,
    cls: window.__zn ? Math.round(window.__zn.cls * 10000) / 10000 : null,
    longTasks: window.__zn ? window.__zn.lt : null,
    viewTransitionOnReveal: window.__zn ? window.__zn.vt : null,
    boundKeys: window.ZN && window.ZN.motion ? window.ZN.motion.boundKeys().length : null,
    topnavVisible: (() => { const h = document.querySelector('header[data-zn-topnav]'); if (!h) return false; const r = h.getBoundingClientRect(); return r.height > 0 && r.bottom > 0; })(),
  };
}
"""

report = {'mode': MODE, 'started': time.strftime('%Y-%m-%d %H:%M:%S'), 'chrome': None, 'checks': [], 'viewports': {},
          'console_errors': [], 'page_errors': [], 'external_requests': [], 'api_requests_from_browser': [], 'recordings': []}


def check(name, passed, measured=None):
    report['checks'].append({'name': name, 'passed': bool(passed), 'measured': measured})
    print(('  OK  ' if passed else '  FAIL ') + name + ('' if measured is None else '  → ' + json.dumps(measured, ensure_ascii=False)[:220]))


def watch(page):
    page.on('console', lambda m: report['console_errors'].append({'url': page.url, 'text': m.text}) if m.type == 'error' else None)
    page.on('pageerror', lambda e: report['page_errors'].append({'url': page.url, 'text': str(e)}))

    def on_request(r):
        if not r.url.startswith(BASE) and not r.url.startswith('data:') and not r.url.startswith('blob:'):
            report['external_requests'].append(r.url)
        if API_PORT in r.url:
            report['api_requests_from_browser'].append(r.url)
    page.on('request', on_request)


def new_context(browser, w=1440, h=900, reduced=False, video=None, cookies=None):
    kw = dict(viewport={'width': w, 'height': h}, ignore_https_errors=True, locale='tr-TR',
              reduced_motion='reduce' if reduced else 'no-preference')
    if video:
        kw['record_video_dir'] = str(RECS / '_tmp')
        kw['record_video_size'] = {'width': w, 'height': h}
    ctx = browser.new_context(**kw)
    ctx.add_init_script(INIT)
    if cookies:
        ctx.add_cookies([{'name': k, 'value': v, 'url': BASE} for k, v in cookies.items()])
    return ctx


def settle(page):
    """Açılış animasyonları ve sayaçlar bitene kadar bekle (en çok 4 sn)."""
    page.wait_for_load_state('load')
    return page.evaluate("() => Promise.race([window.ZN.motion.settled(), new Promise(r => setTimeout(() => r(-1), 4000))])")


def sample_counter(page, ms=1100, step=40):
    """İlk KPI sayacının metnini yaklaşık her karede örnekle (gerçek görünen ara değerler)."""
    return page.evaluate("""([ms, step]) => new Promise(res => {
        const el = document.querySelector('[data-zn-count]'); const out = []; const t0 = performance.now();
        (function tick(){ out.push(el.textContent.trim()); if (performance.now() - t0 < ms) setTimeout(tick, step); else res(out); })();
    })""", [ms, step])


def save_video(ctx, page, name):
    path = page.video.path() if page.video else None
    ctx.close()
    if path:
        target = RECS / (name + '.webm')
        if target.exists():
            target.unlink()
        pathlib.Path(path).rename(target)
        report['recordings'].append(str(target.relative_to(REPO)).replace('\\', '/'))


def num(text):
    return float(re.sub(r'[^\d,\-]', '', text).replace(',', '.')) if re.search(r'\d', text or '') else None


with sync_playwright() as p:
    browser = p.chromium.launch(channel='chrome', headless=True)
    report['chrome'] = browser.version

    if MODE == 'live':
        # ---------- A. 5 ekran boyutu × 4 sayfa ----------
        for vp, (w, h) in (VIEWPORTS.items() if 'interactions-only' not in sys.argv else []):
            ctx = new_context(browser, w, h)
            page = ctx.new_page()
            watch(page)
            vrep = {}
            for name, path in PAGES.items():
                page.goto(BASE + path, wait_until='load')
                done = settle(page)
                st = page.evaluate(STATE_JS)
                st['animSettledMs'] = done
                st['contrast'] = page.evaluate(CONTRAST_JS)
                vrep[name] = st
                page.screenshot(path=str(SHOTS / f'{vp}-{name}.png'), full_page=False)
            report['viewports'][vp] = vrep
            d = vrep['dashboard']
            check(f'[{vp}] taşma yok (4 sayfa)', all(v['overflowX'] <= 0 for v in vrep.values()), {k: v['overflowX'] for k, v in vrep.items()})
            check(f'[{vp}] kontrast ihlali yok (4 sayfa)', all(not v['contrast'] for v in vrep.values()), {k: v['contrast'][:3] for k, v in vrep.items() if v['contrast']})
            check(f'[{vp}] Genel Bakış 10/10 bölüm Ready', d['sections'].count('Ready') == 10, d['sections'])
            check(f'[{vp}] sayaçların son metni = sunucu değeri', all(c['shown'] == c['truth'] and c['visible'] for c in d['counters']), d['counters'])
            check(f'[{vp}] 2 grafik, 2 Chart.js nesnesi', d['chartIds'] == ['dashboard-trend', 'dashboard-status'] and d['chartJsInstances'] == 2, [d['chartIds'], d['chartJsInstances']])
            check(f'[{vp}] üst çubuk görünür', d['topnavVisible'])
            if w <= 390:
                check(f'[{vp}] trend eksen başlığı dar tuvalde gizli (çakışma yok)', d['trendAxisTitle'] is False, [d['trendWidth'], d['trendAxisTitle']])
            ctx.close()

        # ---------- B. Etkileşimler (1440 × 900) ----------
        # B1 + B2. Açılış ve KPI sayacı (kayıtlı)
        ctx = new_context(browser, video=True)
        page = ctx.new_page()
        watch(page)
        page.goto(BASE + '/?range=ytd', wait_until='commit')
        page.wait_for_selector('[data-zn-count]')
        early = page.evaluate("() => [...document.querySelectorAll('.zn-stagger > *')].map(e => +getComputedStyle(e).opacity.slice(0, 4))")
        samples = sample_counter(page, 1100, 16)  # ekran görüntüsünden ÖNCE: görüntü alma kareleri geciktirir
        page.screenshot(path=str(SHOTS / 'b1-acilis-son.png'))
        settled_ms = settle(page)
        fcp = page.evaluate("() => { const e = performance.getEntriesByName('first-contentful-paint')[0]; return e ? e.startTime : null; }")
        truth = page.evaluate("() => document.querySelector('[data-zn-count]').nextElementSibling.textContent.trim()")
        vals = [num(s) for s in samples if num(s) is not None]
        check('B1 açılış: bölümler sırayla giriyor (ilk karede kısmen saydam)', any(o < 1 for o in early), early)
        anim_after_fcp = round(settled_ms - fcp) if settled_ms and fcp else None
        check('B1 açılış: animasyonlar ilk boyamadan sonra ~1,2 sn içinde bitiyor (sayaç 750 ms + sıralı giriş)', anim_after_fcp is not None and 0 < anim_after_fcp < 1200,
              {'fcp_ms': round(fcp) if fcp else None, 'animasyon_bitti_ms': round(settled_ms), 'fcp_sonrasi_ms': anim_after_fcp, 'not': 'video kaydı açık'})
        check('B2 KPI sayacı: ara değerler artan, Türkçe biçim, son = sunucu', vals == sorted(vals) and len(set(samples)) > 3 and samples[-1] == truth
              and all(re.fullmatch(r'[\d.]+', s) for s in samples), {'ilk': samples[:4], 'son': samples[-1], 'farkli': len(set(samples))})
        fmt = page.evaluate("""() => { const f = ZN.counters.format; return [f(671898,'int'), f(1234,'int'), f(0,'int'), f(7515908889.11,'currency0'),
            f(12575.41,'currency2'), f(-1234.5,'currency2'), f(22.38,'percent'), f(68.6448,'percent',2)]; }""")
        check('B2 sayaç biçimleri (TrFormat ile aynı)', fmt == ['671.898', '1.234', '0', '₺7.515.908.889', '₺12.575,41', '₺-1.234,50', '%22,38', '%68,64'], fmt)

        # B3. Tarih filtresi (hemen geri bildirim + önceki gerçek değerden sayaç + grafik geçişi)
        before_vals = page.evaluate("() => [...document.querySelectorAll('[data-zn-count]')].map(e => e.textContent.trim())")
        # Geri bildirim tıklamadan hemen sonra (gezinme bitmeden) sayfa içinde okunur ve sessionStorage'a yazılır:
        # sunucu hızlı yanıt verdiğinde Playwright okumadan sayfa değişebiliyor.
        page.evaluate("""() => document.addEventListener('click', () => setTimeout(() => sessionStorage.setItem('zn-test-fb', JSON.stringify({
            pending: !!document.querySelector('.zn-pill.is-pending'),
            progress: !!document.querySelector('.zn-progress.is-active'),
            busy: document.querySelectorAll('[data-zn-section][aria-busy="true"]').length })), 0), { capture: true, once: true })""")
        page.click('[data-zn-pill-nav] a:has-text("Son 30 Gün")', no_wait_after=True)
        page.wait_for_url('**/?range=30d')
        page.wait_for_selector('[data-zn-count]')
        fb = json.loads(page.evaluate("() => { const v = sessionStorage.getItem('zn-test-fb'); sessionStorage.removeItem('zn-test-fb'); return v || 'null'; }"))
        check('B3 filtre tıklaması: hap hemen "seçiliyor", ilerleme çizgisi, 10 bölüm meşgul', fb is not None and fb['pending'] and fb['progress'] and fb['busy'] == 10, fb)
        first_after = page.evaluate("() => document.querySelector('[data-zn-count]').textContent.trim()")
        samples30 = sample_counter(page, 900)
        settle(page)
        st = page.evaluate(STATE_JS)
        check('B3 yeni sayfa aynı sayfa modunda (sıralı giriş yerine tazelenme)', 'zn-same-page' in st['htmlClass'], st['htmlClass'])
        check('B3 sayaç ÖNCEKİ gerçek değerden başlıyor (sıfırdan değil)', num(first_after) is not None and num(first_after) >= num(before_vals[0]) * 0.5,
              {'onceki_son': before_vals[0], 'yeni_ilk_kare': first_after, 'yeni_son': samples30[-1]})
        check('B3 sayaç son değeri = sunucu (30 gün)', all(c['shown'] == c['truth'] for c in st['counters']), [c['shown'] for c in st['counters']])
        morph = page.evaluate("() => { const c = ZN.charts.instances['dashboard-status']; const cfg = JSON.parse(document.getElementById('dashboard-status').getAttribute('data-zn-chart')); return [c.data.datasets[0].data, cfg.data.datasets[0].data]; }")
        check('B4 grafik güncellemesi: son veri = sunucu yapılandırması', morph[0] == morph[1], morph)
        check('B4 Chart.js nesnesi birikmiyor (2)', st['chartJsInstances'] == 2, st['chartJsInstances'])
        page.screenshot(path=str(SHOTS / 'b3-filtre-son-30-gun.png'))

        # B4. Lejant + ipucu
        btn = page.locator('[data-zn-legend-for="dashboard-trend"][data-zn-dataset="1"]')
        btn.click()
        page.wait_for_timeout(50)
        leg = page.evaluate("() => [document.querySelector('[data-zn-legend-for=\"dashboard-trend\"][data-zn-dataset=\"1\"]').getAttribute('aria-pressed'), ZN.charts.instances['dashboard-trend'].isDatasetVisible(1)]")
        btn.click()
        page.wait_for_timeout(50)
        leg2 = page.evaluate("() => ZN.charts.instances['dashboard-trend'].isDatasetVisible(1)")
        check('B4 lejant: seriyi gizler/gösterir (aria-pressed)', leg == ['false', False] and leg2 is True, [leg, leg2])
        box = page.locator('#dashboard-trend').bounding_box()
        page.mouse.move(box['x'] + box['width'] * 0.85, box['y'] + box['height'] * 0.6)
        page.wait_for_timeout(400)
        tip = page.evaluate("() => ZN.charts.instances['dashboard-trend'].tooltip.opacity")
        check('B4 ipucu fareyle beliriyor', tip > 0, tip)
        save_video(ctx, page, '01-acilis-sayac-filtre-grafik')

        # B5 + B11 + B12. Sayfa geçişi, hızlı ardışık gezinme, geri/ileri (kayıtlı)
        ctx = new_context(browser, video=True)
        page = ctx.new_page()
        watch(page)
        page.goto(BASE + '/', wait_until='load')
        settle(page)
        vt_supported = page.evaluate("() => CSS.supports('view-transition-name: none') && 'onpagereveal' in window")
        page.click('aside[data-zn-sidebar] a:has-text("Sipariş Yönetimi")')
        page.wait_for_url('**/Orders')
        settle(page)
        st = page.evaluate(STATE_JS)
        ind = page.evaluate("() => { const i = document.querySelector('aside[data-zn-sidebar] .zn-nav-indicator'); return i ? i.closest('a').textContent.trim() : null; }")
        check('B5 sayfa geçişi: View Transitions destekleniyor ve geçiş oldu', vt_supported and st['viewTransitionOnReveal'] is True, [vt_supported, st['viewTransitionOnReveal']])
        check('B5 aktif menü göstergesi yeni sayfada (Sipariş Yönetimi)', ind is not None and 'Sipariş Yönetimi' in ind, ind)
        page.go_back()
        page.wait_for_url(BASE + '/')
        settle(page)
        st_back = page.evaluate(STATE_JS)
        check('B12 geri: Genel Bakış, URL doğru, yükleniyor katmanı açık kalmıyor', st_back['url'] == '/' and st_back['busy'] == 0, [st_back['url'], st_back['busy']])
        page.go_forward()
        page.wait_for_url('**/Orders')
        check('B12 ileri: Sipariş Yönetimi', page.evaluate("() => location.pathname") == '/Orders')
        page.go_back()
        page.wait_for_url(BASE + '/')
        settle(page)
        for label in ['Son 30 Gün', 'Son 7 Gün', 'Son 90 Gün', 'Son 365 Gün']:
            page.click(f'[data-zn-pill-nav] a:has-text("{label}")', no_wait_after=True)
            page.wait_for_timeout(45)
        page.wait_for_url('**/?range=365d')
        settle(page)
        rapid = page.evaluate(STATE_JS)
        active = page.evaluate("() => document.querySelector('[data-zn-pill-nav] [aria-current=\"true\"]').textContent.trim()")
        ref = browser.new_context(ignore_https_errors=True).new_page()
        ref.goto(BASE + '/?range=365d', wait_until='load')
        ref_vals = ref.evaluate("() => [...document.querySelectorAll('[data-zn-count] + .sr-only')].map(e => e.textContent.trim())")
        ref.context.close()
        check('B11 hızlı ardışık filtre: SON tıklama kazanır, değerler doğrudan yüklemeyle aynı', active == 'Son 365 Gün' and [c['shown'] for c in rapid['counters']] == ref_vals,
              {'aktif': active, 'ekran': [c['shown'] for c in rapid['counters']], 'referans': ref_vals})
        save_video(ctx, page, '02-sayfa-gecisi-geri-ileri-hizli-filtre')

        # B6. Kenar çubuğu daralt/genişlet (kayıtlı)
        ctx = new_context(browser, 1280, 800, video=True)
        page = ctx.new_page()
        watch(page)
        page.goto(BASE + '/', wait_until='load')
        settle(page)
        w0 = page.evaluate("() => document.querySelector('aside[data-zn-sidebar]').getBoundingClientRect().width")
        page.click('[data-zn-sidebar-toggle]')
        page.wait_for_timeout(450)
        st1 = page.evaluate("""() => ({ w: document.querySelector('aside[data-zn-sidebar]').getBoundingClientRect().width,
            pad: getComputedStyle(document.querySelector('.zn-shell')).paddingLeft, cookie: document.cookie,
            expanded: document.querySelector('[data-zn-sidebar-toggle]').getAttribute('aria-expanded'),
            labelsForSR: [...document.querySelectorAll('aside[data-zn-sidebar] .zn-nav-label')].map(e => e.textContent.trim()) })""")
        page.screenshot(path=str(SHOTS / 'b6-kenar-cubugu-kompakt-1280.png'))
        page.hover('aside[data-zn-sidebar] a:has-text("Satış Analitiği")')
        page.wait_for_timeout(300)
        tipv = page.evaluate("() => { const a = [...document.querySelectorAll('aside[data-zn-sidebar] a')].find(x => x.textContent.includes('Satış Analitiği')); const s = getComputedStyle(a, '::after'); return [s.content, s.opacity]; }")
        page.screenshot(path=str(SHOTS / 'b6-kompakt-ipucu.png'))
        page.reload(wait_until='domcontentloaded')
        first_class = page.evaluate("() => document.documentElement.className")
        settle(page)
        page.click('[data-zn-sidebar-toggle]')
        page.wait_for_timeout(450)
        w2 = page.evaluate("() => document.querySelector('aside[data-zn-sidebar]').getBoundingClientRect().width")
        check('B6 kenar çubuğu daralıyor (256 → 76 px), içerik genişliyor, çerez yazılıyor', round(w0) == 256 and round(st1['w']) == 76 and st1['pad'] == '76px' and 'zn-sidebar=compact' in st1['cookie'] and st1['expanded'] == 'false', st1)
        check('B6 kompakt modda menü adları ekran okuyucuda kalıyor', st1['labelsForSR'][:3] == ['Genel Bakış', 'Sipariş Yönetimi', 'Satış Analitiği'], st1['labelsForSR'])
        check('B6 kompakt ipucu fareyle görünüyor', '"Satış Analitiği"' in tipv[0] and float(tipv[1]) > 0.9, tipv)
        check('B6 tercih yeniden yüklemede İLK çizimde uygulanıyor (sunucu)', 'zn-sidebar-compact' in first_class, first_class)
        check('B6 genişlet geri dönüyor', round(w2) == 256, w2)
        save_video(ctx, page, '03-kenar-cubugu-daralt-genislet')

        # B7. Kart etkileşimleri
        ctx = new_context(browser)
        page = ctx.new_page()
        watch(page)
        page.goto(BASE + '/', wait_until='load')
        settle(page)
        page.hover('[data-kpi-state]')
        page.wait_for_timeout(350)
        kpi = page.evaluate("() => { const c = getComputedStyle(document.querySelector('[data-kpi-state]')); return [c.transform, c.cursor]; }")
        page.hover('[data-api-status]')
        page.wait_for_timeout(350)
        api = page.evaluate("() => getComputedStyle(document.querySelector('a[data-api-status]')).transform")
        check('B7 statik KPI kartı tıklanabilir gibi davranmıyor (yükselme/el imleci yok)', kpi[0] in ('none', 'matrix(1, 0, 0, 1, 0, 0)') and kpi[1] != 'pointer', kpi)
        check('B7 tıklanabilir kart (API durumu) fareyle yükseliyor', api != 'none' and '-2' in api, api)

        # Klavye: hap navigasyonu ve açılır menü
        page.focus('[data-zn-pill-nav] .zn-pill[aria-current="true"]')
        page.keyboard.press('ArrowRight')
        moved = page.evaluate("() => document.activeElement.textContent.trim()")
        page.keyboard.press('Home')
        home = page.evaluate("() => document.activeElement.textContent.trim()")
        outline = page.evaluate("() => getComputedStyle(document.activeElement).outlineStyle")
        check('B13 klavye: hap navigasyonu ← → Home, odak halkası görünür', moved == 'Tüm Veri' and home == 'Bugün' and outline != 'none', [moved, home, outline])
        page.focus('[data-zn-range-picker] > summary')
        page.keyboard.press('Enter')
        page.wait_for_timeout(300)
        opened = page.evaluate("() => document.querySelector('[data-zn-range-picker]').open")
        page.keyboard.press('Escape')
        page.wait_for_timeout(300)
        closed = page.evaluate("() => [document.querySelector('[data-zn-range-picker]').open, document.activeElement.tagName]")
        check('B13 açılır tarih seçici: Enter açar, Esc kapatır, odak summary\'ye döner', opened is True and closed == [False, 'SUMMARY'], [opened, closed])

        # Dinleyici birikmesi ve grafik temizliği
        acc = page.evaluate("""() => { const before = ZN.motion.boundKeys().length; ZN.motion.init(); ZN.motion.init();
            const afterInit = ZN.motion.boundKeys().length; ZN.motion.teardown(); const afterTeardown = ZN.motion.boundKeys().length;
            ZN.motion.init(); const reinit = ZN.motion.boundKeys().length;
            ZN.charts.renderAll(); ZN.charts.renderAll(); return { before, afterInit, afterTeardown, reinit, charts: Object.keys(Chart.instances).length }; }""")
        check('B14 tekrar başlatmada dinleyici birikmiyor; temizlik hepsini söküyor; grafik nesnesi 2 kalıyor',
              acc['afterInit'] == acc['before'] and acc['afterTeardown'] == 0 and acc['reinit'] == acc['before'] and acc['charts'] == 2, acc)
        ctx.close()

        # B8. Mobil menü (390) (kayıtlı)
        ctx = new_context(browser, 390, 844, video=True)
        page = ctx.new_page()
        watch(page)
        page.goto(BASE + '/', wait_until='load')
        settle(page)
        page.click('[data-zn-drawer-open="zn-mobile-nav"]')
        page.wait_for_timeout(40)
        mid = page.evaluate("() => getComputedStyle(document.querySelector('#zn-mobile-nav [data-zn-panel]')).transform")
        page.wait_for_timeout(450)
        op = page.evaluate("""() => ({ state: ZN.drawer.state('zn-mobile-nav'), t: getComputedStyle(document.querySelector('#zn-mobile-nav [data-zn-panel]')).transform,
            focusIn: document.getElementById('zn-mobile-nav').contains(document.activeElement),
            expanded: document.querySelector('[data-zn-drawer-open="zn-mobile-nav"]').getAttribute('aria-expanded') })""")
        page.screenshot(path=str(SHOTS / 'b8-mobil-menu-acik-390.png'))
        page.keyboard.press('Escape')
        page.wait_for_timeout(30)
        closing = page.evaluate("() => ZN.drawer.state('zn-mobile-nav')")
        page.wait_for_timeout(400)
        cl = page.evaluate("""() => ({ state: ZN.drawer.state('zn-mobile-nav'), hidden: document.getElementById('zn-mobile-nav').classList.contains('hidden'),
            focusBack: document.activeElement.getAttribute('data-zn-drawer-open') })""")
        # Kapanırken yeniden aç: tutarlı "open"
        page.click('[data-zn-drawer-open="zn-mobile-nav"]')
        page.wait_for_timeout(450)
        page.keyboard.press('Escape')
        page.wait_for_timeout(20)
        page.evaluate("() => ZN.drawer.open('zn-mobile-nav')")
        page.wait_for_timeout(450)
        re_open = page.evaluate("() => [ZN.drawer.state('zn-mobile-nav'), document.getElementById('zn-mobile-nav').classList.contains('hidden'), document.getElementById('zn-mobile-nav').classList.contains('is-open')]")
        page.keyboard.press('Escape')
        page.wait_for_timeout(450)
        check('B8 mobil menü kayarak açılıyor, odak içeride, aria-expanded', mid != 'none' and op['state'] == 'open' and op['t'] == 'none' and op['focusIn'] and op['expanded'] == 'true', {'ara': mid, **op})
        check('B8 Esc: kapanış animasyonu → kapalı, odak açan düğmeye dönüyor', closing == 'closing' and cl == {'state': 'closed', 'hidden': True, 'focusBack': 'zn-mobile-nav'}, [closing, cl])
        check('B8 kapanırken yeniden açma: durum tutarlı (open, görünür)', re_open == ['open', False, True], re_open)
        save_video(ctx, page, '04-mobil-menu-390')

        # B10. Hareketi azalt — sistem tercihi
        ctx = new_context(browser, reduced=True)
        page = ctx.new_page()
        watch(page)
        page.goto(BASE + '/', wait_until='load')
        page.wait_for_timeout(30)
        red = page.evaluate("""() => ({ running: document.getAnimations().filter(a => a.playState === 'running' && a.effect.getComputedTiming().duration > 5).length,
            counters: [...document.querySelectorAll('[data-zn-count]')].map(e => [e.textContent.trim(), e.nextElementSibling.textContent.trim(), getComputedStyle(e).visibility]),
            chartAnim: ZN.charts.instances['dashboard-trend'].options.animation, toggleDisabled: document.querySelector('[data-zn-motion-toggle]').disabled,
            opacity: [...document.querySelectorAll('.zn-stagger > *')].map(e => getComputedStyle(e).opacity) })""")
        check('B10 hareketi azalt (sistem): süren animasyon yok, içerik tam görünür', red['running'] == 0 and all(o == '1' for o in red['opacity']), {'running': red['running'], 'opacity': red['opacity']})
        check('B10 hareketi azalt (sistem): sayaçlar hemen son değer, grafik animasyonsuz', all(a == b and v == 'visible' for a, b, v in red['counters']) and red['chartAnim'] is False, [red['counters'], red['chartAnim']])
        check('B10 sistem tercihi varken düğme pasif ve açıklamalı', red['toggleDisabled'] is True)
        page.screenshot(path=str(SHOTS / 'b10-hareketi-azalt-sistem.png'))
        ctx.close()

        # B10b. Hareketi azalt — kullanıcı düğmesi
        ctx = new_context(browser)
        page = ctx.new_page()
        watch(page)
        page.goto(BASE + '/', wait_until='load')
        settle(page)
        page.click('[data-zn-motion-toggle]')
        page.wait_for_timeout(50)
        ub = page.evaluate("() => [document.documentElement.classList.contains('zn-reduce-motion'), document.querySelector('[data-zn-motion-toggle]').getAttribute('aria-pressed'), document.cookie]")
        page.goto(BASE + '/?range=90d', wait_until='domcontentloaded')
        srv = page.evaluate("() => document.documentElement.className")
        page.wait_for_timeout(30)
        rc = page.evaluate("() => [...document.querySelectorAll('[data-zn-count]')].every(e => e.textContent.trim() === e.nextElementSibling.textContent.trim())")
        page.click('[data-zn-motion-toggle]')
        ub2 = page.evaluate("() => [document.documentElement.classList.contains('zn-reduce-motion'), document.cookie.includes('zn-motion=reduce')]")
        check('B10 hareketi azalt (kullanıcı düğmesi): sınıf + aria-pressed + çerez', ub[0] and ub[1] == 'true' and 'zn-motion=reduce' in ub[2], ub)
        check('B10 kullanıcı tercihi sonraki sayfada sunucudan geliyor; sayaçlar hemen son değer', 'zn-reduce-motion' in srv and rc, [srv, rc])
        check('B10 düğme geri açıyor', ub2 == [False, False], ub2)
        ctx.close()

        # B15. Bileşen kataloğu: modal + çekmece + akordeon (Development)
        ctx = new_context(browser)
        page = ctx.new_page()
        watch(page)
        page.goto(BASE + '/Components', wait_until='load')
        settle(page)
        page.click('[data-zn-drawer-open="cat-modal-demo"]')
        page.wait_for_timeout(450)
        mo = page.evaluate("() => [ZN.drawer.state('cat-modal-demo'), getComputedStyle(document.querySelector('#cat-modal-demo [data-zn-panel]')).opacity, document.getElementById('cat-modal-demo').contains(document.activeElement)]")
        page.screenshot(path=str(SHOTS / 'b15-modal.png'))
        page.keyboard.press('Escape')
        page.wait_for_timeout(450)
        mc = page.evaluate("() => [ZN.drawer.state('cat-modal-demo'), document.activeElement.getAttribute('data-zn-drawer-open')]")
        page.click('[data-zn-drawer-open="cat-drawer-demo"]')
        page.wait_for_timeout(450)
        dr = page.evaluate("() => [ZN.drawer.state('cat-drawer-demo'), getComputedStyle(document.querySelector('#cat-drawer-demo [data-zn-panel]')).transform]")
        on_top = page.evaluate("() => { const e = document.elementFromPoint(20, 200); const d = e && e.closest('[data-zn-drawer]'); return d ? d.id : (e ? e.tagName + '.' + e.className.toString().slice(0, 30) : null); }")
        check('B15 açık çekmece kenar çubuğunun ve üst çubuğun ÜSTÜNDE (yığılma bağlamı)', on_top == 'cat-drawer-demo', on_top)
        page.screenshot(path=str(SHOTS / 'b15-cekmece.png'))
        page.click('#cat-drawer-demo .zn-backdrop', position={'x': 20, 'y': 200})
        page.wait_for_timeout(450)
        dc = page.evaluate("() => ZN.drawer.state('cat-drawer-demo')")
        page.click('[data-zn-accordion] > summary')
        page.wait_for_timeout(60)
        acc_mid = page.evaluate("() => document.querySelector('[data-zn-accordion]').getBoundingClientRect().height")
        page.wait_for_timeout(400)
        acc_end = page.evaluate("() => [document.querySelector('[data-zn-accordion]').open, document.querySelector('[data-zn-accordion]').getBoundingClientRect().height]")
        check('B15 modal: ölçek+solma ile açılır, odak içeride; Esc kapatır, odak düğmeye döner', mo[0] == 'open' and mo[1] == '1' and mo[2] and mc == ['closed', 'cat-modal-demo'], [mo, mc])
        check('B15 çekmece: sağdan kayar; arka plana tıklama kapatır', dr == ['open', 'none'] and dc == 'closed', [dr, dc])
        check('B15 akordeon açılıyor (yükseklik geçişli)', acc_end[0] is True and acc_end[1] > acc_mid, [acc_mid, acc_end])
        ctx.close()

    else:  # apidown
        ctx = new_context(browser, video=True)
        page = ctx.new_page()
        watch(page)
        resp = page.goto(BASE + '/', wait_until='load')
        settle(page)
        st = page.evaluate(STATE_JS)
        st['contrast'] = page.evaluate(CONTRAST_JS)
        icons = page.evaluate("() => [...document.querySelectorAll('[data-state=\"Unavailable\"] > .zn-state-icon')].map(e => getComputedStyle(e).animationName)")
        retries = page.locator('.zn-retry').count()
        page.screenshot(path=str(SHOTS / 'b9-api-kapali-1440.png'), full_page=True)
        page.evaluate("""() => document.addEventListener('click', () => setTimeout(() => sessionStorage.setItem('zn-test-rl', JSON.stringify([
            document.querySelector('.zn-retry').classList.contains('is-loading'),
            document.querySelectorAll('[data-zn-section][aria-busy="true"]').length])), 0), { capture: true, once: true })""")
        with page.expect_navigation(wait_until='load'):
            page.locator('.zn-retry').first.click()
        settle(page)
        rl = json.loads(page.evaluate("() => sessionStorage.getItem('zn-test-rl') || 'null'"))
        report['viewports']['1440x900'] = {'dashboard': st}
        check('B9 API kapalı: sayfa açılıyor (HTTP 200)', resp.status == 200, resp.status)
        check('B9 API kapalı: 10/10 bölüm "Bağlantı yok"', st['sections'].count('Unavailable') == 10, st['sections'])
        check('B9 API kapalı: sahte sayı animasyonu yok (sayaç 0)', len(st['counters']) == 0, st['counters'])
        check('B9 durum ikonu girişi + tek seferlik hata geri bildirimi', len(icons) > 0 and all('zn-nudge' in n for n in icons), icons)
        check('B9 "Tekrar dene" var ve tıklanınca yeniden istiyor (meşgul + dönen ikon)', retries >= 5 and rl is not None and rl[0] and rl[1] == 10, [retries, rl])
        check('B9 API kapalı: kontrast ihlali yok', not st['contrast'], st['contrast'][:3])
        save_video(ctx, page, '05-api-kapali-tekrar-dene')

    browser.close()

# Genel kontroller
check('Konsol hatası yok', not report['console_errors'], report['console_errors'][:5])
check('Sayfa (JS) hatası yok', not report['page_errors'], report['page_errors'][:5])
check('Dış kaynak isteği yok (CDN yok)', not report['external_requests'], report['external_requests'][:5])
if MODE == 'live':
    check('Tarayıcıdan API\'ye doğrudan istek yok', not report['api_requests_from_browser'], report['api_requests_from_browser'][:5])
tmp = RECS / '_tmp'
if tmp.exists():
    for f in tmp.iterdir():
        f.unlink()
    tmp.rmdir()

report['finished'] = time.strftime('%Y-%m-%d %H:%M:%S')
report['summary'] = {'total': len(report['checks']), 'passed': sum(c['passed'] for c in report['checks'])}
name = 'browser-validation.json' if MODE == 'live' else 'browser-validation-apidown.json'
(OUT / name).write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
print(f"\n{report['summary']['passed']}/{report['summary']['total']} kontrol geçti → {OUT / name}")
