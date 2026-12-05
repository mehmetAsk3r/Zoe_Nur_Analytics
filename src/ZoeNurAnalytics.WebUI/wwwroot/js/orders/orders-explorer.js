/*
 * Zonurix — SİPARİŞ YÖNETİMİ (F8). Vanilla JS; Motion Design System motoruna kayıtlı modül (ZN.motion.register/bind).
 * Sayfa sunucuda çizilir: filtre, sıralama ve sayfalama GET bağlantısıdır ve JavaScript olmadan da çalışır. Bu modül yalnız:
 *
 *  1. Sipariş detayı çekmecesini TEMBEL yükler: [data-zn-order-detail] tıklanınca (çekmeceyi motion-interactions.js açar)
 *     /Orders/Detail/{id} parçası X-ZN-Fragment başlığıyla istenir. Durumlar: yükleniyor (iskelet) · hazır · boş (404) ·
 *     hata/bağlantı yok/zaman aşımı (sunucu yanıt verdiyse sunucunun çizdiği parça; HİÇ yanıt yoksa sayfadaki <template>).
 *     Yeni tıklama öncekini iptal eder (AbortController) ve eski yanıt yenisinin üzerine yazamaz (istek sırası). Başarılı detaylar
 *     sayfa ömrünce önbellekte (aynı sipariş ikinci kez istenmez). "Tekrar dene" çekmecede aynı detayı yeniden ister.
 *     Parça DOMParser ile ayrıştırılır (betik çalışmaz) — içerik zaten sunucuda Razor ile kodlanmıştır.
 *  2. Filtre formu: seçim kutusu değişince kısa gecikmeyle gönderir (hızlı ardışık seçimler TEK istek); boş alanlar URL'ye
 *     yazılmaz; aynı adrese giden istek sürerken ikinci gönderim yok sayılır.
 *  3. CSV bağlantısı: çift tıklamaya karşı kısa süre kilitlenir (mükerrer dışa aktarma isteği yok; API sınırı ayrıca 429 verir).
 * Süreler: hareket süreleri token'dan (M.ms); gecikme ve zaman aşımı hareket DEĞİLDİR → markup'taki data öznitelikleri.
 */
