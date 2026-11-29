using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using RepCity;
using RepCity.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddSingleton<StorageService>();
builder.Services.AddSingleton<DeviceService>();
builder.Services.AddSingleton<GameState>();
builder.Services.AddSingleton<UiService>();
builder.Services.AddSingleton<SyncService>();

await builder.Build().RunAsync();
