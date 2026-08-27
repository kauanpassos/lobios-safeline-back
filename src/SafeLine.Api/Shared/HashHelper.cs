using System.Security.Cryptography;
using System.Text;

namespace SafeLine.Api.Shared;

public static class HashHelper
{
    public static string ComputeSha256(string rawData)
    {
        // Converte o texto para array e aplica o Hash
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawData));
        
        // Retorna a string hexadecimal
        return Convert.ToHexString(bytes).ToLower();
    }
}