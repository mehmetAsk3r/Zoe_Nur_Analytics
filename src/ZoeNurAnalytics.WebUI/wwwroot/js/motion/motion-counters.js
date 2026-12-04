/*
 * Zonurix Motion — SAYAÇLAR (F7.1). Sayısal değerin hareketli gösterimi; HESAPLAMAYA DOKUNMAZ.
 *
 * İşaretleme (Razor, yalnız Ready durumunda):
 *   <span data-zn-count="671898" data-zn-count-format="int|currency0|currency2|decimal|percent"
 *         [data-zn-count-decimals="2"] [data-zn-count-key="orders"] aria-hidden="true">671.898</span>
 *   <span class="sr-only">671.898</span>   ← ekran okuyucu yalnız SON değeri okur (ara sayılar okunmaz)
 *
 * Kurallar:
 *   - Son kare HER ZAMAN sunucunun yazdığı metindir (TrFormat); ara kareler aynı Türkçe biçimle (tr-TR) üretilir.
 *   - Filtre değişince sayaç önceki GERÇEK değerden (aynı sayfanın son gösterdiği değer, sessionStorage) başlar;
 *     her seferinde sıfırdan başlamaz. İlk ziyarette 0'dan başlar.
 *   - Boş/hata/bağlantı yok durumunda öznitelik hiç yoktur: sahte sayı animasyonu üretilmez.
 *   - Hareketi azalt açıksa ya da değer değişmediyse: animasyon yok, son değer hemen yazılır.
 *   - Açılışta ekran dışında kalan sayaç hiç canlandırılmaz: son değer doğrudan yazılır (görünmeyen öğe için iş yok,
 *     aşağı kaydırınca "geç başlayan" sayaç da yok). Ekrandakiler görünür oldukları karede başlar.
 */
(function () {
  'use strict';

  var M = window.ZN && window.ZN.motion;
  if (!M) { return; }

  var cache = {};
  function nf(min, max) {
    var key = min + ':' + max;
    return cache[key] || (cache[key] = new Intl.NumberFormat('tr-TR', { minimumFractionDigits: min, maximumFractionDigits: max }));
  }

  /** Sunucudaki TrFormat ile aynı biçim (Count · Currency · CurrencyPrecise · Percent). */
  function format(value, fmt, decimals) {
    var d = decimals == null || isNaN(decimals) ? 2 : decimals;
    switch (fmt) {
      case 'currency0': return '₺' + nf(0, 0).format(Math.round(value));
      case 'currency2': return '₺' + nf(2, 2).format(value);
      case 'percent': return '%' + nf(d, d).format(value);
      case 'decimal': return nf(d, d).format(value);
      default: return nf(0, 0).format(Math.round(value));
    }
  }

  function storageKey(key) {
    return key ? 'zn-count:' + location.pathname.toLowerCase() + ':' + key : null;
  }
  function readPrevious(key) {
    try { var v = sessionStorage.getItem(storageKey(key)); return v === null ? null : parseFloat(v); }
    catch (e) { return null; }
  }
  function writeCurrent(key, value) {
    try { if (key) { sessionStorage.setItem(storageKey(key), String(value)); } } catch (e) { /* gizli mod */ }
  }

  // Yavaşlayarak durma (ease-out cubic) — token eğrisinin (enter) sayısal karşılığı
  function easeOut(t) { return 1 - Math.pow(1 - t, 3); }

  var active = new Map(); // öğe → tutamak

  function finish(el) {
    el.textContent = el.getAttribute('data-zn-count-final');
    el.classList.remove('is-counting');
    el.classList.add('is-counted');
  }

  function run(el) {
    if (active.has(el)) { active.get(el).cancel(); }
    var to = parseFloat(el.getAttribute('data-zn-count'));
    var fmt = el.getAttribute('data-zn-count-format') || 'int';
    var decimals = parseInt(el.getAttribute('data-zn-count-decimals'), 10);
    var key = el.getAttribute('data-zn-count-key');
    if (!el.hasAttribute('data-zn-count-final')) { el.setAttribute('data-zn-count-final', el.textContent.trim()); }

    var prev = readPrevious(key);
    var from = prev === null || isNaN(prev) ? 0 : prev;
    writeCurrent(key, to);                         // sonraki sayfa bu GERÇEK değerden başlar (yarıda kalsa bile)

    var duration = M.ms('dur-counter');
    if (!isFinite(to) || M.reduced() || duration <= 0 || from === to) { finish(el); return; }

    el.classList.add('is-counting');
    el.textContent = format(from, fmt, decimals);
    var start = null;
    var frame = 0;
    var handle = {
      cancel: function () { cancelAnimationFrame(frame); finish(el); active.delete(el); done(); },
      finish: function () { handle.cancel(); },
    };
    var done = M.track(handle);
    active.set(el, handle);

    function step(now) {
      if (start === null) { start = now; }
      var t = Math.min(1, (now - start) / duration);
      if (t >= 1) {
        finish(el);
        active.delete(el);
        done();
        return;
      }
      el.textContent = format(from + (to - from) * easeOut(t), fmt, decimals);
      frame = requestAnimationFrame(step);
    }
    frame = requestAnimationFrame(step);
  }

  // Ekran dışındaki sayaç: değer hemen (gizlemesiz) yazılır, görünür olunca baştan sayılmaz — gereksiz iş yok.
  function settleOffscreen(el) {
    if (!el.hasAttribute('data-zn-count-final')) { el.setAttribute('data-zn-count-final', el.textContent.trim()); }
    writeCurrent(el.getAttribute('data-zn-count-key'), parseFloat(el.getAttribute('data-zn-count')));
    finish(el);
  }

  var observer = null;
  function start(scope) {
    var els = (scope || document).querySelectorAll('[data-zn-count]:not(.is-counting):not(.is-counted)');
    if (els.length === 0) { return; }
    if (!('IntersectionObserver' in window)) { els.forEach(run); return; }
    // Görünürlük kararı IntersectionObserver'ın İLK bildiriminde verilir (görünüyor → say; görünmüyor → son değer).
    // getBoundingClientRect KULLANILMAZ: betik ilk boyamadan önce çalışır, okuma bütün sayfayı zorla yerleştirirdi
    // (ölçüldü: Genel Bakış'ta ~63 ms uzun görev; F7.1 performans §13).
    observer = observer || new IntersectionObserver(function (entries) {
      entries.forEach(function (e) {
        observer.unobserve(e.target);
        if (e.isIntersecting) { run(e.target); } else { settleOffscreen(e.target); }
      });
    });
    els.forEach(function (el) { observer.observe(el); });
  }

  function finishAll() {
    active.forEach(function (h) { h.cancel(); });
    active.clear();
  }

  M.register('counters', function () {
    start(document);
    // Sayfa önbellekten (geri/ileri) dönerse yarım sayaç kalmasın; ayrılırken son değeri yaz.
    M.bind('counters:pagehide', window, 'pagehide', finishAll);
    M.bind('counters:motion', document, 'zn:motionchange', function (e) { if (e.detail && e.detail.reduced) { finishAll(); } });
  });

  window.ZN.counters = { format: format, run: run, start: start, finishAll: finishAll, active: function () { return active.size; } };
})();
