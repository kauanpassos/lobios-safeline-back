namespace SafeLine.Api.Domain;

public class User
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "Admin"; // Por padrão, definimos como Admin para acessar as rotas de gerência
}