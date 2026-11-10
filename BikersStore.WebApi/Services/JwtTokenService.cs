using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;

namespace BikersStore.WebApi.Services;

public class JwtTokenService
{
    private readonly string _secretKey;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _expiryMinutes;
    private readonly IDataProtector _protector;

    public JwtTokenService(IConfiguration configuration, IDataProtectionProvider dataProtectionProvider)
    {
        _secretKey = configuration["Jwt:SecretKey"]
            ?? throw new InvalidOperationException("Configuration 'Jwt:SecretKey' (or Jwt__SecretKey in .env) is required and must be at least 32 characters.");

        if (_secretKey.Length < 32)
        {
            throw new InvalidOperationException("Configuration 'Jwt:SecretKey' must be at least 32 characters long.");
        }

        _issuer = configuration["Jwt:Issuer"] ?? "BikersStore.WebApi";
        _audience = configuration["Jwt:Audience"] ?? "BikersStore.Client";
        _expiryMinutes = int.TryParse(configuration["Jwt:ExpiryMinutes"], out var mins) && mins > 0 ? mins : 480;
        _protector = dataProtectionProvider.CreateProtector("BikersStore.WebApi.Unit4Credentials.v1");
    }

    public string CreateToken(string username, string password, string client)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var exp = now + (_expiryMinutes * 60L);
        var encryptedPassword = _protector.Protect(password);

        var headerJson = JsonSerializer.Serialize(new { alg = "HS256", typ = "JWT" });
        var payloadJson = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["sub"] = username,
            ["client"] = client,
            ["u4_cred"] = encryptedPassword,
            ["iss"] = _issuer,
            ["aud"] = _audience,
            ["iat"] = now,
            ["exp"] = exp
        });

        var headerEncoded = Base64UrlEncode(Encoding.UTF8.GetBytes(headerJson));
        var payloadEncoded = Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
        var unsignedToken = $"{headerEncoded}.{payloadEncoded}";

        var signatureBytes = ComputeSignature(unsignedToken);
        var signatureEncoded = Base64UrlEncode(signatureBytes);

        return $"{unsignedToken}.{signatureEncoded}";
    }

    public bool ValidateToken(string token, out ClaimsPrincipal? principal)
    {
        principal = null;
        if (string.IsNullOrWhiteSpace(token))
            return false;

        var parts = token.Split('.');
        if (parts.Length != 3)
            return false;

        try
        {
            var unsignedToken = $"{parts[0]}.{parts[1]}";
            var expectedSignature = ComputeSignature(unsignedToken);
            var actualSignature = Base64UrlDecode(parts[2]);

            if (!CryptographicOperations.FixedTimeEquals(expectedSignature, actualSignature))
                return false;

            var payloadBytes = Base64UrlDecode(parts[1]);
            using var doc = JsonDocument.Parse(payloadBytes);
            var root = doc.RootElement;

            if (!root.TryGetProperty("exp", out var expProp) || expProp.GetInt64() < DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                return false;

            if (root.TryGetProperty("iss", out var issProp) && !string.Equals(issProp.GetString(), _issuer, StringComparison.Ordinal))
                return false;

            if (root.TryGetProperty("aud", out var audProp) && !string.Equals(audProp.GetString(), _audience, StringComparison.Ordinal))
                return false;

            var username = root.TryGetProperty("sub", out var subProp) ? subProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(username))
                return false;

            var client = root.TryGetProperty("client", out var clientProp) ? clientProp.GetString() ?? string.Empty : string.Empty;
            var encryptedCred = root.TryGetProperty("u4_cred", out var credProp) ? credProp.GetString() ?? string.Empty : string.Empty;

            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, username),
                new("Client", client),
                new("u4_cred", encryptedCred)
            };

            var identity = new ClaimsIdentity(claims, "Bearer");
            principal = new ClaimsPrincipal(identity);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public string? UnprotectPassword(string? protectedValue)
    {
        if (string.IsNullOrWhiteSpace(protectedValue))
            return null;

        try
        {
            return _protector.Unprotect(protectedValue);
        }
        catch
        {
            return null;
        }
    }

    private byte[] ComputeSignature(string input)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_secretKey));
        return hmac.ComputeHash(Encoding.UTF8.GetBytes(input));
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static byte[] Base64UrlDecode(string input)
    {
        var output = input.Replace('-', '+').Replace('_', '/');
        switch (output.Length % 4)
        {
            case 2: output += "=="; break;
            case 3: output += "="; break;
        }
        return Convert.FromBase64String(output);
    }
}

