/**
 * Zonurix Analytics — Tailwind CSS v3.4 yapılandırması.
 *
 * TASARIM TOKEN'LARININ TEK MERKEZİ. Kaynak: Stitch projesi 1465882974221226894,
 * onaylı ekran D-B "Genel Bakış" (ecab9132aa5946babfc2cf72623b9867) içindeki tailwind.config —
 * renkler, köşe yarıçapları ve yazı tipi BİREBİR kopyalandı (docs/frontend.md §2, D70).
 * Token değiştirmek tasarım kararıdır; önce docs/decisions.md.
 *
 * Derleme: tools/tailwind/tailwind.ps1 (Standalone CLI, Node.js gerekmez). Çıktı: wwwroot/css/app.css
 */
module.exports = {
  // Sınıf adları bu dosyalarda TAM metin olarak geçmelidir (çalışma anında birleştirilen sınıf derlenmez).
  // C# dosyaları da taranır: bileşen stil eşlemeleri (Models/Components/ComponentStyles.cs) orada.
  content: [
    './Views/**/*.cshtml',
    './wwwroot/js/**/*.js',
    './Models/**/*.cs',
    './ViewComponents/**/*.cs',
    './Navigation/**/*.cs',
  ],
  darkMode: 'class',
  theme: {
    extend: {
      colors: {
        'on-error': '#ffffff',
        'primary-fixed': '#d8e2ff',
        'on-secondary-fixed': '#001a40',
        'on-tertiary-fixed-variant': '#4a3d7c',
        'on-secondary-fixed-variant': '#214680',
        'on-surface': '#1e293b',
        'secondary-fixed-dim': '#acc7ff',
        'primary': '#0058be',
        'surface-variant': '#d8e3fb',
        'surface-container-highest': '#d8e3fb',
        'primary-fixed-dim': '#adc6ff',
        'outline-variant': '#e2e8f0',
        'surface-container': '#f1f5f9',
        'on-secondary': '#ffffff',
        'inverse-surface': '#1e293b',
        'error-container': '#ffdad6',
        'surface-bright': '#f8fafc',
        'on-tertiary-container': '#fffbff',
        'surface-container-lowest': '#ffffff',
        'inverse-on-surface': '#ecf1ff',
        'on-primary-fixed-variant': '#004395',
        'on-primary': '#ffffff',
        'on-primary-fixed': '#001a42',
        'tertiary-fixed-dim': '#ccbeff',
        'on-error-container': '#93000a',
        'tertiary-container': '#786bad',
        'secondary': '#3c5e99',
        'surface-container-low': '#f8fafc',
        'surface-dim': '#cfdaf2',
        'on-tertiary': '#ffffff',
        'inverse-primary': '#adc6ff',
        'background': '#f8fafc',
        'outline': '#94a3b8',
        'on-background': '#1e293b',
        'surface': '#f8fafc',
        'surface-container-high': '#e2e8f0',
        'tertiary': '#7c3aed',
        'surface-tint': '#005ac2',
        'on-surface-variant': '#64748b',
        'on-secondary-container': '#264a84',
        'secondary-container': '#9bbcfd',
        'primary-container': '#2563eb',
        'on-primary-container': '#ffffff',
        'error': '#ef4444',
        'secondary-fixed': '#d7e2ff',
        'tertiary-fixed': '#e7deff',
        'on-tertiary-fixed': '#1e0e4e',
      },
      borderRadius: {
        DEFAULT: '0.375rem',
        lg: '0.5rem',
        xl: '0.75rem',
        '2xl': '1rem',
        full: '9999px',
      },
      fontFamily: {
        sans: ['"Plus Jakarta Sans"', 'sans-serif'],
        body: ['"Plus Jakarta Sans"', 'sans-serif'],
      },
      // Motion token'ları (F7.1) — TEK kaynak Styles/motion/motion-tokens.css. transition-colors / transition-all gibi
      // sınıfların varsayılan süresi ve eğrisi de token'dan gelir: hareketi azalt açıldığında hepsi birlikte sıfırlanır.
      transitionDuration: {
        DEFAULT: 'var(--zn-dur-fast)',
        'zn-instant': 'var(--zn-dur-instant)',
        'zn-fast': 'var(--zn-dur-fast)',
        'zn-normal': 'var(--zn-dur-normal)',
        'zn-medium': 'var(--zn-dur-medium)',
        'zn-slow': 'var(--zn-dur-slow)',
      },
      transitionTimingFunction: {
        DEFAULT: 'var(--zn-ease-standard)',
        'zn-standard': 'var(--zn-ease-standard)',
        'zn-enter': 'var(--zn-ease-enter)',
        'zn-exit': 'var(--zn-ease-exit)',
      },
    },
  },
  // Stitch çıktısı CDN'de forms + container-queries eklentileriyle üretildi; Standalone CLI ikisini de içerir.
  plugins: [require('@tailwindcss/forms'), require('@tailwindcss/container-queries')],
};
