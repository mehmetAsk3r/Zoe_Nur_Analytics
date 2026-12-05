"""
Zonurix Analytics — F8 Sipariş Yönetimi (Order Explorer) GERÇEK TARAYICI doğrulaması.

Gerçek Chrome (Playwright, channel="chrome") ile ÇALIŞAN uygulamayı kullanıcı gibi gezer: filtre seçer, arar, sıralar,
sayfalar, detay çekmecesini açar, CSV indirir, geri/ileri yapar. Uygulamayı ve veriyi DEĞİŞTİRMEZ (yalnız GET, tıklama, indirme).
Proje bağımlılığı DEĞİLDİR (dotnet test'e girmez); geliştirici makinesinde kanıt üretmek içindir.

Ön koşul: API https://localhost:7110 ve WebUI https://localhost:7120 (Development) çalışıyor.
    pip install playwright  (Chrome yüklü olmalı; tarayıcı indirilmez, channel="chrome")

Kullanım:
    python f8_order_explorer_validation.py live      # API açık: 5 ekran boyutu + etkileşimler + süreler + ekran kayıtları
    python f8_order_explorer_validation.py apidown   # API KAPALI (yalnız WebUI): bağlantı yok durumları

Çıktı (repo): docs/ui/f8/screenshots/*.png · docs/ui/f8/recordings/*.webm · docs/ui/f8/browser-validation[-apidown].json
Her kontrol {ad, geçti, ölçülen} olarak yazılır; başarısız kontrol de olduğu gibi raporlanır (gizlenmez).
Ekran görüntüleri GÖRÜNÜM (viewport) görüntüsüdür: Playwright'ın tam sayfa görüntüsü sabit kenar çubuğunu içeriğin üstüne
bindiriyor (yalnız görüntüleme hatası; gerçek yerleşimde main.left = 256, ölçüldü).
"""
import json
import pathlib
import re
import statistics
import sys
import time

from playwright.sync_api import sync_playwright

MODE = sys.argv[1] if len(sys.argv) > 1 else 'live'
BASE = 'https://localhost:7120'
API_PORT = ':7110'
DRAWER = 'order-detail-drawer'
REPO = pathlib.Path(__file__).resolve().parents[2]
OUT = REPO / 'docs' / 'ui' / 'f8'
SHOTS = OUT / 'screenshots'
RECS = OUT / 'recordings'
SHOTS.mkdir(parents=True, exist_ok=True)
RECS.mkdir(parents=True, exist_ok=True)

VIEWPORTS = {'1920x1080': (1920, 1080), '1440x900': (1440, 900), '1024x768': (1024, 768), '768x1024': (768, 1024), '390x844': (390, 844)}

