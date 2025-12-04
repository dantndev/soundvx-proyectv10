using Microsoft.Extensions.Logging;
using SoundVX.Data;
using SoundVX.Services;
using Microsoft.Maui.LifecycleEvents;

#if WINDOWS
using SoundVX.Platforms.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.UI.Xaml.Controls;
#endif

namespace SoundVX
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                });

            builder.Services.AddMauiBlazorWebView();

#if DEBUG
            builder.Services.AddBlazorWebViewDeveloperTools();
            builder.Logging.AddDebug();
#endif

            // Register Services
            builder.Services.AddSingleton<DatabaseService>();
            builder.Services.AddSingleton<SampleScannerService>();

#if WINDOWS
            builder.Services.AddSingleton<NativeDragService>();
#endif

            // Platform Lifecycle Events for WebView2 Configuration
            // We use the BlazorWebViewHandler mapping to ensure we catch the specific control used by Blazor
            Microsoft.AspNetCore.Components.WebView.Maui.BlazorWebViewHandler.BlazorWebViewMapper.AppendToMapping("CustomBlazorWebViewSettings", (handler, view) =>
            {
#if WINDOWS
                 // Access the underlying WebView2 control
                 var webView2 = handler.PlatformView;
                 // Ensure we hook init
                 webView2.CoreWebView2Initialized += (sender, args) =>
                 {
                     var core = webView2.CoreWebView2;
                     if (core != null)
                     {
                         // Map the "https://local.stream" virtual host to "C:\"?
                         // No, SetVirtualHostNameToFolderMapping is strict about permissions and sometimes fails for root drives.
                         // Using WebResourceRequested is more robust for arbitrary paths.

                         core.AddWebResourceRequestedFilter("https://local.stream/*", CoreWebView2WebResourceContext.All);
                         core.WebResourceRequested += (s, e) =>
                         {
                            var uri = new Uri(e.Request.Uri);
                            if (uri.Host == "local.stream" && uri.AbsolutePath == "/stream")
                            {
                                var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
                                var filePath = query["path"];

                                if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
                                {
                                    try
                                    {
                                        var stream = File.OpenRead(filePath);
                                        // Use a helper to determine mime type
                                        string mime = "audio/wav";
                                        if (filePath.EndsWith(".mp3")) mime = "audio/mpeg";
                                        else if (filePath.EndsWith(".ogg")) mime = "audio/ogg";
                                        else if (filePath.EndsWith(".flac")) mime = "audio/flac";

                                        e.Response = core.Environment.CreateWebResourceResponse(
                                            stream.AsRandomAccessStream(),
                                            200,
                                            "OK",
                                            $"Content-Type: {mime}");
                                    }
                                    catch (Exception)
                                    {
                                        // Handle read errors (e.g. file locked)
                                        e.Response = core.Environment.CreateWebResourceResponse(null, 404, "Not Found", "");
                                    }
                                }
                                else
                                {
                                     e.Response = core.Environment.CreateWebResourceResponse(null, 404, "Not Found", "");
                                }
                            }
                         };
                     }
                 };
#endif
            });

            return builder.Build();
        }
    }
}
