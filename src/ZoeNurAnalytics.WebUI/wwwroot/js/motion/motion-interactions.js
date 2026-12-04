/*
 * Zonurix Motion — ETKİLEŞİM BİLEŞENLERİ (F7.1): çekmece · modal · açılır menü.
 *
 * Çekmece / modal (AYNI mekanizma; F6'daki app.js davranışı korunarak animasyonlu hâle getirildi):
 *   Kapsayıcı: <div id="…" data-zn-drawer role="dialog" aria-modal="true" class="… hidden">
 *     arka plan: .zn-backdrop[data-zn-drawer-close] · panel: [data-zn-panel="left|right|center"]
 *   Aç: [data-zn-drawer-open="id"] · Kapat: [data-zn-drawer-close], Esc, (mobil menü) ≥ 1024 px'e genişleme
 *   Durum TEK kaynaktan: data-zn-state = closed · open · closing. Kapanırken yeniden açılırsa kapanış iptal edilir;
 *   kapanırken tekrar kapat çağrısı yok sayılır — animasyon sürerken durum tutarsız olmaz.
 *   Erişilebilirlik: açılınca odak panele girer ve içinde döner (Tab/Shift+Tab); kapanınca açan düğmeye döner;
 *   açan düğmenin aria-expanded değeri güncellenir; arka plan kaymaz.
 *   Katman: açılırken <body>'ye taşınır — sayfa içindeki yığılma bağlamları onu kenar çubuğunun altına itemez.
 *
 * Açılır menü: <details data-zn-dropdown> + <summary> + .zn-dropdown-panel
 *   Açılış CSS'te; kapanış animasyonu burada (details "open" kalkmadan önce kısa çıkış). Esc ve dışarı tıklama kapatır,
 *   Esc odağı summary'ye geri verir. Kapanırken yeniden tıklanırsa açık kalır.
 */
