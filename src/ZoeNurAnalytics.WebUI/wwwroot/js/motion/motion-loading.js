/*
 * Zonurix Motion — YÜKLENİYOR ve İSTEK GERİ BİLDİRİMİ (F7.1).
 *
 * Sayfalar sunucuda çizilir (SPA değil): filtre ya da menü bağlantısı YENİ sayfayı ister. Bu modül istek sürerken:
 *   - bölümleri "yükleniyor"a alır (aria-busy="true" → _SectionLoading katmanı; kısa isteklerde katman hiç görünmez:
 *     --zn-loading-delay); eski sayılar yeni filtreye aitmiş gibi görünmez,
 *   - üst ilerleme çizgisini başlatır ([data-zn-progress]),
 *   - tıklanan tarih hapını HEMEN "seçiliyor" gösterir.
 * Hızlı ardışık filtre: her tıklama yeni gezinmeyi başlatır, tarayıcı öncekini İPTAL eder; ekrana yalnız SON isteğin
 * sayfası gelir (eski yanıt yenisinin üzerine yazamaz — tek belge, tek gezinme). Bu modül yalnız göstergeyi son tıklanana taşır.
 * Yapay bekleme yok: veri gelince sayfa hemen değişir.
 */
(function () {
  'use strict';

  var M = window.ZN && window.ZN.motion;
  if (!M) { return; }

  function sections() { return document.querySelectorAll('[data-zn-section]'); }

  function setBusy(value) {
    sections().forEach(function (section) {
      section.setAttribute('aria-busy', value ? 'true' : 'false');
    });
  }

  function progress(on) {
    var bar = document.querySelector('[data-zn-progress]');
    if (!bar) { return; }
    if (on) {
      bar.classList.remove('is-active');
      void bar.getBoundingClientRect(); // animasyonu baştan başlat (tek okuma; döngüde değil)
      bar.classList.add('is-active');
    } else {
      bar.classList.remove('is-active');
    }
  }

  function markPending(link) {
    var nav = link.closest('[data-zn-pill-nav]');
    if (!nav) { return; }
    nav.querySelectorAll('.zn-pill.is-pending').forEach(function (p) { p.classList.remove('is-pending'); });
    if (link.getAttribute('aria-current') !== 'true') { link.classList.add('is-pending'); }
    nav.classList.add('is-navigating');
  }

  function clearPending() {
    document.querySelectorAll('.zn-pill.is-pending').forEach(function (p) { p.classList.remove('is-pending'); });
    document.querySelectorAll('[data-zn-pill-nav].is-navigating').forEach(function (n) { n.classList.remove('is-navigating'); });
    document.querySelectorAll('.zn-retry.is-loading').forEach(function (r) { r.classList.remove('is-loading'); });
  }

  function isPlainClick(event) {
    return !(event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey);
  }

  // Aynı sitede yeni sayfa açan sıradan bağlantı mı? (yeni sekme, indirme, çapa ve çekmece açıcıları hariç)
  // F8: [data-zn-export] (CSV) sayfa açmaz, dosya indirir — gösterge başlarsa pageshow gelmez ve takılı kalırdı.
  function isNavigatingLink(a) {
    if (!a || !a.href || a.hasAttribute('download') || a.hasAttribute('data-zn-drawer-open') || a.hasAttribute('data-zn-export')) { return false; }
    if (a.target && a.target !== '_self') { return false; }
    var url = new URL(a.href, location.href);
    if (url.origin !== location.origin) { return false; }
    if (url.pathname === location.pathname && url.search === location.search && url.hash) { return false; }
    return true;
  }

  M.register('loading', function () {
    M.bind('loading:click', document, 'click', function (event) {
      if (!isPlainClick(event)) { return; }
      var link = event.target.closest('a');
      if (!isNavigatingLink(link)) { return; }
      progress(true);
      if (link.hasAttribute('data-zn-filter-link')) {
        setBusy(true);
        markPending(link);
        if (link.classList.contains('zn-retry')) { link.classList.add('is-loading'); }
      }
    });

    M.bind('loading:submit', document, 'submit', function (event) {
      if (event.defaultPrevented) { return; }
      progress(true);
      if (event.target.closest('[data-zn-filter-form]')) { setBusy(true); }
    });

    // Geri/ileri ile önbellekten dönülen sayfada katman, çizgi ve bekleyen hap açık kalmasın.
    M.bind('loading:pageshow', window, 'pageshow', function () {
      setBusy(false);
      progress(false);
      clearPending();
    });
  });

  window.ZN = window.ZN || {};
  window.ZN.setBusy = setBusy;
  window.ZN.loading = { setBusy: setBusy, progress: progress, clearPending: clearPending };
})();
