/* =====================================================================
   10_d108_gate_state.sql — F8.2-A · F8 nesnelerinin parmak izi (YALNIZ OKUMA)
   Başarısız kurulum testinden önce ve sonra çalıştırılır; iki çıktı birebir aynı olmalıdır.
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -W -s "|" -i database\tests\10_d108_gate_state.sql
   ===================================================================== */
SET NOCOUNT ON;
SELECT 'OBJ' AS Tag, o.name, o.type, CONVERT(varchar(23), o.modify_date, 121) AS ModifiedAt,
       CONVERT(varchar(64), HASHBYTES('SHA2_256', OBJECT_DEFINITION(o.object_id)), 2) AS DefinitionSha256
FROM sys.objects o
WHERE o.name IN (N'ufn_FilterOrders', N'usp_ExploreOrders', N'usp_ExploreOrdersSummary', N'usp_ExportOrders', N'usp_GetOrderDetail')
ORDER BY o.name;
SELECT 'PERM' AS Tag, OBJECT_NAME(p.major_id) AS Obj, p.permission_name, p.state_desc
FROM sys.database_permissions p
WHERE p.grantee_principal_id = DATABASE_PRINCIPAL_ID(N'app_salespulse_reader') AND p.class = 1
ORDER BY Obj;