/*
 * Zonurix Motion Design System — MOTOR (F7.1). Vanilla JS, bağımlılık yok, CDN yok.
 * Bütün hareket modülleri (motion-navigation · motion-counters · motion-loading · motion-interactions · chart-setup)
 * bu motoru kullanır; kendi sürelerini, dinleyici kayıtlarını ya da "hareketi azalt" kararlarını AYRICA yazmaz.
 *
 *   ZN.motion.ms('dur-counter')      → token süresi (ms), CSS'ten okunur (motion-tokens.css tek kaynak)
 *   ZN.motion.ease('enter')          → token eğrisi
 *   ZN.motion.reduced()              → hareketi azalt açık mı (sistem tercihi YA DA kullanıcı düğmesi)
 *   ZN.motion.setReduced(bool)       → kullanıcı tercihi (çerez + <html> sınıfı; sunucu sonraki sayfada ilk çizimde uygular)
 *   ZN.motion.bind(key, hedef, olay, işlev[, seçenek]) → AYNI anahtar ikinci kez bağlanmaz (tekrar başlatmada birikme yok)
 *   ZN.motion.animate(öğe, kareler, seçenek) → Web Animations API; azaltılmışta animasyonsuz son kare
 *   ZN.motion.track(tutamak)         → iptal edilebilir iş (sayaç vb.); cancelAll/teardown hepsini bitirir
 *   ZN.motion.register(ad, init)     → modül kaydı; init() her modülü BİR kez başlatır
 *   ZN.motion.teardown()             → bütün dinleyicileri söker, süren animasyonları son kareye getirir
 *   ZN.motion.settled()              → açılış animasyonları bitince bitiş zamanı (performans ölçümü, docs/performance.md §13)
 */
