/*
 * SalesPulse — Chart.js altyapısı (yerel: wwwroot/lib/chartjs, v4.6.2, MIT). CDN yok.
 * F6: varsayılanlar + çizim yardımcısı hazır; HİÇBİR grafik çizilmez (veri F7/F9'da API'den gelir).
 *
 * Kullanım (F7+): _ChartContainer Ready durumunda <canvas data-zn-chart="{Chart.js yapılandırması JSON}"> üretir.
 * JSON Razor tarafından öznitelik olarak kodlanır; burada JSON.parse ile okunur (eval / innerHTML yok).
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

  // Hareket azaltma tercihi olan kullanıcıda animasyon kapalı.
  if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
    Chart.defaults.animation = false;
  }

  var instances = {};

  function render(canvas) {
    var raw = canvas.getAttribute('data-zn-chart');
    if (!raw) { return null; }
    var config;
    try { config = JSON.parse(raw); }
    catch (e) { console.error('[ZN] Grafik yapılandırması okunamadı: #' + canvas.id); return null; }
    if (instances[canvas.id]) { instances[canvas.id].destroy(); }
    instances[canvas.id] = new Chart(canvas, config);
    return instances[canvas.id];
  }

  function renderAll() {
    document.querySelectorAll('canvas[data-zn-chart]').forEach(render);
  }

  window.ZN = window.ZN || {};
  window.ZN.charts = { palette: palette, render: render, renderAll: renderAll, instances: instances, ready: true };

  if (document.readyState === 'loading') { document.addEventListener('DOMContentLoaded', renderAll); }
  else { renderAll(); }
})();