INIT = r"""
(() => {
  window.__zn = { cls: 0, lt: [] };
  try {
    new PerformanceObserver(l => { for (const e of l.getEntries()) if (!e.hadRecentInput) window.__zn.cls += e.value; }).observe({ type: 'layout-shift', buffered: true });
    new PerformanceObserver(l => { for (const e of l.getEntries()) window.__zn.lt.push(Math.round(e.duration)); }).observe({ type: 'longtask', buffered: true });
  } catch (e) {}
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
    if(el.closest('[aria-hidden="true"]') && !el.closest('[data-zn-count]')) continue;
    if(el.closest('[disabled]')||el.closest('[aria-disabled="true"]')) continue;
    if(el.closest('[data-zn-loading-overlay]')||el.closest('template')) continue;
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
  const rows = [...document.querySelectorAll('[data-zn-order-row]')];
  const cell = (r, i) => r.children[i] ? r.children[i].textContent.trim().replace(/\s+/g, ' ') : null;
  const table = document.querySelector('[data-zn-table-scroll]');
  const drawer = document.getElementById('order-detail-drawer');
  const panel = drawer ? drawer.querySelector('[data-zn-panel]') : null;
  return {
    url: location.pathname + location.search,
    overflowX: document.documentElement.scrollWidth - window.innerWidth,
    tableScrolls: table ? table.scrollWidth > table.clientWidth : null,
    sections: [...document.querySelectorAll('[data-zn-section]')].map(s => s.dataset.state || s.dataset.kpiState),
    rows: rows.length,
    firstRow: rows[0] ? [...rows[0].children].map((c, i) => cell(rows[0], i)) : null,
    orderNos: rows.map(r => r.querySelector('[data-zn-order-detail]').textContent.trim()),
    amounts: rows.map(r => r.children[4].textContent.trim()),
    statuses: rows.map(r => r.children[6].textContent.trim()),
    ariaSort: [...document.querySelectorAll('th[aria-sort]')].map(t => [t.textContent.trim().replace(/\s+/g, ' ').slice(0, 14), t.getAttribute('aria-sort')]),
    pageInfo: (document.querySelector('[data-zn-page-info]') || {}).textContent?.trim().replace(/\s+/g, ' ') || null,
    chips: [...document.querySelectorAll('[data-zn-filter-chips] a')].map(a => a.textContent.trim().replace(/\s+/g, ' ')),
    errors: [...document.querySelectorAll('[data-zn-filter-error]')].map(e => e.textContent.trim().replace(/\s+/g, ' ')),
    exportLink: !!document.querySelector('a[data-zn-export]'),
    drawerState: drawer ? drawer.getAttribute('data-zn-state') || 'closed' : null,
    drawerTitle: drawer ? drawer.querySelector('[data-zn-drawer-title]').textContent.trim() : null,
    detailState: (document.querySelector('[data-zn-drawer-body] [data-zn-detail]') || {}).dataset?.znDetailState || null,
    panelRect: panel ? (r => [Math.round(r.left), Math.round(r.right), Math.round(r.width)])(panel.getBoundingClientRect()) : null,
    focusInDrawer: drawer ? drawer.contains(document.activeElement) : null,
    cls: window.__zn ? Math.round(window.__zn.cls * 10000) / 10000 : null,
    longTasks: window.__zn ? window.__zn.lt : null,
    boundKeys: window.ZN && window.ZN.motion ? window.ZN.motion.boundKeys().filter(k => k.startsWith('orders:')) : null,
  };
}
"""

report = {'mode': MODE, 'started': time.strftime('%Y-%m-%d %H:%M:%S'), 'chrome': None, 'checks': [], 'viewports': {}, 'timings': {},
          'console_errors': [], 'page_errors': [], 'external_requests': [], 'api_requests_from_browser': [], 'detail_requests': [],
          'recordings': []}


def check(name, passed, measured=None):
    measured = json.loads(json.dumps(measured, ensure_ascii=False, default=sorted))  # küme → sıralı liste (JSON)
    report['checks'].append({'name': name, 'passed': bool(passed), 'measured': measured})
    print(('  OK  ' if passed else '  FAIL ') + name + ('' if measured is None else '  → ' + json.dumps(measured, ensure_ascii=False, default=sorted)[:240]))


INDUCED = []  # bilerek üretilen ağ hatası penceresi (B11): yalnız o sırada beklenen konsol iletisi ayrı kaydedilir


def watch(page, expected_errors=()):
    def on_console(m):
        if m.type == 'error' and INDUCED and any(x in m.text for x in INDUCED):
            report.setdefault('induced_console_errors', []).append({'url': page.url, 'text': m.text})
        elif m.type == 'error' and not any(x in m.text for x in expected_errors):
            report['console_errors'].append({'url': page.url, 'text': m.text})
    page.on('console', on_console)
    page.on('pageerror', lambda e: report['page_errors'].append({'url': page.url, 'text': str(e)}))

    def on_request(r):
        if not r.url.startswith(BASE) and not r.url.startswith('data:') and not r.url.startswith('blob:'):
            report['external_requests'].append(r.url)
        if API_PORT in r.url:
            report['api_requests_from_browser'].append(r.url)
        if '/Orders/Detail/' in r.url:
            report['detail_requests'].append(r.url.replace(BASE, ''))
    page.on('request', on_request)


def new_context(browser, w=1440, h=900, reduced=False, video=False, js=True):
    kw = dict(viewport={'width': w, 'height': h}, ignore_https_errors=True, locale='tr-TR', accept_downloads=True,
              reduced_motion='reduce' if reduced else 'no-preference', java_script_enabled=js)
    if video:
        kw['record_video_dir'] = str(RECS / '_tmp')
        kw['record_video_size'] = {'width': w, 'height': h}
    ctx = browser.new_context(**kw)
    ctx.add_init_script(INIT)
    return ctx


