using ZoeNurAnalytics.WebUI.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.RegisterServices(builder.Configuration);

var app = builder.Build();

app.UseWebUiPipeline();

app.Run();
