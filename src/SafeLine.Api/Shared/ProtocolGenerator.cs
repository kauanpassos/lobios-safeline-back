using System.Security.Cryptography;

namespace SafeLine.Api.Shared;

public static class ProtocolGenerator
{
    // Removemos caracteres ambíguos: 0, O, 1, I
    private const string AllowedChars = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    public static string Generate()
    {
        var part1 = RandomNumberGenerator.GetString(AllowedChars, 3);
        var part2 = RandomNumberGenerator.GetString(AllowedChars, 3);
        
        return $"{part1}-{part2}"; // Ex: M4X-9T2
    }
}