# Üçüncü taraf ön yüz kaynakları

Hepsi **yerel** olarak sunulur (CDN yok). İndirme tarihi: 03.12.2026. Sürümler sabittir; değiştirmek karar gerektirir (`docs/decisions.md`). Kurulum ve doğrulama: `docs/frontend.md` §3.

| Kaynak | Sürüm / kaynak | Lisans | Dosya | SHA-256 |
|---|---|---|---|---|
| **Chart.js** | 4.6.2 · npm `chart.js-4.6.2.tgz` (npm sha512 bütünlük özetiyle doğrulandı) | MIT (`chartjs/LICENSE.md`) | `chartjs/chart.umd.min.js` | dosyanın kendisi; tarball sha512 `xachB+pPHjp0…GTIA==` |
| **Plus Jakarta Sans** (değişken, normal + italik, 200–800) | google/fonts @ `8b11abe44fd77de37dc0b451d782c2b21335d684` · `ofl/plusjakartasans/` | SIL Open Font License 1.1 (`fonts/plus-jakarta-sans/OFL.txt`) | `PlusJakartaSans-Variable.ttf` · `PlusJakartaSans-Italic-Variable.ttf` | `89b3fb38…9ff68bc8` · `9529eb88…dd9e8b115` |
| **Material Symbols Outlined** (değişken: FILL, GRAD, opsz, wght) | google/material-design-icons @ `10ecc14790612ca8fd164e3f4ffe9c16fc50d5b7` · `variablefont/` | Apache License 2.0 (`fonts/material-symbols/LICENSE.txt`) | `MaterialSymbolsOutlined-Variable.woff2` | `3ae08513…dbdc6ef` |

Derleme aracı (depoya girmez, `tools/tailwind/tailwind.ps1` indirir):

| Araç | Sürüm | Lisans | Doğrulama |
|---|---|---|---|
| Tailwind CSS Standalone CLI (`tailwindcss-windows-x64.exe`) | v3.4.19 (GitHub release) — `@tailwindcss/forms` ve `@tailwindcss/container-queries` içinde | MIT | Yayıncının `sha256sums.txt`'i: `a15158c4c5e0e7a75f7229bfe4986fe7710d2edc468b6f96c8981f78ab211347` |

Kaldırılan şablon kütüphaneleri (F6): Bootstrap, jQuery, jQuery Validation, jQuery Validation Unobtrusive (57 dosya, ~7,9 MB). Uygulamada form doğrulaması yoktu; yalnız eski `_Layout` ve kullanılmayan `_ValidationScriptsPartial` başvuruyordu.
