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
}