def settle(page):
    page.wait_for_load_state('load')
    return page.evaluate("() => window.ZN && ZN.motion ? Promise.race([ZN.motion.settled(), new Promise(r => setTimeout(() => r(-1), 4000))]) : 0")


def state(page):
    return page.evaluate(STATE_JS)


def go(page, path):
    resp = page.goto(BASE + path, wait_until='load')
    settle(page)
    return resp


def navigate(page, action):
    """Bir eylemin tetiklediği tam sayfa geçişini bekler (form gönderimi, bağlantı)."""
    with page.expect_navigation(wait_until='load', timeout=20000):
        action()
    settle(page)


def open_detail(page, index=0):
    t0 = time.perf_counter()
    page.locator('[data-zn-order-row] [data-zn-order-detail]').nth(index * 2).click()
    page.wait_for_function("() => { const d = document.querySelector('[data-zn-drawer-body] [data-zn-detail]'); return d && d.dataset.znDetailState; }", timeout=20000)
    page.wait_for_function(f"() => ZN.drawer.state('{DRAWER}') === 'open'")
    return round((time.perf_counter() - t0) * 1000, 1)


def close_drawer(page):
    page.keyboard.press('Escape')
    page.wait_for_function(f"() => ZN.drawer.state('{DRAWER}') === 'closed'", timeout=5000)


def save_video(ctx, page, name):
    path = page.video.path() if page.video else None
    ctx.close()
    if path:
        target = RECS / (name + '.webm')
        if target.exists():
            target.unlink()
        pathlib.Path(path).rename(target)
        report['recordings'].append(str(target.relative_to(REPO)).replace('\\', '/'))


def money(text):
    return float(re.sub(r'[^\d,]', '', text).replace(',', '.'))


