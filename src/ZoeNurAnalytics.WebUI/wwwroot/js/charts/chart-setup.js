/*
 * Zonurix Analytics — Chart.js altyapısı (yerel: wwwroot/lib/chartjs, v4.6.2, MIT). CDN yok.
 *
 * Bileşen Ready durumunda <canvas data-zn-chart="{Chart.js yapılandırması JSON}"> üretir.
 * JSON Razor tarafından öznitelik olarak kodlanır; burada JSON.parse ile okunur (eval / innerHTML yok).
 * Yapılandırmadaki "zn" anahtarı Chart.js'e gitmez; buradaki biçimlendiricileri seçer:
 *   format: 'trend' → ₺ milyon / bin adet etiketleri, D-B çubuk degrade'si; inRange[i] false olan ay soluk
 *   format: 'donut' → ipucunda adet + pay (shares[i], sunucuda hesaplanmış)
 * Sayılar sunucuda hesaplanır; burada yalnız gösterim biçimi var.
 *
 * Hareket (F7.1, Motion Design System — süre/eğri ZN.motion token'larından; hareketi azaltta animasyon yok):
 *   - Çubuklar soldan sağa sırayla büyür, çizgi tabandan yükselir (giriş); halka döner + büyür.
 *   - Aynı sayfada filtre değişince (html.zn-same-page) grafik ÖNCEKİ gerçek değerlerinden yenilerine geçer — yalnız
 *     etiketler birebir aynıysa (aksi hâlde ay/etiket karışacağı için normal giriş). Önceki değerler sessionStorage'da.
 *   - Lejant düğmeleri ([data-zn-legend-for]) seriyi gizler/gösterir (aria-pressed); geçiş animasyonlu.
 *   - Dar alanda (< 520 px tuval) eksen başlıkları gizlenir: birimler tik etiketlerinde (₺…M, …B) ve lejantta zaten var
 *     (F7: 390 px'te döndürülmüş "₺ Milyon" tik etiketlerinin üstüne biniyordu).
 *   - Aynı tuval yeniden çizilirse eski Chart nesnesi YOK EDİLİR; sayfadan önbelleğe girmeden ayrılırken hepsi yok edilir.
 */
