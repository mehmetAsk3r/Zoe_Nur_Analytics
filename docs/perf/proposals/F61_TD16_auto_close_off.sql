/* =====================================================================
   SalesPulse (ZoeNur Analytics) — F6.1 ÖNERİSİ · TD16 AUTO_CLOSE
   DURUM: ÖNERİ — UYGULANMADI. Kullanıcı onayı olmadan ÇALIŞTIRILMAZ.

   Değişiklik: yalnız ZoeNurAnalyticsDb için AUTO_CLOSE OFF. Veri, şema, indeks, SP değişmez;
               sunucu geneli ayar ve diğer veritabanları (test DB dahil) etkilenmez.
   Kanıt: docs/performance.md §10.6 · docs/perf/results/F61_td16_autoclose.txt.

   Onay sonrası çalıştırma (master'dan; Approved=YES olmadan durur):
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d master -v Approved=YES Mode=APPLY -i docs\perf\proposals\F61_TD16_auto_close_off.sql
   GERİ DÖNÜŞ (aynı dosya):
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d master -v Approved=YES Mode=ROLLBACK -i docs\perf\proposals\F61_TD16_auto_close_off.sql

   Not: ALTER DATABASE ... SET AUTO_CLOSE kısa süreli bir veritabanı kilidi ister; açık bir oturum varsa
        bekler. WITH ROLLBACK IMMEDIATE KULLANILMAZ (başka oturumları kesmez).
   ===================================================================== */
:on error exit
SET NOCOUNT ON;
IF N'$(Approved)' <> N'YES'                      THROW 50790, N'Bu bir öneridir: kullanıcı onayı (Approved=YES) olmadan çalıştırılmaz.', 1;
IF N'$(Mode)' NOT IN (N'APPLY', N'ROLLBACK')     THROW 50791, N'Mode APPLY veya ROLLBACK olmalı.', 1;
IF DB_ID(N'ZoeNurAnalyticsDb') IS NULL           THROW 50792, N'ZoeNurAnalyticsDb bulunamadı.', 1;

SELECT 'BEFORE' AS Tag, name, is_auto_close_on FROM sys.databases WHERE name = N'ZoeNurAnalyticsDb';

IF N'$(Mode)' = N'APPLY'    ALTER DATABASE ZoeNurAnalyticsDb SET AUTO_CLOSE OFF;
IF N'$(Mode)' = N'ROLLBACK' ALTER DATABASE ZoeNurAnalyticsDb SET AUTO_CLOSE ON;

SELECT 'AFTER' AS Tag, name, is_auto_close_on FROM sys.databases WHERE name = N'ZoeNurAnalyticsDb';