(function () {
  'use strict';

  var M = window.ZN && window.ZN.motion;
  if (!M) { return; }

  var script = document.currentScript;
  var timeoutMs = parseInt(script && script.getAttribute('data-zn-detail-timeout'), 10) || 15000;
  var cache = new Map();         // sipariş no → başarılı parça (HTML metni)
  var CACHE_MAX = 30;
  var request = null;            // { id, controller, timer, seq }
  var seq = 0;
  var navigatingTo = null;       // süren form gezinmesinin adresi

  function drawerParts() {
    var body = document.querySelector('[data-zn-drawer-body]');
    var drawer = body ? body.closest('[data-zn-drawer]') : null;
    return drawer ? {
      drawer: drawer,
      body: body,
      title: drawer.querySelector('[data-zn-drawer-title]'),
      subtitle: drawer.querySelector('[data-zn-drawer-subtitle]'),
    } : null;
  }

  function fromTemplate(name) {
    var tpl = document.querySelector('template[data-zn-detail-template="' + name + '"]');
    return tpl ? tpl.content.cloneNode(true) : document.createDocumentFragment();
  }

  function show(parts, content) {
    parts.body.replaceChildren(content);
    var root = parts.body.querySelector('[data-zn-detail]');
    if (root) {
      if (parts.title) { parts.title.textContent = root.getAttribute('data-zn-detail-title') || 'Sipariş Detayı'; }
      if (parts.subtitle) { parts.subtitle.textContent = root.getAttribute('data-zn-detail-subtitle') || ''; }
    }
    parts.body.scrollTop = 0;
    M.animate(parts.body, [{ opacity: 0.4 }, { opacity: 1 }], { duration: M.ms('dur-fast'), easing: M.ease('enter') });
  }

  function parse(html) {
    var doc = new DOMParser().parseFromString(html, 'text/html');
    var root = doc.querySelector('[data-zn-detail]');
    if (!root) { return null; }
    var fragment = document.createDocumentFragment();
    fragment.appendChild(document.importNode(root, true));
    return fragment;
  }

  function cancelRequest() {
    if (!request) { return; }
    clearTimeout(request.timer);
    request.controller.abort('superseded');
    request = null;
  }

  function load(id, url, useCache) {
    var parts = drawerParts();
    if (!parts) { return; }

    if (useCache && cache.has(id)) {
      cancelRequest();
      show(parts, parse(cache.get(id)));
      return;
    }

    cancelRequest();
    show(parts, fromTemplate('loading'));
    if (parts.title) { parts.title.textContent = 'Sipariş Detayı'; }

    var controller = new AbortController();
    var mine = ++seq;
    var timedOut = false;
    request = {
      id: id,
      controller: controller,
      seq: mine,
      timer: setTimeout(function () { timedOut = true; controller.abort('timeout'); }, timeoutMs),
    };

    fetch(url, {
      headers: { 'X-ZN-Fragment': '1', 'Accept': 'text/html' },
      credentials: 'same-origin',
      signal: controller.signal,
    }).then(function (response) {
      return response.text().then(function (html) { return { ok: response.ok, html: html }; });
    }).then(function (result) {
      if (!request || request.seq !== mine) { return; } // daha yeni bir istek var: eski yanıt yazılmaz
      clearTimeout(request.timer);
      request = null;
      var content = parse(result.html);
      if (!content) { show(parts, fromTemplate('unavailable')); return; }
      if (result.ok) {
        if (cache.size >= CACHE_MAX) { cache.delete(cache.keys().next().value); }
        cache.set(id, result.html);
      }
      show(parts, content);
    }).catch(function () {
      if (!request || request.seq !== mine) { return; } // iptal edildi (yeni tıklama) — sessiz
      clearTimeout(request.timer);
      request = null;
      show(parts, fromTemplate(timedOut ? 'timeout' : 'unavailable'));
    });
  }

  function cleanUrl(form) {
    var params = new URLSearchParams();
    new FormData(form).forEach(function (value, key) {
      var text = typeof value === 'string' ? value.trim() : '';
      if (text !== '') { params.append(key, text); }
    });
    var action = new URL(form.getAttribute('action') || location.pathname, location.href);
    var query = params.toString();
    return action.pathname + (query ? '?' + query : '');
  }

  M.register('orders', function () {
    // 1) Detay: çekmeceyi interactions açar (data-zn-drawer-open); burada yalnız içerik yüklenir.
    M.bind('orders:detail', document, 'click', function (event) {
      if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) { return; }
      var trigger = event.target.closest('[data-zn-order-detail]');
      if (!trigger) { return; }
      var parts = drawerParts();
      if (parts) { parts.body.setAttribute('data-zn-last-id', trigger.getAttribute('data-zn-order-detail')); }
      load(trigger.getAttribute('data-zn-order-detail'), trigger.getAttribute('href'), true);
    });
    // Çekmecedeki "Tekrar dene": sayfayı değil, aynı detayı yeniden iste (önbelleksiz). YAKALAMA evresinde: sayfa yükleme
    // göstergesi (motion-loading.js, kabarcık evresi) varsayılanı engellenmiş tıklamayı yok sayar → takılı kalan katman olmaz.
    M.bind('orders:retry', document, 'click', function (event) {
      var retry = event.target.closest('[data-zn-drawer-body] .zn-retry');
      if (!retry) { return; }
      event.preventDefault();
      var root = retry.closest('[data-zn-drawer-body]');
      var last = root && root.getAttribute('data-zn-last-id');
      if (last) { load(last, '/Orders/Detail/' + encodeURIComponent(last), false); }
    }, { capture: true });

    // 2) Filtre formu
    M.bind('orders:autosubmit', document, 'change', function (event) {
      var field = event.target.closest('[data-zn-autosubmit]');
      var form = field && field.form;
      if (!form) { return; }
      var delay = parseInt(form.getAttribute('data-zn-debounce'), 10) || 300;
      clearTimeout(form._znTimer);
      form._znTimer = setTimeout(function () { form.requestSubmit(); }, delay);
    });

    M.bind('orders:submit', document, 'submit', function (event) {
      var form = event.target.closest('[data-zn-orders-filter]');
      if (!form) { return; }
      event.preventDefault();
      clearTimeout(form._znTimer);
      var url = cleanUrl(form);
      if (navigatingTo === url) { return; } // aynı istek zaten yolda
      navigatingTo = url;
      location.assign(url);
    });

    M.bind('orders:pageshow', window, 'pageshow', function () { navigatingTo = null; });

    // 3) CSV: kısa kilit (çift tıklama tek indirme)
    M.bind('orders:export', document, 'click', function (event) {
      var link = event.target.closest('[data-zn-export]');
      if (!link) { return; }
      if (link.getAttribute('aria-disabled') === 'true') { event.preventDefault(); return; }
      link.setAttribute('aria-disabled', 'true');
      link.classList.add('opacity-60', 'pointer-events-none');
      setTimeout(function () {
        link.removeAttribute('aria-disabled');
        link.classList.remove('opacity-60', 'pointer-events-none');
      }, parseInt(link.getAttribute('data-zn-lock-ms'), 10) || 4000);
    });
  });

  M.init(); // app.js modülleri zaten başlattı; init yalnız bu yeni modülü başlatır (başlamışları atlar)

  window.ZN = window.ZN || {};
  window.ZN.orders = { load: load, cacheSize: function () { return cache.size; } };
})();