(function () {
  'use strict';

  var root = document.documentElement;
  var mqReduce = window.matchMedia('(prefers-reduced-motion: reduce)');
  var registry = Object.create(null);   // anahtar → AbortController
  var modules = [];                      // { name, init, started }
  var running = new Set();               // Animation | { cancel(), finish() }
  var lastEnd = 0;                       // son biten açılış animasyonunun zamanı (performance.now)
  var tokenCache = null;

  // ---------- Token'lar ----------
  function readTokens() {
    var cs = getComputedStyle(root);
    var names = ['dur-instant', 'dur-fast', 'dur-normal', 'dur-medium', 'dur-slow', 'dur-chart', 'dur-counter',
      'stagger', 'stagger-section', 'loading-delay', 'ease-standard', 'ease-enter', 'ease-exit', 'ease-pop'];
    var t = {};
    names.forEach(function (n) { t[n] = cs.getPropertyValue('--zn-' + n).trim(); });
    return t;
  }
  function tokens() { return tokenCache || (tokenCache = readTokens()); }
  function toMs(value) {
    if (!value) { return 0; }
    var n = parseFloat(value);
    if (isNaN(n)) { return 0; }
    return /ms$/.test(value) ? n : (/s$/.test(value) ? n * 1000 : n);
  }
  function ms(name) { return reduced() ? 0 : toMs(tokens()[name]); }
  function ease(name) { return tokens()['ease-' + name] || 'ease'; }

  // ---------- Hareketi azalt ----------
  function systemReduced() { return mqReduce.matches; }
  function userReduced() { return root.classList.contains('zn-reduce-motion'); }
  function reduced() { return systemReduced() || userReduced(); }

  function setCookie(name, value) {
    document.cookie = name + '=' + value + '; path=/; max-age=31536000; SameSite=Lax';
  }
  function clearCookie(name) {
    document.cookie = name + '=; path=/; max-age=0; SameSite=Lax';
  }
  function setReduced(on) {
    root.classList.toggle('zn-reduce-motion', !!on);
    if (on) { setCookie('zn-motion', 'reduce'); } else { clearCookie('zn-motion'); }
    tokenCache = null;
    if (on) { cancelAll(true); }
    emit('zn:motionchange', { reduced: reduced() });
  }

  // Düşük güçlü cihaz: bulanıklık ve uzun sıralama kapalı (motion-accessibility.css → html.zn-motion-lite).
  function detectLite() {
    var cores = navigator.hardwareConcurrency || 8;
    var saveData = navigator.connection && navigator.connection.saveData;
    if (cores <= 2 || saveData) { root.classList.add('zn-motion-lite'); }
  }

  // ---------- Dinleyiciler (birikmesiz) ----------
  function bind(key, target, type, handler, options) {
    if (registry[key]) { return false; }
    var ac = new AbortController();
    var opts = { signal: ac.signal };
    if (options) { Object.keys(options).forEach(function (k) { opts[k] = options[k]; }); }
    target.addEventListener(type, handler, opts);
    registry[key] = ac;
    return true;
  }
  function unbind(key) {
    var ac = registry[key];
    if (ac) { ac.abort(); delete registry[key]; }
  }
  function boundKeys() { return Object.keys(registry); }

  // ---------- Animasyon ----------
  function track(handle) {
    running.add(handle);
    return function done() { running.delete(handle); mark(); };
  }
  function animate(el, keyframes, options) {
    if (!el || typeof el.animate !== 'function') { return null; }
    if (reduced()) {
      // Son kareyi doğrudan uygula; hareket yok.
      var last = Array.isArray(keyframes) ? keyframes[keyframes.length - 1] : null;
      if (last) { Object.keys(last).forEach(function (k) { if (k !== 'offset' && k !== 'easing') { el.style[k] = last[k]; } }); }
      return null;
    }
    var opts = { duration: ms('dur-normal'), easing: ease('standard'), fill: 'both' };
    if (options) { Object.keys(options).forEach(function (k) { opts[k] = options[k]; }); }
    var a = el.animate(keyframes, opts);
    running.add(a);
    a.finished.then(function () { mark(); }, function () { /* iptal */ }).then(function () { running.delete(a); });
    return a;
  }
  function cancelAll(finish) {
    running.forEach(function (h) {
      try { if (finish && typeof h.finish === 'function') { h.finish(); } else if (typeof h.cancel === 'function') { h.cancel(); } }
      catch (e) { /* sonsuz animasyonda finish atabilir */ }
    });
    running.clear();
  }

  // ---------- Bitiş ölçümü ----------
  function mark() { lastEnd = Math.max(lastEnd, performance.now()); }
  function finiteRunning() {
    var list = typeof document.getAnimations === 'function' ? document.getAnimations() : [];
    return list.filter(function (a) {
      if (a.playState !== 'running' && a.playState !== 'pending') { return false; }
      var timing = a.effect && a.effect.getComputedTiming ? a.effect.getComputedTiming() : null;
      return !(timing && timing.iterations === Infinity);
    });
  }
  function settled() {
    return new Promise(function (resolve) {
      (function check() {
        if (finiteRunning().length === 0 && running.size === 0) { resolve(lastEnd || null); return; }
        setTimeout(check, 50);
      })();
    });
  }

  // ---------- Olay ----------
  function emit(name, detail) {
    document.dispatchEvent(new CustomEvent(name, { detail: detail }));
  }

  // ---------- Modüller ----------
  function register(name, init) {
    if (modules.some(function (m) { return m.name === name; })) { return; }
    modules.push({ name: name, init: init, started: false });
  }
  function init() {
    modules.forEach(function (m) {
      if (m.started) { return; }
      m.started = true;
      try { m.init(api); } catch (e) { console.error('[ZN] motion modülü başlatılamadı: ' + m.name, e); }
    });
  }
  function teardown() {
    boundKeys().forEach(unbind);
    cancelAll(true);
    modules.forEach(function (m) { m.started = false; });
  }

  // Açılış animasyonlarının bitişini kaydet (CSS animasyonları; sonsuzlar hariç).
  document.addEventListener('animationend', mark, true);

  // Sistem tercihi sayfa açıkken değişirse token önbelleğini yenile.
  mqReduce.addEventListener('change', function () { tokenCache = null; emit('zn:motionchange', { reduced: reduced() }); });

  detectLite();

  var api = {
    version: '1.0',
    tokens: tokens,
    ms: ms,
    ease: ease,
    reduced: reduced,
    systemReduced: systemReduced,
    userReduced: userReduced,
    setReduced: setReduced,
    bind: bind,
    unbind: unbind,
    boundKeys: boundKeys,
    animate: animate,
    track: track,
    cancelAll: cancelAll,
    register: register,
    init: init,
    teardown: teardown,
    settled: settled,
    mark: mark,
    emit: emit,
    setCookie: setCookie,
    clearCookie: clearCookie,
  };

  window.ZN = window.ZN || {};
  window.ZN.motion = api;
})();