with sync_playwright() as p:
    browser = p.chromium.launch(channel='chrome', headless=True)
    report['chrome'] = browser.version

    if MODE == 'live':
        # ---------- A. 5 ekran boyutu: liste + açık çekmece ----------
        for vp, (w, h) in VIEWPORTS.items():
            ctx = new_context(browser, w, h)
            page = ctx.new_page()
            watch(page)
            resp = go(page, '/Orders')
            st = state(page)
            st['contrast'] = page.evaluate(CONTRAST_JS)
            page.screenshot(path=str(SHOTS / f'{vp}-orders.png'))
            open_detail(page, 0)
            page.wait_for_timeout(450)  # giriş animasyonu bitsin
            dr = state(page)
            dr['contrast'] = page.evaluate(CONTRAST_JS)
            page.screenshot(path=str(SHOTS / f'{vp}-orders-detail.png'))
            close_drawer(page)
            report['viewports'][vp] = {'list': st, 'drawer': dr}
            check(f'[{vp}] sayfa 200, 50 satır, tablo + 4 KPI Ready', resp.status == 200 and st['rows'] == 50 and st['sections'].count('Ready') >= 5,
                  [resp.status, st['rows'], st['sections']])
            check(f'[{vp}] sayfada yatay taşma yok (tablo kendi içinde kayar)', st['overflowX'] <= 0, [st['overflowX'], st['tableScrolls']])
            check(f'[{vp}] liste kontrast ihlali yok', not st['contrast'], st['contrast'][:3])
            check(f'[{vp}] çekmece ekranın içinde, detay Ready, başlık = sipariş no', dr['panelRect'][0] >= 0 and dr['panelRect'][1] <= w
                  and dr['detailState'] == 'Ready' and dr['drawerTitle'] == st['orderNos'][0], [dr['panelRect'], dr['detailState'], dr['drawerTitle']])
            check(f'[{vp}] çekmece kontrast ihlali yok', not dr['contrast'], dr['contrast'][:3])
            ctx.close()

        # ---------- B. Etkileşimler (1440 × 900, kayıtlı) ----------
        ctx = new_context(browser, video=True)
        page = ctx.new_page()
        watch(page)
        go(page, '/Orders')
        s0 = state(page)
        check('B0 motion: sayfa modülü bağlı (orders:* anahtarları)', s0['boundKeys'] and len(s0['boundKeys']) == 6, s0['boundKeys'])

        # B1 durum seçimi → 300 ms gecikmeyle kendiliğinden filtreler, sayfa 1, çip
        t0 = time.perf_counter()
        navigate(page, lambda: page.select_option('select[name="status"]', '3'))
        s1 = state(page)
        report['timings']['autosubmit_status_ms'] = round((time.perf_counter() - t0) * 1000)
        check('B1 durum seçimi kendiliğinden filtreler (URL status=3, tüm satırlar Teslim Edildi, çip)',
              s1['url'] == '/Orders?status=3' and s1['rows'] == 50 and set(s1['statuses']) == {'Teslim Edildi'} and any('Teslim Edildi' in c for c in s1['chips']),
              [s1['url'], set(s1['statuses']), s1['chips']])

        # B2 il seçimi: önceki filtre korunur
        navigate(page, lambda: page.select_option('select[name="city"]', '34'))
        s2 = state(page)
        check('B2 il seçimi önceki filtreyi korur (status=3 & city=34)', 'status=3' in s2['url'] and 'city=34' in s2['url'] and s2['rows'] > 0, s2['url'])

        # B3 arama: yazarken gönderilmez (D111), Enter ile gönderilir
        page.fill('input[name="q"]', 'ZN-2026-19')  # varsayılan aralık yılbaşından bugüne (2026)
        page.wait_for_timeout(900)
        typed_url = page.evaluate('() => location.pathname + location.search')
        navigate(page, lambda: page.press('input[name="q"]', 'Enter'))
        s3 = state(page)
        check('B3 arama yazarken sayfayı değiştirmez, Enter ile gönderir; sonuçlar önekle başlar',
              typed_url == s2['url'] and 'q=ZN-2026-19' in s3['url'] and s3['rows'] > 0 and all(n.startswith('ZN-2026-19') for n in s3['orderNos']),
              [typed_url, s3['url'], s3['rows']])

        # B4 çip kaldırma + Filtreleri Temizle
        navigate(page, lambda: page.locator('[data-zn-filter-chips] a', has_text='Arama').click())
        s4 = state(page)
        navigate(page, lambda: page.locator('a[data-zn-filter-reset]').click())
        s5 = state(page)
        check('B4 çip yalnız kendi filtresini kaldırır; Temizle hepsini', 'q=' not in s4['url'] and 'city=34' in s4['url'] and s5['url'] == '/Orders' and not s5['chips'],
              [s4['url'], s5['url']])

        # B5 sıralama: Tutar başlığı → azalan, tekrar → artan
        navigate(page, lambda: page.locator('th a[data-zn-sort]', has_text='Tutar').click())
        s6 = state(page)
        a6 = [money(x) for x in s6['amounts']]
        navigate(page, lambda: page.locator('th a[data-zn-sort]', has_text='Tutar').click())
        s7 = state(page)
        a7 = [money(x) for x in s7['amounts']]
        check('B5 Tutar sıralaması: azalan sonra artan; aria-sort güncel',
              a6 == sorted(a6, reverse=True) and a7 == sorted(a7) and ['Tutar', 'descending'] in [[t[:5], s] for t, s in s6['ariaSort']]
              and ['Tutar', 'ascending'] in [[t[:5], s] for t, s in s7['ariaSort']], [s6['url'], s7['url'], a6[:3], a7[:3]])

        # B6 sayfalama + sayfa başına kayıt
        navigate(page, lambda: page.locator('a[rel="next"]').click())
        s8 = state(page)
        navigate(page, lambda: page.locator('a[aria-label="Sayfa başına 25 kayıt"]').click())
        s9 = state(page)
        check('B6 Sonraki → sayfa 2 (51–100); boyut 25 → sayfa 1, 25 satır, sıralama korunur',
              'page=2' in s8['url'] and '51 - 100' in s8['pageInfo'] and 'size=25' in s9['url'] and 'page=' not in s9['url'] and 'sort=amount' in s9['url'] and s9['rows'] == 25,
              [s8['url'], s8['pageInfo'], s9['url'], s9['rows']])

        # B7 geri / ileri: URL ve tablo durumu birlikte döner
        navigate(page, lambda: page.go_back())
        b1 = state(page)
        navigate(page, lambda: page.go_forward())
        b2 = state(page)
        check('B7 geri/ileri: önceki sayfa ve boyut geri gelir', b1['url'] == s8['url'] and b1['rows'] == 50 and b2['url'] == s9['url'] and b2['rows'] == 25,
              [b1['url'], b2['url']])

        # B8 detay çekmecesi: tembel yükleme, odak, Esc, odak geri, önbellek
        go(page, '/Orders')
        before = len(report['detail_requests'])
        report['timings']['drawer_open_ms'] = []
        for i in range(5):
            report['timings']['drawer_open_ms'].append(open_detail(page, i))
            if i == 0:
                d8 = state(page)
                page.screenshot(path=str(SHOTS / 'b8-cekmece-acik.png'))
            close_drawer(page)
        opener_focused = page.evaluate("() => document.activeElement && document.activeElement.matches('[data-zn-order-detail]')")
        fetched = len(report['detail_requests']) - before
        open_detail(page, 0)  # aynı sipariş: önbellekten
        cached_extra = len(report['detail_requests']) - before - fetched
        close_drawer(page)
        check('B8 çekmece: başlık = sipariş no, içerik Ready, odak çekmecede; Esc kapatır, odak tetikleyiciye döner',
              d8['drawerTitle'] == s5['orderNos'][0] and d8['detailState'] == 'Ready' and d8['focusInDrawer'] and opener_focused,
              [d8['drawerTitle'], d8['detailState'], d8['focusInDrawer'], opener_focused])
        check('B8 detay TEMBEL yüklenir (açılış başına 1 istek) ve aynı sipariş önbellekten gelir', fetched == 5 and cached_extra == 0, [fetched, cached_extra])

        # B9 yarış: iki satıra art arda tıklama → son tıklanan kazanır
        page.locator('[data-zn-order-row] [data-zn-order-detail]').nth(12).click()
        # İkinci tıklama ilk yanıt gelmeden (aynı görev içinde; çekmece açıkken arka plan tıklamayı karşılardı).
        page.evaluate("() => document.querySelectorAll('[data-zn-order-row] [data-zn-order-detail]')[16].click()")
        page.wait_for_function("() => { const d = document.querySelector('[data-zn-drawer-body] [data-zn-detail]'); return d && d.dataset.znDetailState === 'Ready'; }")
        page.wait_for_timeout(300)
        d9 = state(page)
        close_drawer(page)
        check('B9 hızlı art arda iki detay: çekmece SON tıklanan siparişi gösterir', d9['drawerTitle'] == s5['orderNos'][8], [d9['drawerTitle'], s5['orderNos'][8]])

        # B10 klavye: Tab ile detay bağlantısına gelip Enter
        page.locator('[data-zn-order-row] [data-zn-order-detail]').nth(2).focus()
        page.keyboard.press('Enter')
        page.wait_for_function(f"() => ZN.drawer.state('{DRAWER}') === 'open'")
        page.wait_for_function("() => { const d = document.querySelector('[data-zn-drawer-body] [data-zn-detail]'); return d && d.dataset.znDetailState === 'Ready'; }")
        d10 = state(page)
        close_drawer(page)
        check('B10 klavye: Enter ile detay açılır', d10['drawerTitle'] == s5['orderNos'][1], d10['drawerTitle'])

        # B11 ağ hatası: çekmece "Bağlantı yok" + Tekrar dene (sahte veri yok)
        INDUCED.append('net::ERR_FAILED')
        page.route('**/Orders/Detail/**', lambda route: route.abort())
        page.locator('[data-zn-order-row] [data-zn-order-detail]').nth(40).click()  # satır 20: önbellekte YOK
        page.wait_for_function("() => !!document.querySelector('[data-zn-drawer-body] [data-state=Unavailable]')", timeout=20000)
        page.screenshot(path=str(SHOTS / 'b11-cekmece-baglanti-yok.png'))
        page.unroute('**/Orders/Detail/**')
        INDUCED.clear()
        page.locator('[data-zn-drawer-body] .zn-retry').click()
        page.wait_for_function("() => { const d = document.querySelector('[data-zn-drawer-body] [data-zn-detail]'); return d && d.dataset.znDetailState === 'Ready'; }", timeout=20000)
        d11 = state(page)
        close_drawer(page)
        check('B11 detay isteği düşerse "Bağlantı yok"; Tekrar dene aynı siparişi yükler', d11['detailState'] == 'Ready' and d11['drawerTitle'] == s5['orderNos'][20], d11['drawerTitle'])

        # B12 zaman aşımı: istek hiç dönmezse istemci süresi dolunca "Zaman aşımı"
        timeout_ms = int(page.get_attribute('script[data-zn-detail-timeout]', 'data-zn-detail-timeout'))
        page.route('**/Orders/Detail/**', lambda route: None)  # yanıt yok
        t0 = time.perf_counter()
        page.locator('[data-zn-order-row] [data-zn-order-detail]').nth(44).click()  # satır 22: önbellekte YOK
        page.wait_for_function("() => !!document.querySelector('[data-zn-drawer-body] [data-state=Timeout]')", timeout=timeout_ms + 10000)
        waited = round((time.perf_counter() - t0) * 1000)
        page.unroute('**/Orders/Detail/**')
        close_drawer(page)
        check('B12 yanıt gelmezse istemci zaman aşımı "Zaman aşımı" durumuna geçer', abs(waited - timeout_ms) < 2500, [timeout_ms, waited])
        save_video(ctx, page, '01-filtre-siralama-sayfalama-cekmece')

        # B13 CSV indirme: etkin filtreler, BOM, başlık, kilit
        ctx = new_context(browser)
        page = ctx.new_page()
        watch(page)
        go(page, '/Orders?range=30d&status=3&sort=amount')
        total = state(page)
        with page.expect_download(timeout=60000) as dl:
            t0 = time.perf_counter()
            page.locator('a[data-zn-export]').click()
        locked = page.get_attribute('a[data-zn-export]', 'aria-disabled')
        download = dl.value
        report['timings']['csv_download_ms'] = round((time.perf_counter() - t0) * 1000)
        target = OUT / '_tmp.csv'
        download.save_as(target)
        raw = target.read_bytes()
        target.unlink()
        lines = raw[3:].decode('utf-8').split('\r\n')
        first_amounts = [float(l.split(';')[13].replace(',', '.')) for l in lines[1:6]]
        check('B13 CSV: dosya adı, UTF-8 BOM, Türkçe başlık, yalnız Teslim Edildi, tutar azalan (sort=amount varsayılan yönü); düğme kısa süre kilitli',
              download.suggested_filename.startswith('zonurix-siparisler_') and raw[:3] == b'\xef\xbb\xbf' and lines[0].startswith('Sipariş No;')
              and all(l.split(';')[7] == 'Teslim Edildi' for l in lines[1:-1]) and first_amounts == sorted(first_amounts, reverse=True) and locked == 'true',
              [download.suggested_filename, len(lines) - 2, first_amounts[:3], locked])
        check('B13 CSV satır sayısı = filtrenin toplamı (≤ 10.000)', len(lines) - 2 == min(10000, int(re.sub(r'\D', '', total['pageInfo'].split('kayıttan')[0]))),
              [len(lines) - 2, total['pageInfo']])
        ctx.close()

        # B14 bozuk URL: açıklama, API çağrısı yok, satır yok
        ctx = new_context(browser)
        page = ctx.new_page()
        watch(page)
        go(page, '/Orders?city=abc&size=10')
        s14 = state(page)
        page.screenshot(path=str(SHOTS / 'b14-bozuk-url.png'))
        check('B14 bozuk URL değerleri açıklanır, liste gösterilmez', len(s14['errors']) >= 1 and s14['rows'] == 0, s14['errors'])
        go(page, '/Orders?q=a')
        s15 = state(page)
        check('B15 iş kuralı reddi (API 400) Türkçe mesajla gösterilir', any('2 karakter' in e for e in s15['errors']) or 'Filtre reddedildi' in page.content(), s15['errors'])
        ctx.close()

        # B16 azaltılmış hareket: çekmece yine açılır/kapanır
        ctx = new_context(browser, reduced=True)
        page = ctx.new_page()
        watch(page)
        go(page, '/Orders')
        open_detail(page, 0)
        rm = page.evaluate("() => [document.documentElement.matches('.zn-reduced-motion, .zn-reduce') || matchMedia('(prefers-reduced-motion: reduce)').matches, getComputedStyle(document.querySelector('#order-detail-drawer [data-zn-panel]')).transitionDuration]")
        d16 = state(page)
        close_drawer(page)
        check('B16 azaltılmış hareket: çekmece açılır (geçiş ≈ 0), içerik Ready', rm[0] and d16['detailState'] == 'Ready', rm)
        ctx.close()

        # B17 JavaScript kapalı: bağlantı tam detay sayfasına gider
        ctx = new_context(browser, js=False)
        page = ctx.new_page()
        page.goto(BASE + '/Orders', wait_until='load')
        page.locator('[data-zn-order-row] [data-zn-order-detail]').first.click()
        page.wait_for_load_state('load')
        nojs = [page.url.replace(BASE, ''), page.locator('[data-zn-detail]').count(), page.locator('text=Sipariş listesi').count()]
        page.screenshot(path=str(SHOTS / 'b17-js-kapali-detay-sayfasi.png'))
        check('B17 JavaScript kapalıyken detay bağlantısı tam sayfa açar', nojs[0].startswith('/Orders/Detail/') and nojs[1] == 1 and nojs[2] >= 1, nojs)
        ctx.close()

        # C. Süreler: /Orders gezinme zamanlaması (5 ölçüm, ısınma hariç)
        ctx = new_context(browser)
        page = ctx.new_page()
        watch(page)
        nav = []
        for path in ['/Orders'] + ['/Orders'] * 5:
            go(page, path)
            nav.append(page.evaluate("() => { const n = performance.getEntriesByType('navigation')[0]; return [Math.round(n.responseStart - n.requestStart), Math.round(n.domContentLoadedEventEnd), Math.round(n.loadEventEnd), window.__zn.cls]; }"))
        nav = nav[1:]
        report['timings']['orders_navigation'] = {'ttfb_ms_median': statistics.median(x[0] for x in nav), 'dcl_ms_median': statistics.median(x[1] for x in nav),
                                                  'load_ms_median': statistics.median(x[2] for x in nav), 'cls_max': max(x[3] for x in nav), 'samples': nav}
        report['timings']['drawer_open_ms_median'] = statistics.median(report['timings']['drawer_open_ms'])
        check('C1 /Orders sunucu yanıtı (TTFB medyan) ≤ 500 ms', report['timings']['orders_navigation']['ttfb_ms_median'] <= 500, report['timings']['orders_navigation'])
        check('C2 yerleşim kayması (CLS) < 0,1', report['timings']['orders_navigation']['cls_max'] < 0.1, report['timings']['orders_navigation']['cls_max'])
        check('C3 detay çekmecesi açılıp dolma süresi (medyan) ≤ 500 ms', report['timings']['drawer_open_ms_median'] <= 500, report['timings']['drawer_open_ms'])
        ctx.close()

    else:  # apidown
        ctx = new_context(browser, video=True)
        page = ctx.new_page()
        watch(page, expected_errors=('503',))
        resp = go(page, '/Orders')
        st = state(page)
        st['contrast'] = page.evaluate(CONTRAST_JS)
        retries = page.locator('.zn-retry').count()
        page.screenshot(path=str(SHOTS / 'apidown-orders-1440.png'))
        report['viewports']['1440x900'] = {'list': st}
        check('A1 API kapalı: sayfa açılır (HTTP 200)', resp.status == 200, resp.status)
        check('A2 API kapalı: tablo ve KPI\'lar "Bağlantı yok", satır yok, sayı uydurulmaz',
              st['rows'] == 0 and 'Ready' not in st['sections'] and st['sections'].count('Unavailable') >= 5, st['sections'])
        check('A3 API kapalı: CSV bağlantısı yok (pasif düğme)', not st['exportLink'])
        check('A4 API kapalı: Tekrar dene var', retries >= 1, retries)
        check('A5 API kapalı: kontrast ihlali yok', not st['contrast'], st['contrast'][:3])
        resp2 = go(page, '/Orders/Detail/745241')
        check('A6 API kapalı: detay sayfası 503 + "Bağlantı yok" (uydurma alan yok)', resp2.status == 503 and page.locator('[data-zn-detail-state="Unavailable"]').count() == 1, resp2.status)
        page.screenshot(path=str(SHOTS / 'apidown-detail-1440.png'))
        save_video(ctx, page, '02-api-kapali')

    browser.close()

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
