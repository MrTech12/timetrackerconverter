using timetrackerconverter.Core.Interfaces;
using timetrackerconverter.Core.Services;
using timetrackerconverter.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

// Configure TimeTagger options
builder.Services.Configure<TimeTaggerOptions>(
    builder.Configuration.GetSection("TimeTagger"));

// Register app data path
var appDataPath = Path.Combine(AppContext.BaseDirectory, "App_Data");
Directory.CreateDirectory(appDataPath);

// Register infrastructure services
builder.Services.AddScoped<ITimeTaggerClient, TimeTaggerApiClient>();
builder.Services.AddScoped<ITagMappingStore>(_ => new TagMappingStore(appDataPath));
builder.Services.AddScoped<SyncService>();
builder.Services.AddScoped<SyncRunLogger>(_ => new SyncRunLogger(appDataPath));
builder.Services.AddSingleton<IImportSessionStore, InMemoryImportSessionStore>();
builder.Services.AddSingleton<ISyncProgressStore, InMemorySyncProgressStore>();

// Register background sync worker
builder.Services.AddSingleton<SyncWorkerService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<SyncWorkerService>());

var app = builder.Build();

// Verify TimeTagger configuration at startup
using (var scope = app.Services.CreateScope())
{
    try
    {
        var client = scope.ServiceProvider.GetRequiredService<ITimeTaggerClient>();
        await client.GetVersionAsync();
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Failed to connect to TimeTagger server. Check TimeTagger configuration in appsettings.json");
        throw;
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
