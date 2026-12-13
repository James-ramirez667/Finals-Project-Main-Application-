using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Main_Application.Services;

public sealed class SellerVerificationStatus
{
    public string Status { get; set; } = "NotSubmitted";
    public string? ReviewNote { get; set; }
    public DateTime? LastVerifiedUtc { get; set; }
}

public sealed class SellerVerificationSubmission
{
    public int SellerUserId { get; set; }
    public string SellerName { get; set; } = "";
    public string GovernmentIdType { get; set; } = "";
    public string GeographicAddress { get; set; } = "";
    public string ContactNumber { get; set; } = "";
    public bool HasRsbsaDocument { get; set; }
    public VerificationDocument? GovernmentIdDocument { get; set; }
    public VerificationDocument? RsbsaDocument { get; set; }
    public VerificationDocument? AgricultureEndorsement { get; set; }
}

public sealed record VerificationDocument(string FileName, string ContentType, byte[] Content);

public sealed class SellerVerificationService
{
    private readonly HttpClient _http;

    public SellerVerificationService(IHttpClientFactory httpClientFactory)
    {
        _http = httpClientFactory.CreateClient("FarmApi");
    }

    public async Task<SellerVerificationStatus> GetStatusAsync(int sellerUserId, CancellationToken cancellationToken = default)
    {
        using var response = await _http.GetAsync($"api/seller-verifications/{sellerUserId}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return new SellerVerificationStatus();
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SellerVerificationStatus>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("The seller verification status response was empty.");
    }

    public async Task SubmitAsync(SellerVerificationSubmission submission, CancellationToken cancellationToken = default)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(submission.SellerUserId.ToString()), "sellerUserId");
        content.Add(new StringContent(submission.SellerName), "sellerName");
        content.Add(new StringContent(submission.GovernmentIdType), "governmentIdType");
        content.Add(new StringContent(submission.GeographicAddress), "geographicAddress");
        content.Add(new StringContent(submission.ContactNumber), "contactNumber");
        content.Add(new StringContent(submission.HasRsbsaDocument.ToString()), "hasRsbsaDocument");

        AddDocument(content, "governmentIdDocument", submission.GovernmentIdDocument);
        AddDocument(content, "rsbsaDocument", submission.RsbsaDocument);
        AddDocument(content, "agricultureEndorsement", submission.AgricultureEndorsement);

        using var response = await _http.PostAsync("api/seller-verifications", content, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new HttpRequestException(
                string.IsNullOrWhiteSpace(detail)
                    ? $"The verification submission failed (HTTP {(int)response.StatusCode} {response.ReasonPhrase})."
                    : detail,
                null,
                response.StatusCode);
        }
    }

    private static void AddDocument(MultipartFormDataContent content, string fieldName, VerificationDocument? document)
    {
        if (document is null)
        {
            return;
        }

        var fileContent = new ByteArrayContent(document.Content);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(document.ContentType);
        content.Add(fileContent, fieldName, Path.GetFileName(document.FileName));
    }
}
