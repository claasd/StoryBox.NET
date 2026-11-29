using MudBlazor.Services;
using StoryBox.Core;
using StoryBox.Data;
using StoryBox.Hardware;
using StoryBox.NET.Components;
using StoryBox.Playback;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddMudServices();

builder.Services
    .AddStoryBoxCore(builder.Configuration)
    .AddStoryBoxData(builder.Configuration)
    .AddStoryBoxPlayback(builder.Configuration)
    .AddStoryBoxHardware(builder.Configuration);

var app = builder.Build();

// The database must be ready before the hosted services (settings, playback) start.
await app.Services.MigrateStoryBoxDatabaseAsync();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.RunAsync();
