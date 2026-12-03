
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

        builder.Services.AddSingleton<Fairtax.Services.CartService>();
        builder.Services.AddScoped<Fairtax.Services.ProductService>();
        builder.Services.AddSingleton<Fairtax.Services.OrderService>();
        builder.Services.AddSingleton<Fairtax.Services.AuthService>();
        builder.Services.AddSingleton<Fairtax.Services.ReceiptPdfService>();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        string baseUrl = DeviceInfo.Platform == DevicePlatform.Android
        ? "https://10.0.2"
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