(function () {
  'use strict';

  if (typeof window.Chart === 'undefined') {
    console.warn('[ZN] Chart.js yüklenmedi.');
    return;
  }

  var Chart = window.Chart;

  // Stitch D-B token'ları ve grafik renkleri (lejant, donut ve trend görsellerinden).
  var palette = {
    blue: '#3B82F6',
    lavender: '#8B5CF6',
    mint: '#10B981',
    amber: '#F59E0B',
    rose: '#F43F5E',
    softBlue: '#93B4F5',
    softLavender: '#C4B5FD',
    text: '#64748b',      // on-surface-variant
    grid: '#e2e8f0',      // outline-variant
    title: '#1e293b',     // on-surface
  };

  Chart.defaults.font.family = '"Plus Jakarta Sans", sans-serif';
  Chart.defaults.font.size = 12;
  Chart.defaults.color = palette.text;
  Chart.defaults.borderColor = palette.grid;
  Chart.defaults.maintainAspectRatio = false;
  Chart.defaults.locale = 'tr-TR';
  Chart.defaults.plugins.legend.display = false; // lejant tasarımdaki gibi HTML'de (_ChartContainer)
  Chart.defaults.plugins.tooltip.backgroundColor = palette.title;
  Chart.defaults.plugins.tooltip.padding = 10;
  Chart.defaults.plugins.tooltip.cornerRadius = 8;

  var M = window.ZN && window.ZN.motion;
  function reduced() { return M ? M.reduced() : window.matchMedia('(prefers-reduced-motion: reduce)').matches; }
  function chartMs() { return M ? M.ms('dur-chart') : 750; }
  function fastMs() { return M ? M.ms('dur-fast') : 150; }
  var NARROW = 520; // px — bu tuval genişliğinin altında eksen başlıkları gizlenir

  // Varsayılan nesneler DEĞİŞTİRİLMEZ, yalnız alanları ayarlanır: Chart.defaults.animation'ı bütünüyle yeniden atamak
  // iç varsayılanları (ara değer hesaplayıcıları) siler ve "this._fn is not a function" hatası verir (F7.1'de ölçüldü).
  var baseAnimation = Chart.defaults.animation;
  function applyMotionDefaults() {
    if (reduced()) {
      Chart.defaults.animation = false;
      Chart.defaults.transitions.active.animation.duration = 0;
      Chart.defaults.plugins.tooltip.animation.duration = 0;
      return;
    }
    if (Chart.defaults.animation === false) { Chart.defaults.animation = baseAnimation; }
    Chart.defaults.animation.duration = chartMs();
    Chart.defaults.animation.easing = 'easeOutQuart';
    Chart.defaults.transitions.active.animation.duration = fastMs();   // hover vurgusu
    Chart.defaults.plugins.tooltip.animation.duration = fastMs();      // ipucu geçişi
  }
  applyMotionDefaults();

  var instances = {};
  var completed = {};

  var nf2 = new Intl.NumberFormat('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  var nf0 = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 0 });

  function pct(value) {
    return value === null || value === undefined ? '—' : '%' + nf2.format(value);
  }

  // D-B "Ciro" çubuğu: açık mavi → lavanta dikey degrade. Seçili aralık dışındaki aylar soluk (aynı renk, düşük opaklık).
  function barGradient(inRange) {
    return function (context) {
      var chart = context.chart;
      var area = chart.chartArea;
      var faded = inRange && inRange[context.dataIndex] === false;
      if (!area) { return faded ? 'rgba(147,180,245,0.35)' : palette.softBlue; }
      var g = chart.ctx.createLinearGradient(0, area.bottom, 0, area.top);
      g.addColorStop(0, faded ? 'rgba(147,180,245,0.30)' : palette.softBlue);
      g.addColorStop(1, faded ? 'rgba(196,181,253,0.30)' : palette.softLavender);
      return g;
    };
  }

  function applyTrend(config, zn, canvas) {
    var bar = config.data.datasets[0];
    var line = config.data.datasets[1];
    bar.backgroundColor = barGradient(zn.inRange);
    bar.hoverBackgroundColor = palette.blue;           // vurgu: üzerine gelinen ay
    line.pointHoverRadius = 5;
    line.pointHoverBorderWidth = 2;
    var opts = config.options = config.options || {};
    if (!reduced()) {
      // Giriş: aylar soldan sağa kısa aralıklarla; çizgi noktaları tabandan yükselir.
      var step = Math.max(20, Math.round(chartMs() / 24));
      opts.animation = {
        duration: chartMs(),
        easing: 'easeOutQuart',
        delay: function (ctx) { return ctx.type === 'data' && ctx.mode === 'default' ? ctx.dataIndex * step : 0; },
      };
      line.animations = {
        y: {
          type: 'number', // from undefined dönebilir (güncellemede) — ara değer hesaplayıcısı açıkça sayı
          duration: chartMs(),
          easing: 'easeOutQuart',
          from: function (ctx) {
            if (ctx.type === 'data' && ctx.mode === 'default' && !ctx.zn_dropped) {
              ctx.zn_dropped = true;
              return ctx.chart.scales.y1 ? ctx.chart.scales.y1.getPixelForValue(0) : undefined;
            }
            return undefined;
          },
        },
      };
    }
    opts.plugins = opts.plugins || {};
    opts.plugins.tooltip = {
      callbacks: {
        label: function (ctx) {
          if (ctx.dataset === bar) { return ' Ciro: ₺' + nf2.format(ctx.parsed.y) + ' milyon'; }
          if (ctx.dataset === line) { return ' Sipariş: ' + nf2.format(ctx.parsed.y) + ' bin adet'; }
          return ctx.formattedValue;
        },
        afterBody: function (items) {
          var i = items.length ? items[0].dataIndex : -1;
          return zn.inRange && zn.inRange[i] === false ? 'Seçili aralığın dışında' : '';
        },
      },
    };
    opts.scales.y.ticks = { callback: function (v) { return '₺' + nf0.format(v) + 'M'; } };
    opts.scales.y1.ticks = { callback: function (v) { return nf0.format(v) + 'B'; } };
    // Eksen başlıkları dar tuvalde kapalı (çakışma yok); genişlik değişince (kenar çubuğu, döndürme) yeniden karar.
    var wide = (canvas.parentNode ? canvas.parentNode.clientWidth : NARROW) >= NARROW;
    if (opts.scales.y.title) { opts.scales.y.title.display = wide; }
    if (opts.scales.y1.title) { opts.scales.y1.title.display = wide; }
    opts.onResize = function (chart, size) {
      var show = size.width >= NARROW;
      var sy = chart.options.scales;
      if (sy.y.title && sy.y.title.display !== show) {
        sy.y.title.display = show;
        if (sy.y1.title) { sy.y1.title.display = show; }
        chart.update('none');
      }
    };
  }

  function applyDonut(config, zn) {
    config.data.datasets[0].hoverOffset = 8;
    var opts = config.options = config.options || {};
    if (!reduced()) { opts.animation = { animateRotate: true, animateScale: true, duration: chartMs(), easing: 'easeOutQuart' }; }
    opts.plugins = opts.plugins || {};
    opts.plugins.tooltip = {
      callbacks: {
        label: function (ctx) {
          return ' ' + ctx.label + ': ' + nf0.format(ctx.parsed) + ' (' + pct(zn.shares ? zn.shares[ctx.dataIndex] : null) + ')';
        },
      },
    };
  }

  // ---------- Önceki değerden geçiş (aynı sayfada filtre) ----------
  function storeKey(id) { return 'zn-chart:' + location.pathname.toLowerCase() + ':' + id; }
  function snapshot(config) {
    return { labels: (config.data.labels || []).slice(), data: config.data.datasets.map(function (d) { return d.data.slice(); }) };
  }
  function readPrevious(id) {
    try { var v = sessionStorage.getItem(storeKey(id)); return v ? JSON.parse(v) : null; } catch (e) { return null; }
  }
  function writeCurrent(id, snap) {
    try { sessionStorage.setItem(storeKey(id), JSON.stringify(snap)); } catch (e) { /* gizli mod */ }
  }
  function sameShape(prev, next) {
    if (!prev || prev.labels.length !== next.labels.length || prev.data.length !== next.data.length) { return false; }
    for (var i = 0; i < next.labels.length; i++) { if (String(prev.labels[i]) !== String(next.labels[i])) { return false; } }
    for (var j = 0; j < next.data.length; j++) { if (prev.data[j].length !== next.data[j].length) { return false; } }
    return true;
  }

  function markComplete(id) {
    return function () {
      if (completed[id]) { return; }
      completed[id] = true;
      if (M) { M.mark(); }
    };
  }

  function render(canvas) {
    var raw = canvas.getAttribute('data-zn-chart');
    if (!raw) { return null; }
    var config;
    try { config = JSON.parse(raw); }
    catch (e) { console.error('[ZN] Grafik yapılandırması okunamadı: #' + canvas.id); return null; }
    var zn = config.zn;
    delete config.zn;
    if (zn && zn.format === 'trend') { applyTrend(config, zn, canvas); }
    else if (zn && zn.format === 'donut') { applyDonut(config, zn); }

    // Aynı tuvalde eski nesne kalmasın (bellek sızıntısı yok).
    if (instances[canvas.id]) { instances[canvas.id].destroy(); delete instances[canvas.id]; }

    var next = snapshot(config);
    var prev = readPrevious(canvas.id);
    writeCurrent(canvas.id, next);
    var morph = !reduced() && document.documentElement.classList.contains('zn-same-page') && sameShape(prev, next);

    config.options = config.options || {};
    if (reduced()) {
      // Hareketi azalt: animasyon nesnesi HİÇ verilmez (boş nesne Chart.js varsayılan süresine dönebilirdi).
      config.options.animation = false;
      config.data.datasets.forEach(function (d) { delete d.animations; });
    } else {
      config.options.animation = config.options.animation || { duration: chartMs(), easing: 'easeOutQuart' };
      config.options.animation.onComplete = markComplete(canvas.id);
    }

    var chart;
    if (morph) {
      // Önce önceki GERÇEK değerlerle animasyonsuz çiz, sonra yeni değerlere geçiş: değişim görünür olur.
      var target = next.data;
      // Giriş kuralları (tabandan yükselme, sıralı gecikme) geçişte uygulanmaz: değer eskisinden yenisine kayar.
      config.data.datasets.forEach(function (d, i) { d.data = prev.data[i].slice(); delete d.animations; });
      var anim = config.options.animation;
      config.options.animation = false;
      chart = new Chart(canvas, config);
      chart.options.animation = Object.assign({}, anim, { delay: 0, duration: chartMs() });
      chart.data.datasets.forEach(function (d, i) { d.data = target[i].slice(); });
      chart.update();
    } else {
      chart = new Chart(canvas, config);
    }
    instances[canvas.id] = chart;
    return chart;
  }

  function renderAll() {
    document.querySelectorAll('canvas[data-zn-chart]').forEach(render);
  }

  function destroyAll() {
    Object.keys(instances).forEach(function (id) { instances[id].destroy(); delete instances[id]; });
  }

  // ---------- Lejant: seri göster/gizle ----------
  function onLegendClick(event) {
    var btn = event.target.closest('[data-zn-legend-for]');
    if (!btn) { return; }
    var chart = instances[btn.getAttribute('data-zn-legend-for')];
    if (!chart) { return; }
    var index = parseInt(btn.getAttribute('data-zn-dataset'), 10);
    var visible = chart.isDatasetVisible(index);
    var shown = chart.data.datasets.filter(function (d, i) { return chart.isDatasetVisible(i); }).length;
    if (visible && shown <= 1) { return; } // en az bir seri görünür kalır (boş grafik anlamsız)
    chart.setDatasetVisibility(index, !visible);
    chart.update();
    btn.setAttribute('aria-pressed', visible ? 'false' : 'true');
  }

  window.ZN = window.ZN || {};
  window.ZN.charts = { palette: palette, render: render, renderAll: renderAll, destroyAll: destroyAll, instances: instances, ready: true };

  if (M) {
    // Modül olarak kaydolur (doğrudan bind DEĞİL): teardown() sonrası init() bu dinleyicileri de geri kurar.
    // Bu dosya app.js'ten SONRA yüklenir; init() yalnız başlamamış modülü başlatır, diğerlerine dokunmaz.
    M.register('charts', function () {
      M.bind('charts:legend', document, 'click', onLegendClick);
      M.bind('charts:motion', document, 'zn:motionchange', function () {
        applyMotionDefaults();
        Object.keys(instances).forEach(function (id) {
          if (reduced()) { instances[id].options.animation = false; instances[id].update('none'); }
        });
      });
      // Önbelleğe (geri/ileri) girmeyen ayrılışta grafikleri yok et; önbellekten dönen sayfa grafikleri olduğu gibi korur.
      M.bind('charts:pagehide', window, 'pagehide', function (event) { if (!event.persisted) { destroyAll(); } });
    });
    M.init();
  }

  // Grafikler İLK BOYAMADAN SONRAKİ görevde çizilir (rAF → setTimeout): Chart.js tuval boyutunu okurken sayfanın
  // ilk yerleşimini zorlar; ilk boyamayla aynı görevde olunca tek uzun görev oluşuyordu (ölçüm: performance.md §13).
  // Tuval kabı (.zn-chart-canvas) sabit yükseklikli → kayma yok; kart zaten blur girişiyle beliriyor.
  function scheduleRender() { requestAnimationFrame(function () { setTimeout(renderAll, 0); }); }
  if (document.readyState === 'loading') { document.addEventListener('DOMContentLoaded', scheduleRender); }
  else { scheduleRender(); }
})();
