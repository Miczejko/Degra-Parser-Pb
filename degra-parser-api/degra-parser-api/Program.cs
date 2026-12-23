using degra_parser_api.Data;
using degra_parser_api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddOptions<ScheduleSyncOptions>()
    .Bind(builder.Configuration.GetSection(ScheduleSyncOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<ScheduleSyncOptions>, ScheduleSyncOptionsValidator>();
builder.Services.AddHttpClient();
builder.Services.AddHostedService<ScheduleSyncService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health/db", async (AppDbContext db) =>
    await db.Database.CanConnectAsync()
    ? Results.Ok("Connection Healthy")
    : Results.Problem("Connection error"));

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
