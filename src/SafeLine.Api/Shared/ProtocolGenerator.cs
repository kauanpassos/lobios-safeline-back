using System;
using System.Security.Cryptography;

namespace SafeLine.Api.Shared;

public static class ProtocolGenerator
{
    // Exclui caracteres ambíguos: 0, O, 1 e I.
    private const string AllowedChars = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    public static string Generate()
    {
        // Gera todos os 12 caracteres de forma segura em uma única chamada
        var raw = RandomNumberGenerator.GetString(AllowedChars, 12);

        // Fatiamento rápido da memória (Ex: 4X9T-M2B1-K9P8)
        return $"{raw.AsSpan(0, 4)}-{raw.AsSpan(4, 4)}-{raw.AsSpan(8, 4)}"; 
    }

    public static string FormatProtocol(string? protocol, string fallbackId)
    {
        if (!string.IsNullOrWhiteSpace(protocol) && protocol.Contains('-'))
        {
            return protocol.Trim().ToUpperInvariant();
        }

        var clean = new string((fallbackId ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (clean.Length >= 12)
        {
            return $"{clean[..4]}-{clean.Substring(4, 4)}-{clean.Substring(8, 4)}";
        }

        clean = clean.PadRight(12, 'X');
        return $"{clean[..4]}-{clean.Substring(4, 4)}-{clean.Substring(8, 4)}";
    }
}
