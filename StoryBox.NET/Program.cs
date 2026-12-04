using MudBlazor.Services;
using StoryBox.Core;
using StoryBox.Data;
using StoryBox.Hardware;
using StoryBox.NET.Api;
using StoryBox.NET.Components;
using StoryBox.NET.Hosting;
using StoryBox.NET.Localization;
using StoryBox.Playback;

var builder = WebApplication.CreateBuilder(args);

// Running as systemd service (Type=notify): readiness notification, journal-friendly logging,
// graceful stop on SIGTERM. No effect when not started by systemd.
builder.Services.AddSystemd();

// Time for a clean stop (saving the position, releasing hardware); below TimeoutStopSec=30 of the service unit.
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(20));

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddMudServices(config =>
{
    config.SnackbarConfiguration.PositionClass = MudBlazor.Defaults.Classes.Position.TopCenter;
    config.SnackbarConfiguration.VisibleStateDuration = 3000;
});
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddSingleton<AppRestartService>();
builder.Services.AddSingleton<AppUpdateService>();

builder.Services
    .AddStoryBoxCore(builder.Configuration)
    .AddStoryBoxData(builder.Configuration)
    .AddStoryBoxPlayback(builder.Configuration)
    .AddStoryBoxHardware(builder.Configuration);

// After the core services: needs the loaded settings.
builder.Services.AddHostedService<UiCultureService>();

var app = builder.Build();

// The database must be ready before the hosted services (settings, playback) start.
await app.Services.MigrateStoryBoxDatabaseAsync();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseStoryBoxLocalization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapUploadEndpoints();
app.MapJingleEndpoint();
app.MapManifestEndpoint();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.RunAsync();
