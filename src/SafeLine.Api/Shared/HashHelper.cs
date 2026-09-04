using System.Security.Cryptography;
using System.Text;

namespace SafeLine.Api.Shared;

public static class HashHelper
{
    public static string ComputeSha256(string rawData)
    {
        // Converte a entrada em bytes e calcula o hash.
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawData));

        // Retorna a representação hexadecimal.
        return Convert.ToHexString(bytes).ToLower();
    }
}