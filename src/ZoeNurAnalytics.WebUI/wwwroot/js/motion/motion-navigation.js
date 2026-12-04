/*
 * Zonurix Motion — NAVİGASYON (F7.1): kenar çubuğu (geniş ↔ kompakt) · hareketi azalt düğmesi · hap navigasyonu klavyesi.
 *
 * Sayfa geçişleri JavaScript İSTEMEZ: CSS "@view-transition { navigation: auto }" (motion-components.css §12) — yalnız
 * destekleyen tarayıcıda; diğerlerinde normal sayfa geçişi. URL, geri/ileri ve yönlendirmeler değişmez (SPA değil).
 * Azaltılmış hareketle gelen sayfada geçişi <head>'deki betik atlar (pagereveal ilk çizimden önce gelir).
 *
 * Kenar çubuğu: [data-zn-sidebar-toggle] → <html class="zn-sidebar-compact"> + çerez "zn-sidebar=compact" (sunucu bir
 * sonraki sayfada ilk çizimde uygular → titreme yok). Kompakt modda menü adları ekran okuyucuda kalır, görsel ipucu CSS'te.
 * Hareketi azalt: [data-zn-motion-toggle] → ZN.motion.setReduced(). İşletim sistemi zaten azaltıyorsa düğme pasif ve açıklamalı.
 */
(function () {
  'use strict';

  var M = window.ZN && window.ZN.motion;
  if (!M) { return; }
  var root = document.documentElement;

  function syncSidebarButtons() {
    var compact = root.classList.contains('zn-sidebar-compact');
    document.querySelectorAll('[data-zn-sidebar-toggle]').forEach(function (btn) {
      btn.setAttribute('aria-expanded', compact ? 'false' : 'true');
      var label = compact ? 'Kenar çubuğunu genişlet' : 'Kenar çubuğunu daralt';
      btn.setAttribute('aria-label', label);
      btn.setAttribute('data-zn-tooltip', label);
      var text = btn.querySelector('.zn-nav-label');
      if (text) { text.textContent = compact ? 'Genişlet' : 'Daralt'; }
    });
  }

  function toggleSidebar() {
    var compact = !root.classList.contains('zn-sidebar-compact');
    root.classList.toggle('zn-sidebar-compact', compact);
    if (compact) { M.setCookie('zn-sidebar', 'compact'); } else { M.clearCookie('zn-sidebar'); }
    syncSidebarButtons();
    M.emit('zn:sidebarchange', { compact: compact });
  }

  function syncMotionButtons() {
    var system = M.systemReduced();
    var reduced = M.reduced();
    document.querySelectorAll('[data-zn-motion-toggle]').forEach(function (btn) {
      btn.setAttribute('aria-pressed', reduced ? 'true' : 'false');
      if (system) {
        btn.disabled = true;
        btn.title = 'Hareket azaltılmış: işletim sisteminizin tercihi uygulanıyor.';
      } else {
        btn.disabled = false;
        btn.title = reduced ? 'Animasyonları aç' : 'Hareketi azalt (animasyonları kapat)';
      }
      var icon = btn.querySelector('.material-symbols-outlined');
      if (icon) { icon.textContent = reduced ? 'motion_photos_off' : 'animation'; }
      // Etiket SABİT ("Hareketi azalt"); durum aria-pressed ile bildirilir (aç/kapa düğmesi kalıbı).
    });
  }

  // Hap navigasyonu (tarih sekmeleri): ← → Home End ile haplar arasında odak; Enter/boşluk bağlantıyı açar.
  function pillKeys(event) {
    var nav = event.target.closest && event.target.closest('[data-zn-pill-nav]');
    if (!nav || !event.target.classList.contains('zn-pill')) { return; }
    var pills = Array.prototype.slice.call(nav.querySelectorAll('.zn-pill'));
    var i = pills.indexOf(event.target);
    var next = null;
    if (event.key === 'ArrowRight') { next = pills[(i + 1) % pills.length]; }
    else if (event.key === 'ArrowLeft') { next = pills[(i - 1 + pills.length) % pills.length]; }
    else if (event.key === 'Home') { next = pills[0]; }
    else if (event.key === 'End') { next = pills[pills.length - 1]; }
    if (next) { event.preventDefault(); next.focus(); }
  }

  M.register('navigation', function () {
    syncSidebarButtons();
    syncMotionButtons();

    M.bind('nav:click', document, 'click', function (event) {
      if (event.target.closest('[data-zn-sidebar-toggle]')) { event.preventDefault(); toggleSidebar(); return; }
      var motionBtn = event.target.closest('[data-zn-motion-toggle]');
      if (motionBtn && !motionBtn.disabled) {
        event.preventDefault();
        M.setReduced(!M.userReduced());
        syncMotionButtons();
      }
    });
    M.bind('nav:keydown', document, 'keydown', pillKeys);
    M.bind('nav:motionchange', document, 'zn:motionchange', syncMotionButtons);
  });

  window.ZN = window.ZN || {};
  window.ZN.navigation = { toggleSidebar: toggleSidebar };
})();
