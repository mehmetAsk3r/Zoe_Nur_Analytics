namespace ZoeNurAnalytics.API.Extensions;

public static class PipelineExtensions
{
    /// <summary>
    /// API'nin istek hattı. Program.cs ve HTTP testleri aynı hattı kullanır (testte ayrı bir kopya yok).
    /// </summary>
    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        // HER ortamda (Development dahil): beklenmeyen hata → ayrıntısız 500 ProblemDetails, stack trace yok (D65).
        // Bilinen hatalar daha önce ApiExceptionFilter'da 400/503/504 olur.
        app.UseExceptionHandler();

        // Gövdesiz 404/405 gibi yanıtlar da ProblemDetails olur.
        app.UseStatusCodePages();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseHttpsRedirection();

        // Uç bazlı ([EnableRateLimiting]) sınırlar; yalnız CSV dışa aktarma ucunda politika var.
        app.UseRateLimiter();
        app.MapControllers();

        return app;
    }
}
