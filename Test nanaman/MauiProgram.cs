
using Microsoft.Extensions.Logging;

namespace Test_nanaman;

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

        builder.Services.AddSingleton<Main_Application.Services.CartService>();
        builder.Services.AddSingleton<Main_Application.Services.ProductService>();
        builder.Services.AddSingleton<Main_Application.Services.OrderService>();
        builder.Services.AddScoped<Main_Application.Services.AuthService>();
        builder.Services.AddSingleton<Main_Application.Services.ReceiptPdfService>();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        string baseUrl = DeviceInfo.Platform == DevicePlatform.Android
        ? "https://10.0.2.2:7136/"
        : "https://localhost:7136/";

        builder.Services.AddHttpClient("FarmApi", client =>
        {
            client.BaseAddress = new Uri(baseUrl);
        })
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true
        });

        return builder.Build();
    }
}
