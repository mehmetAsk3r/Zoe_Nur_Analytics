/*
 * Zonurix Analytics — ön yüz BAŞLATICI (vanilla JS, bağımlılık yok, CDN yok).
 *
 * F6/F7'de burada olan çekmece ve "yükleniyor" davranışları F7.1'de Motion Design System modüllerine taşındı
 * (aynı genel adlarla: ZN.drawer.open/close · ZN.setBusy):
 *   js/motion/motion-engine.js        token'lar · hareketi azalt · birikmesiz dinleyiciler · temizlik
 *   js/motion/motion-navigation.js    kenar çubuğu · hareketi azalt düğmesi · hap klavyesi
 *   js/motion/motion-counters.js      KPI sayaçları
 *   js/motion/motion-loading.js       bölüm yükleniyor katmanı · üst ilerleme çizgisi · filtre geri bildirimi
 *   js/motion/motion-interactions.js  çekmece · modal · açılır menü
 *   js/charts/chart-setup.js          grafik animasyonları (yalnız grafikli sayfalar)
 * Yükleme sırası _Layout.cshtml'de sabittir: motor → modüller → bu dosya. Bu dosya modülleri BİR kez başlatır;
 * ikinci çağrı (ör. geri/ileri) dinleyici biriktirmez (ZN.motion.bind anahtarları).
 */
(function () {
  'use strict';

  var M = window.ZN && window.ZN.motion;
  if (!M) {
    console.error('[ZN] motion-engine.js yüklenmedi; animasyonlar kapalı, içerik etkilenmez.');
    return;
  }

  // Sayfa önbellekten (geri/ileri) geri gelirse modüller yeniden bağlanmaz (zaten bağlı) — yalnız durum tazelenir
  // (motion-loading.js pageshow). Önbelleğe GİRMEYEN ayrılışta süren animasyonlar son karelerine getirilir.
  // Kural: her dinleyici bir modülün içinde bağlanır (teardown → init hepsini geri kurar).
  M.register('app', function () {
    M.bind('app:pagehide', window, 'pagehide', function (event) {
      if (!event.persisted) { M.cancelAll(true); }
    });
  });

  M.init();
})();
