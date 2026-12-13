using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.Forms;

namespace Main_Application.Services;

public sealed class SellerVerificationService
{
    private readonly HttpClient _http;
    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB per document

    public SellerVerificationService(HttpClient http)
    {
        _http = http;
    }

    public async Task<SellerVerificationStatusDto?> GetStatusAsync(int userId)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var response = await _http.GetAsync($"api/seller-verifications/user/{userId}", cts.Token);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            if (!response.IsSuccessStatusCode)
                return null;

            return await response.Content.ReadFromJsonAsync<SellerVerificationStatusDto>(cancellationToken: cts.Token);
        }
        catch
        {
            return null;
        }
    }

    public async Task<(bool Success, string Message, SellerVerificationStatusDto? Status)> SubmitAsync(
        int userId,
        string fullName,
        string contactNumber,
        string geographicAddress,
        string governmentIdType,
        IBrowserFile governmentIdFile,
        IBrowserFile? rsbsaFile = null,
        IBrowserFile? endorsementFile = null)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            content.Add(new StringContent(userId.ToString()), "UserId");
            content.Add(new StringContent(fullName.Trim()), "FullName");
            content.Add(new StringContent(contactNumber.Trim()), "ContactNumber");
            content.Add(new StringContent(geographicAddress.Trim()), "GeographicAddress");
            content.Add(new StringContent(governmentIdType.Trim()), "GovernmentIdType");

            await AddFileAsync(content, governmentIdFile, "GovernmentIdFile");

            if (rsbsaFile is not null)
                await AddFileAsync(content, rsbsaFile, "RsbsaFile");

            if (endorsementFile is not null)
                await AddFileAsync(content, endorsementFile, "EndorsementFile");

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var response = await _http.PostAsync("api/seller-verifications", content, cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync(cts.Token);
                return (false, string.IsNullOrWhiteSpace(error) ? "Verification upload failed." : error.Trim('"'), null);
            }

            var status = await response.Content.ReadFromJsonAsync<SellerVerificationStatusDto>(cancellationToken: cts.Token);
            return (true, "Documents uploaded and submitted for admin review.", status);
        }
        catch (OperationCanceledException)
        {
            return (false, "Upload timed out. Please try smaller image files (under 5 MB each).", null);
        }
        catch (Exception ex)
        {
            return (false, $"Could not upload documents: {ex.Message}", null);
        }
    }

    private static async Task AddFileAsync(MultipartFormDataContent form, IBrowserFile file, string fieldName)
    {
        var memoryStream = new MemoryStream();
        await using (var browserStream = file.OpenReadStream(MaxFileSizeBytes))
        {
            await browserStream.CopyToAsync(memoryStream);
        }
        memoryStream.Position = 0;

        var streamContent = new StreamContent(memoryStream);
        streamContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType);

        form.Add(streamContent, fieldName, file.Name);
    }
}

public sealed class SellerVerificationStatusDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string FullName { get; set; } = "";
    public string ContactNumber { get; set; } = "";
    public string GeographicAddress { get; set; } = "";
    public string GovernmentIdType { get; set; } = "";
    public string? GovernmentIdFilePath { get; set; }
    public string? RsbsaFilePath { get; set; }
    public string? EndorsementFilePath { get; set; }
    public string Status { get; set; } = "Pending";
    public string? AdminRemarks { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
}
