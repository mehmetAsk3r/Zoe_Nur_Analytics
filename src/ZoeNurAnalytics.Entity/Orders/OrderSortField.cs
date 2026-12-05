namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// Order Explorer'ın sıralanabilir kolonları — BEYAZ LİSTE. SQL'e kolon adı değil bu sayı kodu gider
/// (<c>usp_ExploreOrders @SortBy</c>); eşit değerlerde ikinci anahtar her zaman <c>OrderId</c> (aynı yönde).
/// </summary>
public enum OrderSortField : byte
{
    Date = 1,     // OrderDate (fiziksel anahtar OrderId, D108)
    Amount = 2,   // TotalAmount (R1)
    OrderNo = 3,  // OrderNo
    Customer = 4, // Customers.Name
}
