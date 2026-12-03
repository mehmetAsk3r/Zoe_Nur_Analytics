/*
 * SalesPulse — kabuk davranışları (vanilla JS, bağımlılık yok).
 * Çekmeceler: mobil menü (#zn-mobile-nav) ve genel çekmece (_Drawer.cshtml) AYNI mekanizmayı kullanır.
 *   Aç:     [data-zn-drawer-open="id"]
 *   Kapat:  [data-zn-drawer-close] (çarpı, arka plan, "Kapat") · Esc · ≥ 1024 px'e genişleyince mobil menü
 *   Erişilebilirlik: açılınca odak çekmeceye girer ve içinde döner (Tab / Shift+Tab); kapanınca açan düğmeye döner;
 *   açan düğmenin aria-expanded değeri güncellenir; arka plan kaymaz.
 */
(function () {
  'use strict';

  var FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';
  var openDrawer = null;
  var opener = null;

  function focusables(root) {
    return Array.prototype.filter.call(root.querySelectorAll(FOCUSABLE), function (el) {
      return el.offsetParent !== null;
    });
  }

  function setExpanded(id, value) {
    document.querySelectorAll('[data-zn-drawer-open="' + id + '"]').forEach(function (btn) {
      btn.setAttribute('aria-expanded', value ? 'true' : 'false');
    });
  }

  function open(id, trigger) {
    var drawer = document.getElementById(id);
    if (!drawer) { return; }
    if (openDrawer) { close(); }
    drawer.classList.remove('hidden');
    document.body.classList.add('zn-no-scroll');
    openDrawer = drawer;
    opener = trigger || document.activeElement;
    setExpanded(id, true);
    var items = focusables(drawer);
    (items[0] || drawer).focus();
  }

  function close() {
    if (!openDrawer) { return; }
    var id = openDrawer.id;
    openDrawer.classList.add('hidden');
    document.body.classList.remove('zn-no-scroll');
    setExpanded(id, false);
    openDrawer = null;
    if (opener && typeof opener.focus === 'function') { opener.focus(); }
    opener = null;
  }

  document.addEventListener('click', function (event) {
    var openBtn = event.target.closest('[data-zn-drawer-open]');
    if (openBtn) {
      event.preventDefault();
      open(openBtn.getAttribute('data-zn-drawer-open'), openBtn);
      return;
    }
    if (openDrawer && event.target.closest('[data-zn-drawer-close]')) {
      event.preventDefault();
      close();
    }
  });

  document.addEventListener('keydown', function (event) {
    if (!openDrawer) { return; }
    if (event.key === 'Escape') {
      event.preventDefault();
      close();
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
  window.matchMedia('(min-width: 1024px)').addEventListener('change', function (mq) {
    if (mq.matches && openDrawer && openDrawer.id === 'zn-mobile-nav') { close(); }
  });

  window.ZN = window.ZN || {};
  window.ZN.drawer = { open: open, close: close };
})();