(function () {
  'use strict';

  var M = window.ZN && window.ZN.motion;
  if (!M) { return; }

  var FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), summary, [tabindex]:not([tabindex="-1"])';
  var openDrawer = null;
  var opener = null;
  var closeTimer = 0;

  function focusables(root) {
    return Array.prototype.filter.call(root.querySelectorAll(FOCUSABLE), function (el) {
      return el.getClientRects().length > 0;
    });
  }

  function setExpanded(id, value) {
    document.querySelectorAll('[data-zn-drawer-open="' + id + '"]').forEach(function (btn) {
      btn.setAttribute('aria-expanded', value ? 'true' : 'false');
    });
  }

  function finishClose(drawer) {
    clearTimeout(closeTimer);
    closeTimer = 0;
    drawer.classList.remove('is-closing');
    drawer.classList.add('hidden');
    drawer.setAttribute('data-zn-state', 'closed');
    if (!openDrawer) { document.body.classList.remove('zn-no-scroll'); }
  }

  function open(id, trigger) {
    var drawer = document.getElementById(id);
    if (!drawer) { return; }
    if (openDrawer && openDrawer !== drawer) { close(true); }
    // Katman: sayfa içinde (<main>) tanımlanan çekmece, main'in yığılma bağlamına hapsolur (view-transition-name ve
    // giriş animasyonları bağlam açar) → z-[70] olsa da kenar çubuğunun (z-50) ve üst çubuğun ALTINDA kalırdı.
    // İlk açılışta <body>'nin doğrudan çocuğu yapılır (bir kez; id ve dinleyiciler document düzeyinde, bozulmaz).
    if (drawer.parentElement !== document.body) { document.body.appendChild(drawer); }
    // Kapanış sürüyorsa iptal et: aynı çekmece açık kalır.
    if (drawer.getAttribute('data-zn-state') === 'closing') { clearTimeout(closeTimer); closeTimer = 0; drawer.classList.remove('is-closing'); }
    drawer.classList.remove('hidden');
    drawer.setAttribute('data-zn-state', 'open');
    document.body.classList.add('zn-no-scroll');
    openDrawer = drawer;
    opener = trigger || document.activeElement;
    setExpanded(id, true);
    // Bir sonraki karede "is-open": tarayıcı kapalı konumu çizmiş olur, geçiş oradan başlar.
    requestAnimationFrame(function () {
      if (drawer.getAttribute('data-zn-state') === 'open') { drawer.classList.add('is-open'); }
    });
    var items = focusables(drawer);
    (items[0] || drawer).focus();
  }

  function close(immediate) {
    if (!openDrawer) { return; }
    var drawer = openDrawer;
    openDrawer = null;
    setExpanded(drawer.id, false);
    drawer.classList.remove('is-open');
    if (opener && typeof opener.focus === 'function') { opener.focus(); }
    opener = null;
    var duration = M.ms('dur-normal');
    if (immediate || duration <= 0) { finishClose(drawer); return; }
    drawer.classList.add('is-closing');
    drawer.setAttribute('data-zn-state', 'closing');
    // transitionend her zaman gelmeyebilir (sekme arka planda vb.): süre + pay sonunda kesin kapat.
    closeTimer = setTimeout(function () {
      if (drawer.getAttribute('data-zn-state') === 'closing') { finishClose(drawer); }
    }, duration + 60);
  }

  // ---------- Açılır menü (<details data-zn-dropdown>) ----------
  function closeDropdown(details, restoreFocus) {
    if (!details.open || details.classList.contains('is-closing')) { return; }
    var duration = M.ms('dur-fast');
    var summary = details.querySelector('summary');
    if (duration <= 0) {
      details.open = false;
    } else {
      details.classList.add('is-closing');
      details._znTimer = setTimeout(function () {
        if (details.classList.contains('is-closing')) { details.classList.remove('is-closing'); details.open = false; }
      }, duration);
    }
    if (restoreFocus && summary) { summary.focus(); }
  }

  M.register('interactions', function () {
    M.bind('drawer:click', document, 'click', function (event) {
      var openBtn = event.target.closest('[data-zn-drawer-open]');
      if (openBtn) {
        event.preventDefault();
        open(openBtn.getAttribute('data-zn-drawer-open'), openBtn);
        return;
      }
      if (openDrawer && event.target.closest('[data-zn-drawer-close]')) {
        event.preventDefault();
        close(false);
      }
    });

    M.bind('drawer:keydown', document, 'keydown', function (event) {
      if (!openDrawer) { return; }
      if (event.key === 'Escape') {
        event.preventDefault();
        close(false);
        return;
      }
      if (event.key === 'Tab') {
        var items = focusables(openDrawer);
        if (items.length === 0) { return; }
        var first = items[0];
        var last = items[items.length - 1];
        if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last.focus(); }
        else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first.focus(); }
      }
    });

    // Mobil menü açıkken ekran masaüstü genişliğine çıkarsa kapat (kenar çubuğu zaten görünür).
    M.bind('drawer:mq', window.matchMedia('(min-width: 1024px)'), 'change', function (mq) {
      if (mq.matches && openDrawer && openDrawer.id === 'zn-mobile-nav') { close(true); }
    });

    // Açılır menü: summary tıklaması — kapalıysa tarayıcı açar (CSS giriş animasyonu); açıksa animasyonlu kapat.
    M.bind('dropdown:click', document, 'click', function (event) {
      var summary = event.target.closest('details[data-zn-dropdown] > summary');
      if (summary) {
        var details = summary.parentElement;
        if (details.classList.contains('is-closing')) {
          // Kapanırken tekrar tıklandı: kapanışı iptal et, açık kalsın.
          event.preventDefault();
          clearTimeout(details._znTimer);
          details.classList.remove('is-closing');
          return;
        }
        if (details.open) { event.preventDefault(); closeDropdown(details, false); }
        return;
      }
      // Dışarı tıklama: açık menüleri kapat.
      document.querySelectorAll('details[data-zn-dropdown][open]').forEach(function (d) {
        if (!d.contains(event.target)) { closeDropdown(d, false); }
      });
    });

    M.bind('dropdown:keydown', document, 'keydown', function (event) {
      if (event.key !== 'Escape' || openDrawer) { return; }
      var details = event.target.closest && event.target.closest('details[data-zn-dropdown][open]');
      if (details) { event.preventDefault(); closeDropdown(details, true); }
    });
  });

  window.ZN = window.ZN || {};
  window.ZN.drawer = {
    open: open,
    close: function () { close(false); },
    state: function (id) { var d = document.getElementById(id); return d ? d.getAttribute('data-zn-state') || 'closed' : null; },
  };
  window.ZN.dropdown = { close: closeDropdown };
})();
