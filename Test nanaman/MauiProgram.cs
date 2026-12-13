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
        builder.Services.AddScoped<Main_Application.Services.SellerVerificationService>(serviceProvider =>
            new Main_Application.Services.SellerVerificationService(
                serviceProvider.GetRequiredService<IHttpClientFactory>().CreateClient("FarmApi")));
        builder.Services.AddSingleton<Main_Application.Services.ReceiptPdfService>();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        string baseUrl = "https://svb9qs04-7136.asse.devtunnels.ms/";

        builder.Services.AddHttpClient("FarmApi", client =>
        {
            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(60);
            client.DefaultRequestVersion = System.Net.HttpVersion.Version11;
            client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact;
        });

        return builder.Build();
    }
}
