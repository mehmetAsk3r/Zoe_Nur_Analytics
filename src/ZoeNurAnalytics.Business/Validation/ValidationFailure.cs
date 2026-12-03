namespace ZoeNurAnalytics.Business.Validation;

/// <summary>
/// Tek bir doğrulama hatası. <see cref="Field"/> istek modelindeki özellik adıdır;
/// <see cref="Code"/> <see cref="ValidationErrorCodes"/>'dan gelir; <see cref="Message"/> kullanıcıya gösterilebilir
/// (iç ayrıntı, SQL metni ya da bağlantı bilgisi içermez).
/// </summary>
public sealed record ValidationFailure(string Field, string Code, string Message);
