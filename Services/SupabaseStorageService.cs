
using System.Net.Http.Headers;
using Microsoft.Extensions.Configuration;

namespace AdminApi.Services;

public class SupabaseStorageService
{
    private readonly HttpClient _http;
    private readonly string _projectUrl;
    private readonly string _serviceKey;
    private readonly bool _isNewSecretKey;

    public SupabaseStorageService(
        HttpClient http,
        IConfiguration configuration)
    {
        _http = http;

        _projectUrl = configuration[
            "SupabaseStorage:ProjectUrl"]?.Trim().TrimEnd('/')
            ?? string.Empty;

        _serviceKey = configuration[
            "SupabaseStorage:ServiceRoleKey"]?.Trim()
            ?? string.Empty;

        if (string.IsNullOrWhiteSpace(_projectUrl) ||
            string.IsNullOrWhiteSpace(_serviceKey))
        {
            throw new InvalidOperationException(
                "Supabase Storage configuration is missing.");
        }

        if (!Uri.TryCreate(
            _projectUrl,
            UriKind.Absolute,
            out var projectUri) ||
            projectUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                "Supabase ProjectUrl must be a valid HTTPS URL.");
        }

        // New Supabase secret keys are NOT JWT tokens.
        _isNewSecretKey = _serviceKey.StartsWith(
            "sb_secret_",
            StringComparison.Ordinal);

        // Reject publishable keys for this elevated backend service.
        if (_serviceKey.StartsWith(
            "sb_publishable_",
            StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "A publishable key cannot be used as the backend service-role key. " +
                "Configure a Supabase secret key or legacy service_role JWT.");
        }

        // Legacy service_role keys must be JWT-format keys.
        if (!_isNewSecretKey &&
            _serviceKey.Split('.').Length != 3)
        {
            throw new InvalidOperationException(
                "Invalid Supabase key format. Expected an sb_secret_ key " +
                "or a legacy JWT-format service_role key.");
        }
    }

    private HttpRequestMessage CreateRequest(
        HttpMethod method,
        string path)
    {
        var request = new HttpRequestMessage(
            method,
            $"{_projectUrl}/storage/v1/object/{path}");

        // Both key formats use the apikey header.
        request.Headers.Add("apikey", _serviceKey);

        // Only legacy JWT service_role keys belong in Bearer.
        // Never send sb_secret_ keys as Bearer tokens.
        if (!_isNewSecretKey)
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    _serviceKey);
        }

        return request;
    }

    public async Task UploadAsync(
        string bucket,
        string path,
        byte[] fileBytes,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var encodedPath = EncodePath(path);

        using var request = CreateRequest(
            HttpMethod.Post,
            $"{Uri.EscapeDataString(bucket)}/{encodedPath}");

        request.Headers.Add("x-upsert", "false");

        request.Content = new ByteArrayContent(fileBytes);

        request.Content.Headers.ContentType =
            new MediaTypeHeaderValue(contentType);

        using var response = await _http.SendAsync(
            request,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(
                cancellationToken);

            throw new InvalidOperationException(
                $"Supabase upload failed: {error}");
        }
    }

    public async Task DeleteAsync(
        string bucket,
        string path,
        CancellationToken cancellationToken = default)
    {
        var encodedPath = EncodePath(path);

        using var request = CreateRequest(
            HttpMethod.Delete,
            $"{Uri.EscapeDataString(bucket)}/{encodedPath}");

        using var response = await _http.SendAsync(
            request,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(
                cancellationToken);

            throw new InvalidOperationException(
                $"Supabase deletion failed: {error}");
        }
    }

    public string GetPublicUrl(
        string bucket,
        string path)
    {
        return $"{_projectUrl}/storage/v1/object/public/" +
               $"{Uri.EscapeDataString(bucket)}/{EncodePath(path)}";
    }

    private static string EncodePath(string path)
    {
        return string.Join(
            "/",
            path.Split('/').Select(Uri.EscapeDataString));
    }
}
