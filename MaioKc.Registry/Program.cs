using MaioKc.Registry.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddNewtonsoftJson();

builder.Services.AddSingleton<RegistryStore>();

var app = builder.Build();

app.UseRouting();
app.MapControllers();

// 健康检查：部署后探活用。
app.MapGet("/api/registry/health", () => Results.Ok(new { Code = 200, Message = "ok", Time = DateTimeOffset.UtcNow.ToUnixTimeSeconds() }));

app.Run();
