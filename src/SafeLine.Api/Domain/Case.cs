namespace SafeLine.Api.Domain;

public class Case
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string CategoryId { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string PublicProtocolHash { get; set; } = string.Empty;

    // Status inicial padrão
    public string Status { get; set; } = "Nova";
    public string CreatedAtWindow { get; set; } = string.Empty;

    // Datas de auditoria
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}