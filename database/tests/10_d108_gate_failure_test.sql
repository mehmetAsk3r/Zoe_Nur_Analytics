/* =====================================================================
   10_d108_gate_failure_test.sql — F8.2-A · D108 kapısının BAŞARISIZ kurulum senaryosu (veri DEĞİŞMEZ)
   Repo kökünden:
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v SelfTest=0 -i database\tests\10_d108_gate_failure_test.sql
   Beklenen: çıkış kodu 1, mesaj 50713; 10_d108_gate_state.sql çıktısı ÖNCE = SONRA (tanım özeti, modify_date, izinler).
   Yöntem: oturuma özel SESSION_CONTEXT ile 1 ters sıra SİMÜLE edilir (tablo okunur, yazılmaz); kanca yalnız sayıya ekler.
   ===================================================================== */
:on error exit
EXEC sys.sp_set_session_context @key = N'zn.d108.simulate', @value = 1;
GO
:r database\10_order_explorer_procedures.sql