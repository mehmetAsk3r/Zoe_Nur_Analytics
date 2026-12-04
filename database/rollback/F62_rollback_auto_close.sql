/* =====================================================================
   SalesPulse (ZoeNur Analytics) — F6.2 GERİ DÖNÜŞ · TD16 AUTO_CLOSE
   F6.2 öncesi kayıtlı değer: ZoeNurAnalyticsDb AUTO_CLOSE = ON (1)  (docs/perf/results/F62_pre_change_backup.txt)
   Bu betik ayarı o değere döndürür. Yalnız ZoeNurAnalyticsDb; ROLLBACK IMMEDIATE YOK (başka oturumu kesmez,
   açık oturum varsa bekler). Veri, şema, prosedür değişmez.

   Çalıştırma (master'dan; Approved=YES olmadan durur):
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d master -v Approved=YES -i database\rollback\F62_rollback_auto_close.sql
   Not: database/01_schema.sql yeniden çalıştırılırsa ayarı yine OFF yapar; geri dönüş kalıcı olacaksa
        o betikteki F6.2 · TD16 bloğu da kaldırılmalıdır.
   ===================================================================== */
:on error exit
SET NOCOUNT ON;
IF N'$(Approved)' <> N'YES'            THROW 50790, N'Geri dönüş betiği: Approved=YES olmadan çalıştırılmaz.', 1;
IF DB_ID(N'ZoeNurAnalyticsDb') IS NULL THROW 50792, N'ZoeNurAnalyticsDb bulunamadı.', 1;

SELECT 'BEFORE' AS Tag, name, is_auto_close_on FROM sys.databases WHERE name = N'ZoeNurAnalyticsDb';
IF (SELECT is_auto_close_on FROM sys.databases WHERE name = N'ZoeNurAnalyticsDb') = 0
    ALTER DATABASE [ZoeNurAnalyticsDb] SET AUTO_CLOSE ON;
SELECT 'AFTER' AS Tag, name, is_auto_close_on FROM sys.databases WHERE name = N'ZoeNurAnalyticsDb';
